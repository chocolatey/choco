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
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Management.Automation;
using System.Security;
using System.Text.RegularExpressions;
using System.Threading;
using Chocolatey.PowerShell.Shared;
using PackageVariables = chocolatey.StringResources.EnvironmentVariables.Package;
using SystemVariables = chocolatey.StringResources.EnvironmentVariables.System;

namespace Chocolatey.PowerShell.Helpers
{
    /// <summary>
    /// The inputs for running a native installer with <see cref="NativeInstaller.Install(PSCmdlet, ChocolateyInstallerOptions, CancellationToken)"/>.
    /// </summary>
    public class ChocolateyInstallerOptions
    {
        /// <summary>
        /// The name of the package, used in messages.
        /// </summary>
        public string PackageName { get; set; } = string.Empty;

        /// <summary>
        /// The type of installer: <c>exe</c>, <c>msi</c>, <c>msp</c>, or <c>msu</c>. When empty, the extension of the
        /// installer file is used.
        /// </summary>
        public string FileType { get; set; } = "exe";

        /// <summary>
        /// The arguments to pass to the installer.
        /// </summary>
        public string SilentArgs { get; set; } = string.Empty;

        /// <summary>
        /// The path to the 32-bit installer, or to an installer for any architecture.
        /// </summary>
        public string File { get; set; } = string.Empty;

        /// <summary>
        /// The path to the 64-bit installer.
        /// </summary>
        public string File64 { get; set; } = string.Empty;

        /// <summary>
        /// The exit codes of the installer that indicate success.
        /// </summary>
        public int[] ValidExitCodes { get; set; } = { 0 };
    }

    /// <summary>
    /// The inputs for running a native uninstaller with <see cref="NativeInstaller.Uninstall(PSCmdlet, ChocolateyUninstallerOptions, CancellationToken)"/>.
    /// </summary>
    public class ChocolateyUninstallerOptions
    {
        /// <summary>
        /// The name of the package, used in messages.
        /// </summary>
        public string PackageName { get; set; } = string.Empty;

        /// <summary>
        /// The type of uninstaller: <c>exe</c> or <c>msi</c>.
        /// </summary>
        public string FileType { get; set; } = "exe";

        /// <summary>
        /// The arguments to pass to the uninstaller. For <c>msi</c>, these follow <c>msiexec.exe /x</c>.
        /// </summary>
        public string SilentArgs { get; set; } = string.Empty;

        /// <summary>
        /// The path to the uninstaller, for the <c>exe</c> type.
        /// </summary>
        public string File { get; set; } = string.Empty;

        /// <summary>
        /// The exit codes of the uninstaller that indicate success.
        /// </summary>
        public int[] ValidExitCodes { get; set; } = { 0 };
    }

    /// <summary>
    /// Runs the native installers and uninstallers of packages, adding any arguments given to Chocolatey CLI.
    /// </summary>
    public static class NativeInstaller
    {
        private const string DoubledChocolateyFolderPattern = @"\\chocolatey\\chocolatey\\";
        private const string ChocolateyFolder = @"\chocolatey\";

        private const string InstallDirectoryWarning = @"Pro / Business supports a single, ubiquitous install directory option.
 Stop the hassle of determining how to pass install directory overrides
 to install arguments for each package / installer type.
 Check out Pro / Business - https://chocolatey.org/compare";

        private static readonly InstallerType[] _installerTypes = { InstallerType.Exe, InstallerType.Msi, InstallerType.Msp, InstallerType.Msu };
        private static readonly InstallerType[] _uninstallerTypes = { InstallerType.Exe, InstallerType.Msi };

        private static readonly Regex _installDirectoryArgumentPattern = new Regex(
            @"INSTALLDIR|TARGETDIR|dir\=|\/D\=",
            RegexOptions.IgnoreCase);

        // A quoted path is captured in the first group, and a path without quotes in the second.
        private static readonly Regex _pathArgumentPattern = new Regex(
            @"(?:['""])([a-zA-Z]\:\\[^'""]+)(?:[""'])|([a-zA-Z]\:\\[\S]+)",
            RegexOptions.IgnoreCase);

