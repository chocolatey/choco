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
using System.Collections;
using System.Management.Automation;
using Chocolatey.PowerShell.Attributes;
using Chocolatey.PowerShell.Helpers;
using Chocolatey.PowerShell.Shared;
using static chocolatey.StringResources.EnvironmentVariables;

namespace Chocolatey.PowerShell.Commands
{
    [Cmdlet(VerbsLifecycle.Install, "ChocolateyZipPackage")]
    [OutputType(typeof(string))]
    public class InstallChocolateyZipPackageCommand : WebHelperCmdlet
    {
        [Parameter(Mandatory = true, Position = 0)]
        public string PackageName { get; set; }

        [Parameter(Position = 1)]
        public string Url { get; set; } = string.Empty;

        [Parameter(Mandatory = true, Position = 2)]
        [Alias("Destination")]
        public string UnzipLocation { get; set; }

        [Parameter(Position = 3)]
        [Alias("Url64")]
        public string Url64Bit { get; set; } = string.Empty;

        [Parameter]
        public string SpecificFolder { get; set; } = string.Empty;

        [Parameter]
        public string Checksum { get; set; } = string.Empty;

        [Parameter]
        [NormalizeChecksumType(Default = ChecksumType.Md5)]
        public ChecksumType ChecksumType { get; set; } = ChecksumType.Md5;

        [Parameter]
        public string Checksum64 { get; set; } = string.Empty;

        [Parameter]
        [NormalizeChecksumType(EmptyAsNull = true)]
        public ChecksumType? ChecksumType64 { get; set; }

        [Parameter]
        public Hashtable Options { get; set; } = new Hashtable(StringComparer.OrdinalIgnoreCase)
        {
            { "Headers", new Hashtable(StringComparer.OrdinalIgnoreCase) }
        };

        [Parameter]
        [Alias("FileFullPath")]
        public string File { get; set; } = string.Empty;

        [Parameter]
        [Alias("FileFullPath64")]
        public string File64 { get; set; } = string.Empty;

        [Parameter]
        public SwitchParameter DisableLogging { get; set; }

        protected override void End()
        {
            var url = string.IsNullOrEmpty(Url) ? File : Url;
            var url64Bit = string.IsNullOrEmpty(Url64Bit) ? File64 : Url64Bit;

            var options = new ChocolateyWebFileOptions
            {
                PackageName = PackageName,
                Url = url,
                Url64Bit = url64Bit,
                Checksum = Checksum,
                ChecksumType = ChecksumType,
                Checksum64 = Checksum64,
                ChecksumType64 = ChecksumType64 ?? ChecksumType,
                Headers = Options?["Headers"] as IDictionary,
                UseOriginalFileName = true,
            };

            string filePath = null;
            InvokeHelper(
                url,
                new WebFileDownloader(this, PipelineStopToken),
                downloader =>
                {
                    options.FilePath = NativeInstaller.GetDownloadFilePath(PackageName, "zip");
                    filePath = downloader.Download(options);
                });

            var useBuiltinCompression = EnvironmentHelper.GetVariable(Package.ChocolateyUseBuiltinCompression) == "true";

            try
            {
                new ExtractArchiveHelper(this, PipelineStopToken).ExtractFiles(
                    filePath,
                    path64: null,
                    PackageName,
                    UnzipLocation,
                    SpecificFolder,
                    useBuiltinCompression,
                    DisableLogging);
            }
            catch (OperationCanceledException)
            {
                throw new PipelineStoppedException();
            }
            catch (Exception error) when (!(error is PipelineStoppedException || error is ActionPreferenceStopException))
            {
                ThrowTerminatingError(ExtractArchiveHelper.GetErrorRecord(error, ErrorId, filePath));
            }

            WriteObject(UnzipLocation);
        }
    }
}
