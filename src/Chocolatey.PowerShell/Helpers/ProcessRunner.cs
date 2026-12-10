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
using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management.Automation;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using SystemVariables = chocolatey.StringResources.EnvironmentVariables.System;
using PackageVariables = chocolatey.StringResources.EnvironmentVariables.Package;

namespace Chocolatey.PowerShell.Helpers
{
    /// <summary>
    /// The inputs for running a process with <see cref="ProcessRunner"/>.
    /// </summary>
    public class ChocolateyProcessOptions
    {
        /// <summary>
        /// The arguments to pass to <see cref="ExeToRun"/>, or the PowerShell statements to run.
        /// </summary>
        public string Statements { get; set; } = string.Empty;

        /// <summary>
        /// The executable to run. <c>powershell</c> runs the <see cref="Statements"/> with Windows PowerShell.
        /// </summary>
        public string ExeToRun { get; set; } = "powershell";

        /// <summary>
        /// Whether to assert that the current process is elevated before running the process.
        /// </summary>
        public bool RequireElevation { get; set; } = true;

        /// <summary>
        /// Whether to start the process with a minimized window.
        /// </summary>
        public bool Minimized { get; set; }

        /// <summary>
        /// Whether to skip the pause at the end of PowerShell statements.
        /// </summary>
        public bool NoSleep { get; set; }

        /// <summary>
        /// The exit codes that indicate success.
        /// </summary>
        public int[] ValidExitCodes { get; set; } = { 0 };

        /// <summary>
        /// The working directory for the process. When empty, the current file system location is used.
        /// </summary>
        public string WorkingDirectory { get; set; } = string.Empty;

        /// <summary>
        /// Arguments to add to the end of the arguments, which are not written to any log.
        /// </summary>
        public string SensitiveStatements { get; set; } = string.Empty;
    }

    /// <summary>
    /// Runs a process for a package, reporting its output and checking its exit code.
    /// </summary>
    public static class ProcessRunner
    {
        private const int FileIsNotExecutableExitCode = 4;

        private static readonly int[] _chocolateySuccessCodes = { 0, 1605, 1614, 1641, 3010 };