        /// <summary>
        /// Runs the native installer for a package after asserting that the current process is elevated.
        /// </summary>
        /// <param name="cmdlet">The cmdlet calling the method.</param>
        /// <param name="options">The installer to run and its arguments.</param>
        /// <param name="cancellationToken">A token that stops the installer when cancelled.</param>
        /// <exception cref="UnauthorizedAccessException">Thrown if the current process is not elevated.</exception>
        /// <exception cref="NotSupportedException">Thrown if a 32-bit installation is needed and there is no 32-bit installer.</exception>
        /// <exception cref="ArgumentException">Thrown if no installer file is given.</exception>
        /// <exception cref="InvalidDataException">Thrown if the installer has been marked as a text file.</exception>
        /// <exception cref="Win32Exception">Thrown if the installer could not be started.</exception>
        /// <exception cref="InvalidOperationException">Thrown if the exit code is not one of the valid exit codes.</exception>
        /// <exception cref="OperationCanceledException">Thrown if the <paramref name="cancellationToken"/> is cancelled.</exception>
        public static void Install(PSCmdlet cmdlet, ChocolateyInstallerOptions options, CancellationToken cancellationToken)
        {
            Install(
                cmdlet,
                options,
                ArchitectureWidth.Get(),
                processOptions => ProcessRunner.Run(cmdlet, processOptions, cancellationToken));
        }

        /// <summary>
        /// Runs the native installer for a package after asserting that the current process is elevated.
        /// </summary>
        /// <remarks>This overload exists for unit testing purposes.</remarks>
        /// <param name="cmdlet">The cmdlet calling the method.</param>
        /// <param name="options">The installer to run and its arguments.</param>
        /// <param name="architectureWidth">The architecture width of the operating system, 32 or 64.</param>
        /// <param name="runProcess">Runs the installer process and returns its exit code.</param>
        internal static void Install(
            PSCmdlet cmdlet,
            ChocolateyInstallerOptions options,
            int architectureWidth,
            Func<ChocolateyProcessOptions, int> runProcess)
        {
            Elevation.Assert();

            var forceX86 = string.Equals(EnvironmentHelper.GetVariable(PackageVariables.ChocolateyForceX86), "true", StringComparison.OrdinalIgnoreCase);
            var filePath = SelectInstallerFile(
                options.PackageName,
                options.File,
                options.File64,
                use32Bit: architectureWidth == 32 || forceX86,
                out var bitnessMessage);

            PSHelper.WriteHost(cmdlet, $"Installing {bitnessMessage}{options.PackageName}...");

            if (string.IsNullOrEmpty(options.FileType))
            {
                PSHelper.WriteDebug(cmdlet, "No FileType supplied. Using the file extension to determine FileType");
                options.FileType = Path.GetExtension(filePath).Replace(".", string.Empty);
            }

            var fileType = GetInstallerType(cmdlet, options.FileType, _installerTypes);

            EnvironmentHelper.SetVariable(PackageVariables.ChocolateyInstallerType, fileType.ToString().ToLowerInvariant());

            var additionalArgs = EnvironmentHelper.GetVariable(PackageVariables.ChocolateyInstallArguments);
            if (additionalArgs is null)
            {
                additionalArgs = string.Empty;
            }
            else if (_installDirectoryArgumentPattern.IsMatch(additionalArgs))
            {
                PSHelper.WriteWarning(cmdlet, InstallDirectoryWarning);
            }

            var overrideArgs = !string.IsNullOrEmpty(EnvironmentHelper.GetVariable(PackageVariables.ChocolateyInstallOverride));

            var silentArgs = RemoveDoubledChocolateyFolder(options.SilentArgs ?? string.Empty);
            additionalArgs = RemoveDoubledChocolateyFolder(additionalArgs);
            var updatedFilePath = RemoveDoubledChocolateyFolder(filePath);
            if (File.Exists(updatedFilePath))
            {
                filePath = updatedFilePath;
            }

            CreateIgnoreFile(cmdlet, filePath);

            var workingDirectory = GetInstallerWorkingDirectory(cmdlet, filePath);

            EnsureArgumentDirectoriesExist(cmdlet, silentArgs, additionalArgs);

            if (overrideArgs)
            {
                PSHelper.WriteHost(cmdlet, $"Overriding package arguments with '{additionalArgs}' (replacing '{silentArgs}')");
            }

            var (exeToRun, arguments) = GetInstallCommand(
                fileType,
                filePath,
                silentArgs,
                additionalArgs,
                overrideArgs,
                EnvironmentHelper.GetVariable(SystemVariables.SystemRoot));

            var exitCode = runProcess(new ChocolateyProcessOptions
            {
                Statements = arguments,
                ExeToRun = exeToRun,
                ValidExitCodes = options.ValidExitCodes,
                WorkingDirectory = workingDirectory ?? string.Empty,
            });

            EnvironmentHelper.SetVariable(PackageVariables.ChocolateyExitCode, exitCode.ToString());

            PSHelper.WriteHost(cmdlet, $"{options.PackageName} has been installed.");
        }

