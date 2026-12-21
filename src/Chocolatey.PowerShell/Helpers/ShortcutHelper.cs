// Copyright © 2017 - 2026 Chocolatey Software, Inc
// Copyright © 2011 - 2017 RealDimensions Software, LLC
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
//
// You may obtain a copy of the License at
//
// 	http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

using System;
using System.IO;
using System.Management.Automation;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Text.RegularExpressions;

namespace Chocolatey.PowerShell.Helpers
{
    /// <summary>
    /// Creates Windows shortcut (<c>.lnk</c>) files.
    /// </summary>
    public static class ShortcutHelper
    {
        private const string PinToTaskbarVerb = "Pin to Tas&kbar";

        // A shortcut file's LinkFlags start at byte 20. "Run as administrator" (RunAsUser) is flag bit 13, which is
        // bit 5 of byte 21. The legacy function overwrote that whole byte with 0x22, which also cleared or set
        // other flags; only this bit is set now.
        private const int RunAsAdministratorFlagsOffset = 21;
        private const byte RunAsAdministratorFlag = 0x20;

        /// <summary>
        /// Creates or updates the shortcut described by <paramref name="options"/>.
        /// </summary>
        /// <remarks>
        /// Writes a warning, and does not create the shortcut, when the shortcut itself can't be written.
        /// Missing folders for the shortcut and its working directory are created first; failing to create
        /// them throws.
        /// Relative paths are resolved against the PowerShell location.
        /// Environment variables in the target and icon are expanded only to check that they exist; they are
        /// stored as given.
        /// </remarks>
        /// <param name="cmdlet">The cmdlet creating the shortcut.</param>
        /// <param name="options">What to create.</param>
        public static void CreateShortcut(PSCmdlet cmdlet, ShortcutOptions options)
        {
            CreateShortcut(
                cmdlet,
                options,
                path => PSHelper.GetUnresolvedPath(cmdlet, path),
                path => PSHelper.ItemExists(cmdlet, path),
                path => PSHelper.NewDirectory(cmdlet, path),
                WshShortcut.Open,
                PinToTaskbar);
        }