        /// <summary>
        /// Runs a process, writing its standard output to the verbose stream and its standard error to the host, and
        /// waits for it to exit.
        /// </summary>
        /// <param name="cmdlet">The cmdlet calling the method.</param>
        /// <param name="options">The process to run and how to run it.</param>
        /// <param name="cancellationToken">A token that stops the process when cancelled.</param>
        /// <returns>The exit code of the process, or <c>0</c> for a valid exit code that is not a Chocolatey success code.</returns>
        /// <exception cref="UnauthorizedAccessException">Thrown if elevation is required and the current process is not elevated.</exception>
        /// <exception cref="InvalidDataException">Thrown if the executable has been marked as a text file.</exception>
        /// <exception cref="Win32Exception">Thrown if the process could not be started.</exception>
        /// <exception cref="InvalidOperationException">Thrown if the exit code is not one of the valid exit codes.</exception>
        /// <exception cref="OperationCanceledException">Thrown if the <paramref name="cancellationToken"/> is cancelled.</exception>
        public static int Run(PSCmdlet cmdlet, ChocolateyProcessOptions options, CancellationToken cancellationToken)
        {
            if (options.RequireElevation)
            {
                Elevation.Assert();
            }

            var statements = RemoveNullCharacters(options.Statements ?? string.Empty);
            var exeToRun = RemoveNullCharacters(options.ExeToRun ?? string.Empty).Trim().Trim('\'', '"');
            var systemRoot = EnvironmentHelper.GetVariable(SystemVariables.SystemRoot);

            string arguments;
            string debugMessage;
            if (string.Equals(exeToRun, "powershell", StringComparison.OrdinalIgnoreCase))
            {
                exeToRun = $@"{systemRoot}\System32\WindowsPowerShell\v1.0\powershell.exe";
                var helpersModulePath = Path.Combine(PSHelper.GetInstallLocation(cmdlet), "helpers", "chocolateyInstaller.psm1");
                var block = GetPowerShellBlock(statements, options.NoSleep, helpersModulePath);
                arguments = GetPowerShellArguments(block);
                debugMessage = string.Join(
                    separator: Environment.NewLine,
                    "Running powershell block:",
                    block,
                    "This may take a while, depending on the statements.");
            }
            else
            {
                arguments = statements;
                debugMessage = $"Running [\"{exeToRun}\" {arguments}]. This may take a while, depending on the statements.";
            }

            PSHelper.WriteDebug(cmdlet, debugMessage);

            if (File.Exists(Path.GetFullPath(exeToRun) + ".istext"))
            {
                PSHelper.SetExitCode(cmdlet, FileIsNotExecutableExitCode);
                throw new InvalidDataException($"The file was a text file but is attempting to be run as an executable - '{exeToRun}'");
            }

            if (string.Equals(exeToRun, "msiexec", StringComparison.OrdinalIgnoreCase)
                || string.Equals(exeToRun, "msiexec.exe", StringComparison.OrdinalIgnoreCase))
            {
                exeToRun = $@"{systemRoot}\System32\msiexec.exe";
            }

            if (!File.Exists(exeToRun) && exeToRun.IndexOf("msiexec", StringComparison.OrdinalIgnoreCase) == -1)
            {
                PSHelper.WriteWarning(cmdlet, $"May not be able to find '{exeToRun}'. Please use full path for executables.");
            }

            var workingDirectory = string.IsNullOrEmpty(options.WorkingDirectory)
                ? GetDefaultWorkingDirectory(PSHelper.GetCurrentLocation(cmdlet), EnvironmentHelper.GetVariable(SystemVariables.Temp))
                : options.WorkingDirectory;

            var startInfo = new ProcessStartInfo
            {
                FileName = exeToRun,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                WorkingDirectory = workingDirectory,
            };

            if (!string.IsNullOrEmpty(arguments))
            {
                startInfo.Arguments = arguments;
            }

            if (!string.IsNullOrEmpty(options.SensitiveStatements))
            {
                PSHelper.WriteHost(cmdlet, "Sensitive arguments have been passed. Adding to arguments.");
                startInfo.Arguments += " " + options.SensitiveStatements;
            }

            if (options.Minimized)
            {
                startInfo.WindowStyle = ProcessWindowStyle.Minimized;
            }

            var exitCode = RunProcess(cmdlet, startInfo, cancellationToken);

            PSHelper.WriteDebug(cmdlet, $"Command [\"{exeToRun}\" {arguments}] exited with '{exitCode}'.");

            var exitCodeMessage = GetExitCodeMessage(exitCode, EnvironmentHelper.GetVariable(PackageVariables.ChocolateyPackageName));
            string specificMessage;
            if (string.IsNullOrEmpty(exitCodeMessage))
            {
                specificMessage = "See log for possible error messages.";
            }
            else
            {
                specificMessage = $"Exit code indicates the following: {exitCodeMessage}.";
                PSHelper.WriteWarning(cmdlet, exitCodeMessage);
            }

            if (options.ValidExitCodes?.Contains(exitCode) != true)
            {
                PSHelper.SetExitCode(cmdlet, exitCode);
                throw new InvalidOperationException($"Running [\"{exeToRun}\" {arguments}] was not successful. Exit code was '{exitCode}'. {specificMessage}");
            }

            if (!IsChocolateySuccessCode(exitCode))
            {
                PSHelper.WriteWarning(cmdlet, $"Exit code '{exitCode}' was considered valid by script, but not as a Chocolatey success code. Returning '0'.");
                exitCode = 0;
            }

            return exitCode;
        }

        /// <summary>
        /// Gets the PowerShell code that runs the <paramref name="statements"/> after importing Chocolatey's helpers.
        /// </summary>
        /// <param name="statements">The PowerShell statements to run.</param>
        /// <param name="noSleep">Whether to skip the pause after the statements.</param>
        /// <param name="helpersModulePath">The path to Chocolatey's helpers module.</param>
        internal static string GetPowerShellBlock(string statements, bool noSleep, string helpersModulePath)
        {
            return string.Format(
                PowerShellBlockTemplate,
                noSleep ? "True" : "False",
                helpersModulePath,
                statements);
        }