        /// <summary>
        /// Runs the native uninstaller for a package after asserting that the current process is elevated.
        /// </summary>
        /// <param name="cmdlet">The cmdlet calling the method.</param>
        /// <param name="options">The uninstaller to run and its arguments.</param>
        /// <param name="cancellationToken">A token that stops the uninstaller when cancelled.</param>
        /// <exception cref="UnauthorizedAccessException">Thrown if the current process is not elevated.</exception>
        /// <exception cref="InvalidDataException">Thrown if the uninstaller has been marked as a text file.</exception>
        /// <exception cref="Win32Exception">Thrown if the uninstaller could not be started.</exception>
        /// <exception cref="InvalidOperationException">Thrown if the exit code is not one of the valid exit codes.</exception>
        /// <exception cref="OperationCanceledException">Thrown if the <paramref name="cancellationToken"/> is cancelled.</exception>
        public static void Uninstall(PSCmdlet cmdlet, ChocolateyUninstallerOptions options, CancellationToken cancellationToken)
        {
            Uninstall(cmdlet, options, processOptions => ProcessRunner.Run(cmdlet, processOptions, cancellationToken));
        }

        /// <summary>
        /// Runs the native uninstaller for a package after asserting that the current process is elevated.
        /// </summary>
        /// <remarks>This overload exists for unit testing purposes.</remarks>
        /// <param name="cmdlet">The cmdlet calling the method.</param>
        /// <param name="options">The uninstaller to run and its arguments.</param>
        /// <param name="runProcess">Runs the uninstaller process and returns its exit code.</param>
        internal static void Uninstall(
            PSCmdlet cmdlet,
            ChocolateyUninstallerOptions options,
            Func<ChocolateyProcessOptions, int> runProcess)
        {
            Elevation.Assert();

            PSHelper.WriteHost(cmdlet, $"Uninstalling {options.PackageName}...");

            var additionalArgs = EnvironmentHelper.GetVariable(PackageVariables.ChocolateyInstallArguments) ?? string.Empty;
            var overrideArgs = !string.IsNullOrEmpty(EnvironmentHelper.GetVariable(PackageVariables.ChocolateyInstallOverride));

            var fileType = GetInstallerType(cmdlet, options.FileType, _uninstallerTypes);

            if (overrideArgs)
            {
                PSHelper.WriteHost(cmdlet, $"Overriding package arguments with '{additionalArgs}'");
            }

            var command = GetUninstallCommand(
                fileType,
                options.File,
                options.SilentArgs ?? string.Empty,
                additionalArgs,
                overrideArgs,
                EnvironmentHelper.GetVariable(SystemVariables.SystemRoot));

            runProcess(new ChocolateyProcessOptions
            {
                Statements = command.Arguments,
                ExeToRun = command.ExeToRun,
                ValidExitCodes = options.ValidExitCodes,
            });

            PSHelper.WriteHost(cmdlet, $"{options.PackageName} has been uninstalled.");
        }

