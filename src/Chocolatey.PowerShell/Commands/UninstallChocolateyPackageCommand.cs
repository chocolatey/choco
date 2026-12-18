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
    [Cmdlet(VerbsLifecycle.Uninstall, "ChocolateyPackage")]
    [OutputType(typeof(void))]
    public class UninstallChocolateyPackageCommand : ChocolateyCmdlet
    {
        [Parameter(Mandatory = true, Position = 0)]
        public string PackageName { get; set; }

        [Parameter(Position = 1)]
        [Alias("InstallerType")]
        public string FileType { get; set; } = "exe";

        [Parameter(Position = 2)]
        public string[] SilentArgs { get; set; } = { string.Empty };

        [Parameter(Position = 3)]
        public string File { get; set; } = string.Empty;

        [Parameter]
        public int[] ValidExitCodes { get; set; } = { 0 };

        protected override void End()
        {
            var options = new ChocolateyUninstallerOptions
            {
                PackageName = PackageName,
                FileType = FileType,
                SilentArgs = string.Join(" ", SilentArgs ?? Array.Empty<string>()),
                File = File,
                ValidExitCodes = ValidExitCodes,
            };

            try
            {
                NativeInstaller.Uninstall(this, options, PipelineStopToken);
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