        /// <summary>
        /// Creates or updates the shortcut described by <paramref name="options"/>, using the given dependencies.
        /// Prefer <see cref="CreateShortcut(PSCmdlet, ShortcutOptions)"/>; this overload exists for unit tests.
        /// </summary>
        /// <param name="cmdlet">The cmdlet creating the shortcut.</param>
        /// <param name="options">What to create.</param>
        /// <param name="resolvePath">Turns a path that may be relative to the PowerShell location into a full path.</param>
        /// <param name="itemExists">Tests whether a file or folder exists at a path, like <c>Test-Path</c>.</param>
        /// <param name="newDirectory">Creates a folder at a full path.</param>
        /// <param name="openShortcut">Opens the shortcut file at a full path, whether or not it exists yet.</param>
        /// <param name="pinToTaskbar">Pins the shortcut file at a full path to the taskbar.</param>
        internal static void CreateShortcut(
            PSCmdlet cmdlet,
            ShortcutOptions options,
            Func<string, string> resolvePath,
            Func<string, bool> itemExists,
            Action<string> newDirectory,
            Func<string, IShellShortcut> openShortcut,
            Action<string> pinToTaskbar)
        {
            var shortcutPath = resolvePath(options.ShortcutFilePath);

            // WScript.Shell opens a .url path as an Internet shortcut, which has none of the other properties, so
            // the legacy function always failed on them. Say so plainly instead of reporting a COM error.
            if (string.Equals(Path.GetExtension(shortcutPath), ".url", StringComparison.OrdinalIgnoreCase))
            {
                cmdlet.WriteWarning($"Unable to create shortcut. '{shortcutPath}' is a .url file, which is not supported. Use a .lnk file instead.");
                return;
            }

            if (!IsWebAddress(options.TargetPath) && !ItemExists(Environment.ExpandEnvironmentVariables(options.TargetPath), itemExists))
            {
                cmdlet.WriteWarning($"'{options.TargetPath}' does not exist. If it is not created the shortcut will not be valid.");
            }

            if (!string.IsNullOrEmpty(options.IconLocation) && !ItemExists(GetIconFile(options.IconLocation), itemExists))
            {
                cmdlet.WriteWarning($"'{options.IconLocation}' does not exist. A default icon will be used.");
            }

            if (!cmdlet.ShouldProcess(shortcutPath, "Create shortcut"))
            {
                return;
            }

            EnsureDirectoryExists(Path.GetDirectoryName(shortcutPath), itemExists, newDirectory);

            // Any %NAME%, including names such as %ProgramFiles(x86)% that the legacy function's %\w+% missed.
            if (!string.IsNullOrEmpty(options.WorkingDirectory) && !Regex.IsMatch(options.WorkingDirectory, @"%[^%\\]+%"))
            {
                EnsureDirectoryExists(resolvePath(options.WorkingDirectory), itemExists, newDirectory);
            }

            cmdlet.WriteDebug("Creating Shortcut...");

            try
            {
                var shortcut = openShortcut(shortcutPath);
                shortcut.TargetPath = options.TargetPath;
                shortcut.WorkingDirectory = options.WorkingDirectory ?? string.Empty;
                shortcut.Arguments = options.Arguments ?? string.Empty;

                if (!string.IsNullOrEmpty(options.IconLocation))
                {
                    shortcut.IconLocation = options.IconLocation;
                }

                if (!string.IsNullOrEmpty(options.Description))
                {
                    shortcut.Description = options.Description;
                }

                if (options.WindowStyle != 0)
                {
                    shortcut.WindowStyle = options.WindowStyle;
                }

                shortcut.Save();

                cmdlet.WriteDebug("Shortcut created.");

                if (options.RunAsAdministrator)
                {
                    SetRunAsAdministrator(shortcutPath);
                }

                if (options.PinToTaskbar)
                {
                    pinToTaskbar(shortcutPath);
                }
            }
            catch (Exception error) when (!(error is PipelineStoppedException || error is ActionPreferenceStopException))
            {
                cmdlet.WriteWarning($"Unable to create shortcut. Error captured was {error.Message}.");
            }
        }

        /// <summary>
        /// Turns on "Run as administrator" for an existing shortcut file, leaving its other flags unchanged.
        /// </summary>
        /// <param name="shortcutPath">The full path of the shortcut file.</param>
        internal static void SetRunAsAdministrator(string shortcutPath)
        {
            var bytes = File.ReadAllBytes(shortcutPath);

            if (bytes.Length <= RunAsAdministratorFlagsOffset)
            {
                return;
            }

            bytes[RunAsAdministratorFlagsOffset] |= RunAsAdministratorFlag;
            File.WriteAllBytes(shortcutPath, bytes);
        }

        /// <summary>
        /// Gets the file an icon location refers to, so that it can be checked on the file system: without an
        /// icon index (as in <c>shell32.dll,3</c>) and with environment variables expanded.
        /// </summary>
        /// <param name="iconLocation">The icon location, as given.</param>
        /// <returns>The icon file.</returns>
        internal static string GetIconFile(string iconLocation)
        {
            return Environment.ExpandEnvironmentVariables(Regex.Replace(iconLocation, @",-?\d+$", string.Empty));
        }

        /// <summary>
        /// Determines whether a shortcut target is an address that can't be checked on the file system,
        /// such as <c>https://example.com</c>.
        /// </summary>
        /// <param name="target">The shortcut target.</param>
        /// <returns>True if the target is an absolute address with a scheme other than <c>file</c>.</returns>
        internal static bool IsWebAddress(string target)
        {
            return Uri.TryCreate(target, UriKind.Absolute, out var address) && !address.IsFile;
        }

        private static bool ItemExists(string path, Func<string, bool> itemExists)
        {
            // Test-Path returns false for a path it can't check, such as one on a drive that doesn't exist; do the same.
            try
            {
                return itemExists(path);
            }
            catch (Exception error) when (!(error is PipelineStoppedException))
            {
                return false;
            }
        }