        /// <summary>
        /// Gets the error record for an exception thrown by <see cref="Install(PSCmdlet, ChocolateyInstallerOptions, CancellationToken)"/>
        /// or <see cref="Uninstall(PSCmdlet, ChocolateyUninstallerOptions, CancellationToken)"/>.
        /// Lack of elevation and cancellation are not covered, and are left to the calling command.
        /// </summary>
        /// <param name="error">The exception thrown while running the installer or uninstaller.</param>
        /// <param name="errorId">The error ID of the calling command, which is prefixed to the error ID of the record.</param>
        /// <param name="target">The target of the error.</param>
        /// <param name="errorRecord">The error record, or <see langword="null"/> if the exception is not one this method covers.</param>
        /// <returns><see langword="true"/> if the exception is covered, otherwise <see langword="false"/>.</returns>
        public static bool TryGetErrorRecord(Exception error, string errorId, object target, out ErrorRecord errorRecord)
        {
            switch (error)
            {
                case InvalidDataException _:
                    errorRecord = new ErrorRecord(error, $"{errorId}.FileIsText", ErrorCategory.InvalidData, target);
                    break;

                case Win32Exception _:
                    errorRecord = new ErrorRecord(error, $"{errorId}.ProcessNotStarted", ErrorCategory.OpenError, target);
                    break;

                case NotSupportedException _:
                    errorRecord = new ErrorRecord(error, $"{errorId}.ArchitectureNotSupported", ErrorCategory.NotImplemented, target);
                    break;

                case ArgumentException _:
                    errorRecord = new ErrorRecord(error, $"{errorId}.FileNotSpecified", ErrorCategory.InvalidArgument, target);
                    break;

                case InvalidOperationException _:
                    errorRecord = new ErrorRecord(error, $"{errorId}.ExitCodeNotValid", ErrorCategory.InvalidResult, target);
                    break;

                default:
                    errorRecord = null;
                    break;
            }

            return errorRecord != null;
        }

        /// <summary>
        /// Gets the path that the installer of a package is downloaded to, creating its folder if needed.
        /// </summary>
        /// <param name="packageName">The name of the package.</param>
        /// <param name="fileType">The type of installer, used as the extension of the file.</param>
        /// <returns>The path to download the installer to.</returns>
        public static string GetDownloadFilePath(string packageName, string fileType)
        {
            var tempDirectory = GetDownloadDirectory(
                EnvironmentHelper.GetVariable(SystemVariables.Temp),
                EnvironmentHelper.GetVariable(PackageVariables.ChocolateyPackageName),
                EnvironmentHelper.GetVariable(PackageVariables.ChocolateyPackageVersion));

            if (!Directory.Exists(tempDirectory))
            {
                Directory.CreateDirectory(tempDirectory);
            }

            var extension = (fileType ?? string.Empty).ToLowerInvariant();

            return Path.Combine(tempDirectory, $"{packageName}Install.{extension}");
        }

        /// <summary>
        /// Chooses the installer to run in place when it is not downloaded: the 64-bit one on a 64-bit operating
        /// system, unless there is none or the user has asked for 32-bit.
        /// </summary>
        /// <param name="cmdlet">The cmdlet calling the method.</param>
        /// <param name="url">The location of the 32-bit installer.</param>
        /// <param name="url64Bit">The location of the 64-bit installer.</param>
        /// <returns>The location of the installer to run.</returns>
        public static string SelectOriginalLocation(PSCmdlet cmdlet, string url, string url64Bit)
        {
            return SelectOriginalLocation(
                cmdlet,
                url,
                url64Bit,
                ArchitectureWidth.Get(),
                EnvironmentHelper.GetVariable(PackageVariables.ChocolateyForceX86));
        }

        /// <summary>
        /// Chooses the installer to run in place when it is not downloaded.
        /// </summary>
        /// <remarks>This overload exists for unit testing purposes.</remarks>
        internal static string SelectOriginalLocation(PSCmdlet cmdlet, string url, string url64Bit, int architectureWidth, string forceX86)
        {
            if (architectureWidth != 64)
            {
                return url;
            }

            if (!string.IsNullOrEmpty(forceX86))
            {
                PSHelper.WriteDebug(cmdlet, "User specified '-x86' so forcing 32-bit");
                return url;
            }

            return string.IsNullOrEmpty(url64Bit) ? url : url64Bit;
        }

        /// <summary>
        /// Gets the installer type named by <paramref name="fileType"/>, warning and using <see cref="InstallerType.Exe"/>
        /// if it is not one of the <paramref name="supportedTypes"/>.
        /// </summary>
        /// <param name="cmdlet">The cmdlet calling the method.</param>
        /// <param name="fileType">The name of the installer type, in any case.</param>
        /// <param name="supportedTypes">The installer types that can be used.</param>
        /// <returns>The installer type to use.</returns>
        internal static InstallerType GetInstallerType(PSCmdlet cmdlet, string fileType, params InstallerType[] supportedTypes)
        {
            if (PSHelper.TryConvertTo<InstallerType>(fileType, out var installerType) && supportedTypes.Contains(installerType))
            {
                return installerType;
            }

            PSHelper.WriteWarning(cmdlet, $"FileType '{fileType}' is unrecognized, using 'exe' instead.");
            return InstallerType.Exe;
        }

