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

namespace Chocolatey.PowerShell.Commands
{
    [Cmdlet(VerbsLifecycle.Install, "ChocolateyPackage")]
    [OutputType(typeof(void))]
    public class InstallChocolateyPackageCommand : WebHelperCmdlet
    {
        [Parameter(Mandatory = true, Position = 0)]
        public string PackageName { get; set; }

        [Parameter(Position = 1)]
        [Alias("InstallerType", "InstallType")]
        public string FileType { get; set; } = "exe";

        [Parameter(Position = 2)]
        public string[] SilentArgs { get; set; } = { };

        [Parameter(Position = 3)]
        public string Url { get; set; } = string.Empty;

        [Parameter(Position = 4)]
        [Alias("Url64Bit")]
        public string Url64 { get; set; } = string.Empty;

        [Parameter]
        public int[] ValidExitCodes { get; set; } = { 0 };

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
        [Alias("UseOnlyPackageSilentArgs")]
        public SwitchParameter UseOnlyPackageSilentArguments { get; set; }

        [Parameter]
        public SwitchParameter UseOriginalLocation { get; set; }

        [Parameter]
        public ScriptBlock BeforeInstall { get; set; }

        protected override void End()
        {
            try
            {
                // Checked before the download, so that nothing is downloaded for an installation that cannot run.
                Elevation.Assert();
            }
            catch (UnauthorizedAccessException error)
            {
                ThrowNotElevatedError(error);
            }

            var url = string.IsNullOrEmpty(Url) ? File : Url;
            var url64Bit = string.IsNullOrEmpty(Url64) ? File64 : Url64;

            string filePath = null;
            if (UseOriginalLocation)
            {
                filePath = NativeInstaller.SelectOriginalLocation(this, url, url64Bit);
            }
            else
            {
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

                InvokeHelper(
                    url,
                    new WebFileDownloader(this, PipelineStopToken),
                    downloader =>
                    {
                        options.FilePath = NativeInstaller.GetDownloadFilePath(PackageName, FileType);
                        filePath = downloader.Download(options);
                    });
            }

            if (!(BeforeInstall is null))
            {
                foreach (var output in BeforeInstall.Invoke())
                {
                    WriteObject(output);
                }
            }

            var installerOptions = new ChocolateyInstallerOptions
            {
                PackageName = PackageName,
                FileType = FileType,
                SilentArgs = string.Join(" ", SilentArgs ?? Array.Empty<string>()),
                File = filePath,
                ValidExitCodes = ValidExitCodes,
            };

            try
            {
                NativeInstaller.Install(this, installerOptions, PipelineStopToken);
            }
            catch (OperationCanceledException)
            {
                throw new PipelineStoppedException();
            }
            catch (Exception error) when (NativeInstaller.TryGetErrorRecord(error, ErrorId, PackageName, out var errorRecord))
            {
                ThrowTerminatingError(errorRecord);
            }
        }
    }
}