        // {0} is True or False, {1} the path to the helpers module, and {2} the statements.
        // Braces that are part of the PowerShell code are doubled.
        private const string PowerShellBlockTemplate = @"      $noSleep = ${0}
      #$env:ChocolateyEnvironmentDebug='false'
      #$env:ChocolateyEnvironmentVerbose='false'
      & import-module -name '{1}' -Verbose:$false | Out-Null;
      try{{
        $progressPreference=""SilentlyContinue""
        {2}
        if(!$noSleep){{start-sleep 6}}
      }}
      catch{{
        if(!$noSleep){{start-sleep 8}}
        throw
      }}";

        /// <summary>
        /// Gets the arguments for <c>powershell.exe</c> that run the <paramref name="block"/>.
        /// </summary>
        /// <param name="block">The PowerShell code to run.</param>
        internal static string GetPowerShellArguments(string block)
        {
            var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(block));
            return $"-NoLogo -NonInteractive -NoProfile -ExecutionPolicy Bypass -InputFormat Text -OutputFormat Text -EncodedCommand {encoded}";
        }

        /// <summary>
        /// Gets the working directory to use when none is given: the current file system location, unless there is
        /// none or it is a UNC path, in which case the temporary directory is used.
        /// </summary>
        /// <param name="fileSystemLocation">The current file system location.</param>
        /// <param name="tempDirectory">The temporary directory.</param>
        internal static string GetDefaultWorkingDirectory(string fileSystemLocation, string tempDirectory)
        {
            if (string.IsNullOrEmpty(fileSystemLocation) || fileSystemLocation.StartsWith(@"\\", StringComparison.Ordinal))
            {
                return tempDirectory;
            }

            return fileSystemLocation;
        }

        /// <summary>
        /// Gets whether Chocolatey treats the <paramref name="exitCode"/> as a success.
        /// </summary>
        /// <param name="exitCode">The exit code of the process.</param>
        internal static bool IsChocolateySuccessCode(int exitCode)
        {
            return _chocolateySuccessCodes.Contains(exitCode);
        }