        /// <summary>
        /// Gets the folder that the installer of a package is downloaded to.
        /// </summary>
        internal static string GetDownloadDirectory(string tempDirectory, string packageName, string packageVersion)
        {
            var directory = Path.Combine(tempDirectory ?? string.Empty, packageName ?? string.Empty);
            if (!(packageVersion is null))
            {
                directory = Path.Combine(directory, packageVersion);
            }

            return RemoveDoubledChocolateyFolder(directory);
        }

        /// <summary>
        /// Chooses the installer file for the architecture.
        /// </summary>
        /// <param name="packageName">The name of the package, used in messages.</param>
        /// <param name="file">The 32-bit installer, or an installer for any architecture.</param>
        /// <param name="file64">The 64-bit installer.</param>
        /// <param name="use32Bit">Whether the 32-bit installer is needed.</param>
        /// <param name="bitnessMessage">The architecture to name in the installing message, when there was a choice.</param>
        /// <returns>The installer file.</returns>
        /// <exception cref="NotSupportedException">Thrown if the 32-bit installer is needed and there is none.</exception>
        /// <exception cref="ArgumentException">Thrown if neither installer is given.</exception>
        internal static string SelectInstallerFile(string packageName, string file, string file64, bool use32Bit, out string bitnessMessage)
        {
            bitnessMessage = string.Empty;
            var filePath = file;

            if (use32Bit)
            {
                if (string.IsNullOrEmpty(file))
                {
                    throw new NotSupportedException($"32-bit installation is not supported for {packageName}");
                }

                if (!string.IsNullOrEmpty(file64))
                {
                    bitnessMessage = "32-bit ";
                }
            }
            else if (!string.IsNullOrEmpty(file64))
            {
                filePath = file64;
                bitnessMessage = "64-bit ";
            }

            if (string.IsNullOrEmpty(filePath))
            {
                throw new ArgumentException("Package parameters incorrect, either File or File64 must be specified.");
            }

            return filePath;
        }

        /// <summary>
        /// Gets the executable and arguments that run an installer.
        /// </summary>
        /// <param name="fileType">The type of installer: <c>exe</c>, <c>msi</c>, <c>msp</c>, or <c>msu</c>.</param>
        /// <param name="filePath">The installer file.</param>
        /// <param name="silentArgs">The arguments from the package.</param>
        /// <param name="additionalArgs">The arguments given to Chocolatey CLI.</param>
        /// <param name="overrideArgs">Whether the arguments given to Chocolatey CLI replace those of the package.</param>
        /// <param name="systemRoot">The Windows folder.</param>
        internal static (string ExeToRun, string Arguments) GetInstallCommand(
            InstallerType fileType,
            string filePath,
            string silentArgs,
            string additionalArgs,
            bool overrideArgs,
            string systemRoot)
        {
            string exeToRun;
            string installerArgs;
            switch (fileType)
            {
                case InstallerType.Msi:
                    exeToRun = $@"{systemRoot}\System32\msiexec.exe";
                    installerArgs = $"/i \"{filePath}\"";
                    break;

                case InstallerType.Msp:
                    exeToRun = $@"{systemRoot}\System32\msiexec.exe";
                    installerArgs = $"/update \"{filePath}\"";
                    break;

                case InstallerType.Msu:
                    exeToRun = $@"{systemRoot}\System32\wusa.exe";
                    installerArgs = $"\"{filePath}\"";
                    break;

                default:
                    exeToRun = filePath;
                    installerArgs = string.Empty;
                    break;
            }

            var arguments = overrideArgs
                ? JoinArguments(installerArgs, additionalArgs)
                : JoinArguments(installerArgs, silentArgs, additionalArgs);

            return (exeToRun, arguments);
        }