        private static void EnsureDirectoryExists(string directory, Func<string, bool> itemExists, Action<string> newDirectory)
        {
            // Like the legacy function's Test-Path check, a file with the folder's name counts as existing, so that
            // saving the shortcut fails with a warning instead of creating the folder failing with an error.
            // PSHelper.EnsureDirectoryExists only looks for a folder, so it isn't used here.
            if (string.IsNullOrEmpty(directory) || itemExists(directory))
            {
                return;
            }

            newDirectory(directory);
        }

        private static void PinToTaskbar(string shortcutPath)
        {
            var shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application", throwOnError: true));
            var folder = ComObject.Invoke(shell, "NameSpace", BindingFlags.InvokeMethod, Path.GetDirectoryName(shortcutPath));
            var item = ComObject.Invoke(folder, "ParseName", BindingFlags.InvokeMethod, Path.GetFileName(shortcutPath));
            var verbs = ComObject.Invoke(item, "Verbs", BindingFlags.InvokeMethod);
            var count = (int)ComObject.Invoke(verbs, "Count", BindingFlags.GetProperty);

            for (var index = 0; index < count; index++)
            {
                var verb = ComObject.Invoke(verbs, "Item", BindingFlags.InvokeMethod, index);
                var name = ComObject.Invoke(verb, "Name", BindingFlags.GetProperty) as string;

                if (string.Equals(name, PinToTaskbarVerb, StringComparison.OrdinalIgnoreCase))
                {
                    ComObject.Invoke(verb, "DoIt", BindingFlags.InvokeMethod);
                }
            }
        }

        /// <summary>
        /// A shortcut file opened through the <c>WScript.Shell</c> COM object.
        /// </summary>
        private sealed class WshShortcut : IShellShortcut
        {
            private readonly object _shortcut;

            private WshShortcut(object shortcut)
            {
                _shortcut = shortcut;
            }

            public static IShellShortcut Open(string shortcutPath)
            {
                var shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", throwOnError: true));
                return new WshShortcut(ComObject.Invoke(shell, "CreateShortcut", BindingFlags.InvokeMethod, shortcutPath));
            }

            public string TargetPath
            {
                set { Set(nameof(TargetPath), value); }
            }

            public string WorkingDirectory
            {
                set { Set(nameof(WorkingDirectory), value); }
            }

            public string Arguments
            {
                set { Set(nameof(Arguments), value); }
            }

            public string IconLocation
            {
                set { Set(nameof(IconLocation), value); }
            }

            public string Description
            {
                set { Set(nameof(Description), value); }
            }

            public int WindowStyle
            {
                set { Set(nameof(WindowStyle), value); }
            }

            public void Save()
            {
                ComObject.Invoke(_shortcut, "Save", BindingFlags.InvokeMethod);
            }

            private void Set(string property, object value)
            {
                ComObject.Invoke(_shortcut, property, BindingFlags.SetProperty, value);
            }
        }

        private static class ComObject
        {
            /// <summary>
            /// Calls a member of a late-bound COM object, throwing the COM object's own exception on failure.
            /// </summary>
            public static object Invoke(object target, string name, BindingFlags flags, params object[] arguments)
            {
                if (target is null)
                {
                    throw new InvalidOperationException($"Cannot call '{name}' on a null COM object.");
                }

                try
                {
                    return target.GetType().InvokeMember(name, flags, null, target, arguments);
                }
                catch (TargetInvocationException error) when (error.InnerException != null)
                {
                    ExceptionDispatchInfo.Capture(error.InnerException).Throw();
                    throw;
                }
            }
        }
    }

    /// <summary>
    /// The properties of a shortcut file that <see cref="ShortcutHelper"/> sets.
    /// </summary>
    internal interface IShellShortcut
    {
        string TargetPath { set; }

        string WorkingDirectory { set; }

        string Arguments { set; }

        string IconLocation { set; }

        string Description { set; }

        int WindowStyle { set; }

        void Save();
    }
}
