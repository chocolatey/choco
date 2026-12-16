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
using System.Management.Automation;

namespace Chocolatey.PowerShell.Commands
{
    [Cmdlet(VerbsLifecycle.Start, "ChocolateyInstaller")]
    [OutputType(typeof(void))]
    public class StartChocolateyInstallerCommand : ChocolateyCmdlet
    {
        [Parameter(Mandatory = true, Position = 0)]
        public string PackageName { get; set; }

        [Parameter(Position = 1)]
        [Alias("InstallerType", "InstallType")]
        public string FileType { get; set; } = "exe";

        [Parameter(Position = 2)]
        public string[] SilentArgs { get; set; } = { };

        [Parameter(Position = 3)]
        [Alias("FileFullPath")]
        public string File { get; set; } = string.Empty;

        [Parameter]
        [Alias("FileFullPath64")]
        public string File64 { get; set; } = string.Empty;

        [Parameter]
        public int[] ValidExitCodes { get; set; } = { 0 };

        [Parameter]
        [Alias("UseOnlyPackageSilentArgs")]
        public SwitchParameter UseOnlyPackageSilentArguments { get; set; }

        protected override void End()
        {
            var options = new ChocolateyInstallerOptions
            {
                PackageName = PackageName,
                FileType = FileType,
                SilentArgs = string.Join(" ", SilentArgs ?? Array.Empty<string>()),
                File = File,
                File64 = File64,
                ValidExitCodes = ValidExitCodes,
            };

            try
            {
                NativeInstaller.Install(this, options, PipelineStopToken);
            }
            catch (UnauthorizedAccessException error)
            {
                ThrowNotElevatedError(error);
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