        /// <summary>
        /// Gets the executable and arguments that run an uninstaller.
        /// </summary>
        /// <param name="fileType">The type of uninstaller: <c>exe</c> or <c>msi</c>.</param>
        /// <param name="filePath">The uninstaller file, for the <c>exe</c> type.</param>
        /// <param name="silentArgs">The arguments from the package.</param>
        /// <param name="additionalArgs">The arguments given to Chocolatey CLI.</param>
        /// <param name="overrideArgs">Whether the arguments given to Chocolatey CLI replace those of the package.</param>
        /// <param name="systemRoot">The Windows folder.</param>
        internal static (string ExeToRun, string Arguments) GetUninstallCommand(
            InstallerType fileType,
            string filePath,
            string silentArgs,
            string additionalArgs,
            bool overrideArgs,
            string systemRoot)
        {
            if (fileType == InstallerType.Msi)
            {
                var arguments = overrideArgs
                    ? $"/x {additionalArgs}"
                    : $"/x {silentArgs} {additionalArgs}";

                return ($@"{systemRoot}\System32\msiexec.exe", arguments);
            }

            return (filePath, overrideArgs ? additionalArgs : $"{silentArgs} {additionalArgs}");
        }

        /// <summary>
        /// Gets the paths of files that are given in installer arguments, such as log files.
        /// </summary>
        /// <param name="arguments">The installer arguments.</param>
        /// <returns>The paths, without any quotes around them.</returns>
        internal static IEnumerable<string> GetPathsInArguments(params string[] arguments)
        {
            foreach (var argument in arguments)
            {
                foreach (Match match in _pathArgumentPattern.Matches(argument ?? string.Empty))
                {
                    yield return match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value;
                }
            }
        }

        private static void EnsureArgumentDirectoriesExist(PSCmdlet cmdlet, params string[] arguments)
        {
            // Installers can fail to write a log file to a folder that does not exist, so the folders of any paths
            // in the arguments are created. Failing to create one does not stop the installation.
            foreach (var path in GetPathsInArguments(arguments))
            {
                try
                {
                    var directory = Path.GetFullPath(Path.GetDirectoryName(path));
                    PSHelper.WriteDebug(cmdlet, $"Ensuring '{directory}' exists");
                    if (!Directory.Exists(directory))
                    {
                        Directory.CreateDirectory(directory);
                    }
                }
                catch (Exception error) when (IsFileSystemError(error))
                {
                    PSHelper.WriteDebug(cmdlet, $"Error ensuring directories exist -  {error.Message}");
                }
            }
        }

        private static void CreateIgnoreFile(PSCmdlet cmdlet, string filePath)
        {
            // An installer inside the Chocolatey folder gets a .ignore file next to it, so no shim is created for it.
            var installLocation = EnvironmentHelper.GetVariable(SystemVariables.ChocolateyInstall);
            var ignoreFile = filePath + ".ignore";
            if (string.IsNullOrEmpty(installLocation)
                || ignoreFile.IndexOf(installLocation, StringComparison.OrdinalIgnoreCase) == -1)
            {
                return;
            }

            try
            {
                File.WriteAllText(ignoreFile, string.Empty);
            }
            catch (Exception error) when (IsFileSystemError(error))
            {
                PSHelper.WriteWarning(cmdlet, $"Unable to generate '{ignoreFile}'");
            }
        }

        private static string GetInstallerWorkingDirectory(PSCmdlet cmdlet, string filePath)
        {
            try
            {
                return Path.GetDirectoryName(filePath);
            }
            catch (Exception error) when (error is ArgumentException || error is PathTooLongException)
            {
                PSHelper.WriteWarning(cmdlet, $"Unable to set the working directory for installer to location of '{filePath}'");
                return EnvironmentHelper.GetVariable(SystemVariables.Temp);
            }
        }

        private static string JoinArguments(params string[] arguments)
        {
            return string.Join(" ", arguments.Where(argument => !string.IsNullOrEmpty(argument)));
        }

        private static string RemoveDoubledChocolateyFolder(string value)
        {
            return Regex.Replace(value, DoubledChocolateyFolderPattern, ChocolateyFolder, RegexOptions.IgnoreCase);
        }

        private static bool IsFileSystemError(Exception error)
        {
            return error is IOException
                || error is UnauthorizedAccessException
                || error is ArgumentException
                || error is NotSupportedException
                || error is SecurityException;
        }
    }
}
