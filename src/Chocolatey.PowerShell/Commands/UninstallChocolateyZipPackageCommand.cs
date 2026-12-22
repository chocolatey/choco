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
using System.Management.Automation;
using Chocolatey.PowerShell.Helpers;
using Chocolatey.PowerShell.Shared;
using PackageVariables = chocolatey.StringResources.EnvironmentVariables.Package;

namespace Chocolatey.PowerShell.Commands
{
    [Cmdlet(VerbsLifecycle.Uninstall, "ChocolateyZipPackage", SupportsShouldProcess = true, ConfirmImpact = ConfirmImpact.Medium)]
    [OutputType(typeof(string))]
    public class UninstallChocolateyZipPackageCommand : ChocolateyCmdlet
    {
        [Parameter(Mandatory = true, Position = 0)]
        public string PackageName { get; set; }

        [Parameter(Mandatory = true, Position = 1)]
        public string ZipFileName { get; set; }

        protected override void End()
        {
            var packageFolder = EnvironmentHelper.GetVariable(PackageVariables.ChocolateyPackageFolder);
            if (string.IsNullOrEmpty(packageFolder))
            {
                WriteError(new ErrorRecord(
                    new InvalidOperationException($"Cannot find the extraction log for '{ZipFileName}', because the {PackageVariables.ChocolateyPackageFolder} environment variable is not set."),
                    $"{ErrorId}.PackageFolderNotSet",
                    ErrorCategory.ObjectNotFound,
                    ZipFileName));
                return;
            }

            var logPath = ExtractArchiveHelper.FindExtractionLog(this, packageFolder, ZipFileName);
            if (logPath is null)
            {
                return;
            }

            WriteObject(logPath);
            ExtractArchiveHelper.RemoveExtractedFiles(this, logPath);
        }
    }
}
