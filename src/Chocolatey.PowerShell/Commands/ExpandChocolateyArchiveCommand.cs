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

using Chocolatey.PowerShell.Helpers;
using Chocolatey.PowerShell.Shared;
using System;
using System.IO;
using System.Management.Automation;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using static chocolatey.StringResources.EnvironmentVariables;

namespace Chocolatey.PowerShell.Commands
{
    [Cmdlet(VerbsData.Expand, "ChocolateyArchive", DefaultParameterSetName = "Path", SupportsShouldProcess = true, ConfirmImpact = ConfirmImpact.Medium)]
    [OutputType(typeof(string))]
    public class ExpandChocolateyArchiveCommand : ChocolateyCmdlet
    {
        [Alias("File", "FileFullPath")]
        [Parameter(Mandatory = true, Position = 0, ParameterSetName = "Path")]
        [Parameter(Mandatory = true, ParameterSetName = "BothPaths")]
        public string Path { get; set; } = string.Empty;

        [Alias("UnzipLocation")]
        [Parameter(Mandatory = true, Position = 1)]
        public string Destination { get; set; } = string.Empty;

        [Parameter(Position = 2)]
        [Alias("SpecificFolder")]
        public string FilesToExtract { get; set; }

        [Parameter(Position = 3)]
        public string PackageName { get; set; }

        [Alias("File64", "FileFullPath64")]
        [Parameter(Mandatory = true, ParameterSetName = "Path64")]
        [Parameter(Mandatory = true, ParameterSetName = "BothPaths")]
        public string Path64 { get; set; }

        [Parameter]
        public SwitchParameter DisableLogging { get; set; }

        [Parameter]
        public SwitchParameter UseBuiltinCompression { get; set; } = EnvironmentHelper.GetVariable(Package.ChocolateyUseBuiltinCompression) == "true";

        protected override void End()
        {
            var helper = new ExtractArchiveHelper(this, PipelineStopToken);
            try
            {
                helper.ExtractFiles(Path, Path64, PackageName, Destination, FilesToExtract, UseBuiltinCompression, DisableLogging);

                WriteObject(Destination);
            }
            catch (FileNotFoundException error)
            {
                ThrowTerminatingError(new ErrorRecord(
                    error,
                    $"{ErrorId}.FileNotFound",
                    ErrorCategory.ObjectNotFound,
                    string.IsNullOrEmpty(Path) ? Path64 : Path));
            }
            catch (InvalidOperationException error)
            {
                ThrowTerminatingError(new ErrorRecord(
                    error,
                    $"{ErrorId}.ApplicationMissing",
                    ErrorCategory.InvalidOperation,
                    targetObject: null));
            }
            catch (NotSupportedException error)
            {
                ThrowTerminatingError(new ErrorRecord(
                    error,
                    $"{ErrorId}.UnsupportedArchitecture",
                    ErrorCategory.NotImplemented,
                    string.IsNullOrEmpty(Path) ? Path64 : Path));
            }
            catch (SevenZipException error)
            {
                ThrowTerminatingError(new ErrorRecord(
                    error,
                    $"{ErrorId}.ExtractionFailed",
                    ErrorCategory.InvalidResult,
                    string.IsNullOrEmpty(Path) ? Path64 : Path));
            }
            catch (Exception error)
            {
                ThrowTerminatingError(new ErrorRecord(
                    error,
                    $"{ErrorId}.Unknown",
                    ErrorCategory.NotSpecified,
                    string.IsNullOrEmpty(Path) ? Path64 : Path));
            }
        }
    }
}
