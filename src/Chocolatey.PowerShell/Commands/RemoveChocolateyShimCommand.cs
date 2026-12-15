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

namespace Chocolatey.PowerShell.Commands
{
    [Cmdlet(VerbsCommon.Remove, "ChocolateyShim", SupportsShouldProcess = true, ConfirmImpact = ConfirmImpact.Medium)]
    [OutputType(typeof(void))]
    public class RemoveChocolateyShimCommand : ChocolateyCmdlet
    {
        [Parameter(Mandatory = true, Position = 0)]
        public string Name { get; set; }

        [Parameter(Position = 1)]
        public string Path { get; set; } = string.Empty;

        protected override void End()
        {
            try
            {
                // A shim can't be removed while it runs. A warning lets the uninstall carry on, as it did with the
                // PowerShell version, even when the package script sets $ErrorActionPreference to 'Stop'.
                ShimHelper.Remove(this, Name, Path, (error, file) =>
                {
                    WriteWarning($"Cannot remove {file}: {error.Message}");
                });
            }
            catch (Exception error) when (!(error is PipelineStoppedException || error is ActionPreferenceStopException))
            {
                ThrowTerminatingError(new ErrorRecord(
                    error,
                    $"{ErrorId}.CouldNotRemoveChocolateyShim",
                    ErrorCategory.InvalidOperation,
                    Path));
            }
        }
    }
}
