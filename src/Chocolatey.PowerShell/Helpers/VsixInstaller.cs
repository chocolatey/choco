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
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management.Automation;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;
using PackageVariables = chocolatey.StringResources.EnvironmentVariables.Package;

namespace Chocolatey.PowerShell.Helpers
{
    /// <summary>
    /// Finds the VSIX installer of a Visual Studio installation, and installs VSIX packages with it.
    /// </summary>
    public class VsixInstaller
    {
        /// <summary>
        /// The exit code of the VSIX installer when the package is already installed.
        /// </summary>
        internal const int AlreadyInstalledExitCode = 1001;

        private const int MinimumVisualStudioVersion = 10;
        private const string VisualStudioKeyPath = @"SOFTWARE\Microsoft\VisualStudio";
        private const string InstallDirValueName = "InstallDir";
        private const string InstallerFileName = "VsixInstaller.exe";

        private static readonly Regex _versionKeyName = new Regex(@"^[0-9\.]+$");

        private readonly PSCmdlet _cmdlet;
        private readonly CancellationToken _cancellationToken;

        /// <summary>
        /// Creates a helper that writes its messages through the <paramref name="cmdlet"/>.
        /// </summary>
        /// <param name="cmdlet">The cmdlet calling the helper.</param>
        /// <param name="cancellationToken">A token that stops the VSIX installer when cancelled.</param>
        public VsixInstaller(PSCmdlet cmdlet, CancellationToken cancellationToken)
        {
            _cmdlet = cmdlet;
            _cancellationToken = cancellationToken;
        }

        /// <summary>
        /// Finds the VSIX installer of a Visual Studio installation, from the 32-bit view of the registry.
        /// </summary>
        /// <param name="visualStudioVersion">The major version of Visual Studio, or <c>0</c> for the most recent version.</param>
        /// <returns>The path to the VSIX installer.</returns>
        /// <exception cref="InvalidOperationException">Thrown if no matching version of Visual Studio is installed.</exception>
        /// <exception cref="NotSupportedException">Thrown if the version of Visual Studio cannot install VSIX packages.</exception>
        public static string FindInstaller(int visualStudioVersion)
        {
            using (var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32))
            using (var visualStudioKey = baseKey.OpenSubKey(VisualStudioKeyPath))
            {
                return FindInstaller(visualStudioKey, visualStudioVersion);
            }
        }

        /// <summary>
        /// Finds the VSIX installer of a Visual Studio installation under the given registry key. Prefer
        /// <see cref="FindInstaller(int)"/>; this overload exists for unit tests.
        /// </summary>
        /// <param name="visualStudioKey">The key with a subkey for each version of Visual Studio, or <c>null</c> if there is none.</param>
        /// <param name="visualStudioVersion">The major version of Visual Studio, or <c>0</c> for the most recent version.</param>
        /// <returns>The path to the VSIX installer.</returns>
        /// <exception cref="InvalidOperationException">Thrown if no matching version of Visual Studio is installed.</exception>
        /// <exception cref="NotSupportedException">Thrown if the version of Visual Studio cannot install VSIX packages.</exception>
        internal static string FindInstaller(RegistryKey visualStudioKey, int visualStudioVersion)
        {
            var versionName = visualStudioKey is null
                ? null
                : FindVersionKeyName(visualStudioKey, visualStudioVersion);

            if (versionName is null)
            {
                throw new InvalidOperationException("Visual Studio is not installed or the specified version is not present.");
            }

            if (GetMajorVersion(versionName) < MinimumVisualStudioVersion)
            {
                throw new NotSupportedException($"This installed VS version, {versionName}, does not support installing VSIX packages. Version {MinimumVisualStudioVersion} is the minimum acceptable version.");
            }

            string installDirectory;
            using (var versionKey = visualStudioKey.OpenSubKey(versionName))
            {
                installDirectory = versionKey?.GetValue(InstallDirValueName) as string;
            }

            if (string.IsNullOrEmpty(installDirectory))
            {
                throw new InvalidOperationException("Visual Studio is not installed or the specified version is not present.");
            }

            return Path.Combine(installDirectory, InstallerFileName);
        }

