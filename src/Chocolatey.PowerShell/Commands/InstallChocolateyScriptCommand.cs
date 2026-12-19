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
using System.IO;
using System.Management.Automation;
using Chocolatey.PowerShell.Attributes;
using Chocolatey.PowerShell.Helpers;
using Chocolatey.PowerShell.Shared;

namespace Chocolatey.PowerShell.Commands
{
    [Cmdlet(VerbsLifecycle.Install, "ChocolateyScript", SupportsShouldProcess = true, ConfirmImpact = ConfirmImpact.Medium)]
    [OutputType(typeof(string))]
    public class InstallChocolateyScriptCommand : WebHelperCmdlet
    {
        [Parameter(Position = 0)]
        public string PackageName { get; set; } = string.Empty;

        [Parameter(Mandatory = true, Position = 1)]
        [Alias("PsFileFullPath", "File", "FileFullPath")]
        public string Path { get; set; }

        [Parameter(Position = 2)]
        public string Url { get; set; } = string.Empty;

        [Parameter(Position = 3)]
        [Alias("Url64")]
        public string Url64Bit { get; set; } = string.Empty;

        [Parameter()]
        public string Checksum { get; set; } = string.Empty;

        [Parameter()]
        [NormalizeChecksumType(Default = ChecksumType.Md5)]
        public ChecksumType ChecksumType { get; set; } = ChecksumType.Md5;

        [Parameter()]
        public string Checksum64 { get; set; } = string.Empty;

        [Parameter()]
        [NormalizeChecksumType(EmptyAsNull = true)]
        public ChecksumType? ChecksumType64 { get; set; }

        [Parameter()]
        public Hashtable Options { get; set; } = new Hashtable(StringComparer.OrdinalIgnoreCase) {
            { "Headers", new Hashtable(StringComparer.OrdinalIgnoreCase) }
        };

        protected override void End()
        {
            var scriptPath = PSHelper.GetUnresolvedPath(this, Path);

            if ((!string.IsNullOrEmpty(Url) || !string.IsNullOrEmpty(Url64Bit))
                && ShouldProcess(scriptPath, "Download script"))
            {
                var options = new ChocolateyWebFileOptions
                {
                    PackageName = PackageName,
                    FilePath = scriptPath,
                    Url = Url,
                    Url64Bit = Url64Bit,
                    Checksum = Checksum,
                    ChecksumType = ChecksumType,
                    Checksum64 = Checksum64,
                    ChecksumType64 = ChecksumType64 ?? ChecksumType,
                    Headers = Options["Headers"] as IDictionary,
                };

                InvokeHelper(
                    scriptPath,
                    new WebFileDownloader(this, PipelineStopToken),
                    downloader => WriteObject(downloader.Download(options)));
            }

            try
            {
                ScriptHelper.Install(this, scriptPath);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                ThrowTerminatingError(new ErrorRecord(
                    error,
                    $"{ErrorId}.BatchFileNotWritten",
                    ErrorCategory.WriteError,
                    scriptPath));
            }
        }
    }
}
