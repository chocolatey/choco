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
using System.Text;
using static chocolatey.StringResources.EnvironmentVariables;

namespace Chocolatey.PowerShell.Helpers
{
    /// <summary>
    /// Installs a PowerShell script as a command, by adding a batch file to Chocolatey's bin folder that runs the script.
    /// </summary>
    public static class ScriptHelper
    {
        private const string BinFolderName = "bin";

        /// <summary>
        /// Adds a batch file named after the script to Chocolatey's bin folder, which runs the script with any arguments
        /// that are given to the batch file.
        /// </summary>
        /// <param name="cmdlet">The cmdlet calling the method.</param>
        /// <param name="scriptPath">The full path to the PowerShell script.</param>
        /// <exception cref="IOException">Thrown if the batch file could not be written.</exception>
        /// <exception cref="UnauthorizedAccessException">Thrown if the batch file could not be written.</exception>
        public static void Install(PSCmdlet cmdlet, string scriptPath)
        {
            if (IsInstallDirectoryOverridden(
                EnvironmentHelper.GetVariable(Package.ChocolateyPackageName),
                EnvironmentHelper.GetVariable(Package.ChocolateyInstallDirectoryPackage)))
            {
                PSHelper.WriteWarning(cmdlet, "Install Directory override not available for PowerShell command packages.");
            }

            var binPath = PSHelper.CombinePaths(cmdlet, PSHelper.GetInstallLocation(cmdlet), BinFolderName);
            var batchFilePath = GetBatchFilePath(binPath, scriptPath);

            PSHelper.WriteHost(cmdlet, $"Adding {batchFilePath} and pointing it to powershell command {scriptPath}");

            if (cmdlet.ShouldProcess(batchFilePath, $"Create batch file to run '{scriptPath}'"))
            {
                File.WriteAllText(batchFilePath, GetBatchFileContent(scriptPath), Encoding.ASCII);
            }
        }

        /// <summary>
        /// Gets whether the package being installed is the one the user asked to install to a different directory.
        /// </summary>
        /// <param name="packageName">The name of the package being installed.</param>
        /// <param name="installDirectoryPackage">The name of the package the user asked to install to a different directory.</param>
        internal static bool IsInstallDirectoryOverridden(string packageName, string installDirectoryPackage)
        {
            return !string.IsNullOrEmpty(packageName)
                && string.Equals(packageName, installDirectoryPackage, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Gets the path of the batch file for the script, which is named after the script.
        /// </summary>
        /// <param name="binPath">The path to Chocolatey's bin folder.</param>
        /// <param name="scriptPath">The path to the PowerShell script.</param>
        internal static string GetBatchFilePath(string binPath, string scriptPath)
        {
            return Path.Combine(binPath, Path.GetFileNameWithoutExtension(scriptPath) + ".bat");
        }

        /// <summary>
        /// Gets the content of the batch file that runs the script. The batch file is written as ASCII, so any
        /// character in the path that ASCII cannot represent is replaced with <c>?</c>, which PowerShell then
        /// matches as a wildcard.
        /// </summary>
        /// <param name="scriptPath">The full path to the PowerShell script.</param>
        internal static string GetBatchFileContent(string scriptPath)
        {
            // Escape the path as it will be written, so that a typographic single quote, which becomes a single ?,
            // is not doubled to ??.
            var asciiPath = Encoding.ASCII.GetString(Encoding.ASCII.GetBytes(scriptPath));

            // The path goes in a single-quoted PowerShell string, inside a batch file where % starts a variable.
            var escapedPath = PSHelper.EscapeSingleQuotedStringContent(asciiPath).Replace("%", "%%");

            return $@"@echo off
powershell -NoProfile -ExecutionPolicy unrestricted -Command ""& '{escapedPath}'  %*""
";
        }
    }
}
