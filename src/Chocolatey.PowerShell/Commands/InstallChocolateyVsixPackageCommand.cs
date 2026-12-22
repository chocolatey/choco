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
using System.ComponentModel;
using System.Management.Automation;
using System.Net;
using Chocolatey.PowerShell.Attributes;
using Chocolatey.PowerShell.Helpers;
using Chocolatey.PowerShell.Shared;
using SystemVariables = chocolatey.StringResources.EnvironmentVariables.System;

namespace Chocolatey.PowerShell.Commands
{
    [Cmdlet(VerbsLifecycle.Install, "ChocolateyVsixPackage")]
    [OutputType(typeof(string))]
    public class InstallChocolateyVsixPackageCommand : WebHelperCmdlet
    {
        [Parameter(Mandatory = true, Position = 0)]
        [Alias("Name")]
        public string PackageName { get; set; }

        [Parameter(Position = 1)]
        [Alias("Url")]
        public string VsixUrl { get; set; } = string.Empty;

        [Parameter(Position = 2)]
        [Alias("VisualStudioVersion")]
        public int VsVersion { get; set; }

        [Parameter]
        public string Checksum { get; set; } = string.Empty;

        [Parameter]
        [NormalizeChecksumType(Default = ChecksumType.Md5)]
        public ChecksumType ChecksumType { get; set; } = ChecksumType.Md5;

        [Parameter]
        public Hashtable Options { get; set; } = new Hashtable(StringComparer.OrdinalIgnoreCase)
        {
            { "Headers", new Hashtable(StringComparer.OrdinalIgnoreCase) }
        };

        [Parameter]
        [Alias("FileFullPath")]
        public string File { get; set; } = string.Empty;

        protected override void End()
        {
            var url = string.IsNullOrEmpty(VsixUrl) ? File : VsixUrl;

            string installer;
            try
            {
                installer = VsixInstaller.FindInstaller(VsVersion);
            }
            catch (InvalidOperationException error)
            {
                ThrowTerminatingError(new ErrorRecord(
                    error,
                    $"{ErrorId}.VisualStudioNotFound",
                    ErrorCategory.ObjectNotFound,
                    VsVersion));
                return;
            }
            catch (NotSupportedException error)
            {
                ThrowTerminatingError(new ErrorRecord(
                    error,
                    $"{ErrorId}.VisualStudioVersionNotSupported",
                    ErrorCategory.NotImplemented,
                    VsVersion));
                return;
            }

            var downloadPath = VsixInstaller.GetDownloadPath(EnvironmentHelper.GetVariable(SystemVariables.Temp), PackageName);
            var options = new ChocolateyWebFileOptions
            {
                PackageName = PackageName,
                FilePath = downloadPath,
                Url = url,
                Checksum = Checksum,
                ChecksumType = ChecksumType,
                ChecksumType64 = ChecksumType,
                Headers = Options?["Headers"] as IDictionary,
            };

            InvokeHelper(
                url,
                new WebFileDownloader(this, PipelineStopToken),
                downloader => WriteObject(Download(downloader, options)));

            WriteDebug($"Installing VSIX using {installer}");

            int exitCode;
            try
            {
                exitCode = new VsixInstaller(this, PipelineStopToken).Install(installer, downloadPath);
            }
            catch (OperationCanceledException)
            {
                throw new PipelineStoppedException();
            }
            catch (Win32Exception error)
            {
                ThrowTerminatingError(new ErrorRecord(
                    error,
                    $"{ErrorId}.InstallerNotStarted",
                    ErrorCategory.ObjectNotFound,
                    installer));
                return;
            }

            if (!VsixInstaller.IsSuccessExitCode(exitCode))
            {
                ThrowTerminatingError(new ErrorRecord(
                    new InvalidOperationException($"There was an error installing '{PackageName}'. The exit code returned was {exitCode}."),
                    $"{ErrorId}.InstallFailed",
                    ErrorCategory.InvalidResult,
                    PackageName));
            }
        }

        private string Download(WebFileDownloader downloader, ChocolateyWebFileOptions options)
        {
            try
            {
                return downloader.Download(options);
            }
            catch (WebException error) when (!PipelineStopToken.IsCancellationRequested)
            {
                throw new WebException(GetDownloadErrorMessage(options.Url, error), error, error.Status, error.Response);
            }
            catch (Exception error) when (!(PipelineStopToken.IsCancellationRequested
                || error is OperationCanceledException
                || error is PipelineStoppedException
                || error is ActionPreferenceStopException))
            {
                throw new InvalidOperationException(GetDownloadErrorMessage(options.Url, error), error);
            }
        }

        private static string GetDownloadErrorMessage(string url, Exception error)
        {
            return $"There were errors attempting to retrieve the vsix from {url}. The error message was '{error.Message}'.";
        }
    }
}