        /// <summary>
        /// Gets the path that a VSIX package is downloaded to before it is installed.
        /// </summary>
        /// <param name="tempDirectory">The temporary folder.</param>
        /// <param name="packageName">The name of the package, from which any spaces are removed.</param>
        /// <returns>The path of the downloaded VSIX package.</returns>
        public static string GetDownloadPath(string tempDirectory, string packageName)
        {
            return Path.Combine(tempDirectory, packageName.Replace(" ", string.Empty) + ".vsix");
        }

        /// <summary>
        /// Gets whether an exit code of the VSIX installer means that the package is installed.
        /// </summary>
        /// <param name="exitCode">The exit code of the VSIX installer.</param>
        /// <returns><c>true</c> if the exit code is zero or less, or means that the package was already installed.</returns>
        public static bool IsSuccessExitCode(int exitCode)
        {
            return exitCode <= 0 || exitCode == AlreadyInstalledExitCode;
        }

        /// <summary>
        /// Installs a VSIX package quietly with the VSIX installer and waits for the installer to exit.
        /// </summary>
        /// <param name="installer">The path to the VSIX installer.</param>
        /// <param name="installFile">The path to the VSIX package.</param>
        /// <returns>The exit code of the VSIX installer.</returns>
        /// <exception cref="Win32Exception">Thrown if the VSIX installer could not be started.</exception>
        /// <exception cref="OperationCanceledException">Thrown if the command is stopped before the installer exits.</exception>
        public int Install(string installer, string installFile)
        {
            if (ScriptHelper.IsInstallDirectoryOverridden(
                EnvironmentHelper.GetVariable(PackageVariables.ChocolateyPackageName),
                EnvironmentHelper.GetVariable(PackageVariables.ChocolateyInstallDirectoryPackage)))
            {
                PSHelper.WriteWarning(_cmdlet, "Install Directory override not available for VSIX packages.");
            }

            PSHelper.WriteHost(_cmdlet, $"Installing {installFile} using {installer}");

            return RunInstaller(installer, GetInstallerArguments(installFile));
        }

        /// <summary>
        /// Gets the arguments that make the VSIX installer install a package quietly.
        /// </summary>
        /// <param name="installFile">The path to the VSIX package.</param>
        internal static string GetInstallerArguments(string installFile)
        {
            return $"/q \"{installFile}\"";
        }

        /// <summary>
        /// Runs the VSIX installer and waits for it to exit. The installer is stopped if the command is stopped.
        /// </summary>
        /// <param name="installer">The path to the VSIX installer.</param>
        /// <param name="arguments">The arguments to pass to the installer.</param>
        /// <returns>The exit code of the installer.</returns>
        protected virtual int RunInstaller(string installer, string arguments)
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = installer,
                Arguments = arguments,
                UseShellExecute = true,
            };

            using (var process = Process.Start(startInfo))
            {
                try
                {
                    Task.Run(() => process.WaitForExit()).Wait(_cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    StopProcess(process);
                    throw;
                }

                return process.ExitCode;
            }
        }

        private static string FindVersionKeyName(RegistryKey visualStudioKey, int visualStudioVersion)
        {
            var versionNames = visualStudioKey.GetSubKeyNames().Where(name => HasInstallDir(visualStudioKey, name));

            if (visualStudioVersion == 0)
            {
                return versionNames
                    .Where(name => _versionKeyName.IsMatch(name))
                    .OrderByDescending(GetMajorVersion)
                    .FirstOrDefault();
            }

            var expectedName = visualStudioVersion.ToString(CultureInfo.InvariantCulture) + ".0";
            return versionNames.FirstOrDefault(name => name == expectedName);
        }

        private static bool HasInstallDir(RegistryKey visualStudioKey, string versionName)
        {
            using (var versionKey = visualStudioKey.OpenSubKey(versionName))
            {
                return versionKey?.GetValueNames().Contains(InstallDirValueName, StringComparer.OrdinalIgnoreCase) == true;
            }
        }

        private static double GetMajorVersion(string versionName)
        {
            return double.TryParse(versionName, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var version)
                ? version
                : double.MinValue;
        }

        private static void StopProcess(Process process)
        {
            try
            {
                if (!process.HasExited)
                {
                    process.Kill();
                }
            }
            catch (InvalidOperationException)
            {
                // The process exited before it could be stopped.
            }
            catch (Win32Exception)
            {
                // The process is exiting or could not be stopped; either way there is nothing more to do.
            }
        }
    }
}