        /// <summary>
        /// Gets the explanation of a known installer exit code, or an empty string if the exit code is not known.
        /// </summary>
        /// <param name="exitCode">The exit code of the process.</param>
        /// <param name="packageName">The name of the package being installed.</param>
        internal static string GetExitCodeMessage(int exitCode, string packageName)
        {
            var addendum = $" This is most likely an issue with the '{packageName}' package and not with Chocolatey itself. Please follow up with the package maintainer(s) directly.";

            switch (exitCode)
            {
                // NSIS - http://nsis.sourceforge.net/Docs/AppendixD.html
                // InnoSetup - http://www.jrsoftware.org/ishelp/index.php?topic=setupexitcodes
                case 2:
                    return "Setup was cancelled.";
                case 3:
                    return "A fatal error occurred when preparing or moving to next install phase. Check to be sure you have enough memory to perform an installation and try again.";
                case 4:
                    return "A fatal error occurred during installation process." + addendum;
                case 5:
                    return "User (you) cancelled the installation.";
                case 6:
                    return "Setup process was forcefully terminated by the debugger.";
                case 7:
                    return "While preparing to install, it was determined setup cannot proceed with the installation. Please be sure the software can be installed on your system.";
                case 8:
                    return "While preparing to install, it was determined setup cannot proceed with the installation until you restart the system. Please reboot and try again.";

                // MSI - https://msdn.microsoft.com/en-us/library/windows/desktop/aa376931.aspx
                case 1602:
                    return "User (you) cancelled the installation.";
                case 1603:
                    return $"Generic MSI Error. This is a local environment error, not an issue with a package or the MSI itself - it could mean a pending reboot is necessary prior to install or something else (like the same version is already installed). Please see MSI log if available. If not, try again adding '--install-arguments=\"'/l*v c:\\{packageName}_msi_install.log'\"'. Then search the MSI Log for \"Return Value 3\" and look above that for the error.";
                case 1618:
                    return "Another installation currently in progress. Try again later.";
                case 1619:
                    return "MSI could not be found - it is possibly corrupt or not an MSI at all. If it was downloaded and the MSI is less than 30K, try opening it in an editor like Notepad++ as it is likely HTML." + addendum;
                case 1620:
                    return "MSI could not be opened - it is possibly corrupt or not an MSI at all. If it was downloaded and the MSI is less than 30K, try opening it in an editor like Notepad++ as it is likely HTML." + addendum;
                case 1622:
                    return "Something is wrong with the install log location specified. Please fix this in the package silent arguments (or in install arguments you specified). The directory specified as part of the log file path must exist for an MSI to be able to log to that directory." + addendum;
                case 1623:
                    return "This MSI has a language that is not supported by your system. Contact package maintainer(s) if there is an install available in your language and you would like it added to the packaging.";
                case 1625:
                    return "Installation of this MSI is forbidden by system policy. Please contact your system administrators.";
                case 1632:
                case 1633:
                    return "Installation of this MSI is not supported on this platform. Contact package maintainer(s) if you feel this is in error or if you need an architecture that is not available with the current packaging.";
                case 1638:
                    return "This MSI requires uninstall prior to installing a different version. Please ask the package maintainer(s) to add a check in the chocolateyInstall.ps1 script and uninstall if the software is installed." + addendum;
                case 1639:
                    return "The command line arguments passed to the MSI are incorrect. If you passed in additional arguments, please adjust. Otherwise followup with the package maintainer(s) to get this fixed." + addendum;
                case 1640:
                case 1645:
                    return "Cannot install MSI when running from remote desktop (terminal services). This should automatically be handled in licensed editions. For open source editions, you may need to run change.exe prior to running Chocolatey or not use terminal services.";
                default:
                    return string.Empty;
            }
        }

        private static string RemoveNullCharacters(string value)
        {
            return value.Replace("\0", string.Empty);
        }

        private static int RunProcess(PSCmdlet cmdlet, ProcessStartInfo startInfo, CancellationToken cancellationToken)
        {
            // The output events are raised on other threads, so the lines are queued and written from this thread,
            // which is the only one that can write to the pipeline.
            var lines = new BlockingCollection<(string text, bool isError)>();

            void enqueue(string text, bool isError)
            {
                if (text is null)
                {
                    return;
                }

                try
                {
                    lines.Add((text, isError));
                }
                catch (InvalidOperationException)
                {
                    // Adding has been completed because the process was stopped; the line is no longer needed.
                }
            }

            using (var process = new Process { StartInfo = startInfo })
            {
                process.OutputDataReceived += (sender, e) => enqueue(e.Data, isError: false);
                process.ErrorDataReceived += (sender, e) => enqueue(e.Data, isError: true);

                process.Start();
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();

                var exited = Task.Run(() =>
                {
                    process.WaitForExit();
                    lines.CompleteAdding();
                });

                try
                {
                    foreach (var (text, isError) in lines.GetConsumingEnumerable(cancellationToken))
                    {
                        if (isError)
                        {
                            WriteErrorLine(cmdlet, text);
                        }
                        else
                        {
                            PSHelper.WriteVerbose(cmdlet, text);
                        }
                    }
                }
                catch (OperationCanceledException)
                {
                    KillProcess(process);
                    lines.CompleteAdding();
                    throw;
                }

                exited.Wait(cancellationToken);
                return process.ExitCode;
            }
        }

        private static void KillProcess(Process process)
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
                // The process exited before it could be killed.
            }
            catch (Win32Exception)
            {
                // The process is exiting or could not be killed; either way there is nothing more to do.
            }
        }

        private static void WriteErrorLine(PSCmdlet cmdlet, string text)
        {
            if (cmdlet.Host is null)
            {
                PSHelper.WriteVerbose(cmdlet, text);
            }
            else
            {
                cmdlet.Host.UI.WriteErrorLine(text);
            }
        }
    }
}
