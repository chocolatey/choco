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
using System.ComponentModel;
using System.Management.Automation;
using Chocolatey.PowerShell.Helpers;
using Chocolatey.PowerShell.Shared;

namespace Chocolatey.PowerShell.Commands
{
    [Cmdlet(VerbsLifecycle.Install, "Vsix")]
    [Obsolete("Use Install-ChocolateyVsixPackage instead. This command is no longer supported and will be removed in Chocolatey CLI v3.0.")]
    [OutputType(typeof(int))]
    public class InstallVsixCommand : ChocolateyCmdlet
    {
        [Parameter(Mandatory = true, Position = 0)]
        public string Installer { get; set; }

        [Parameter(Mandatory = true, Position = 1)]
        public string InstallFile { get; set; }

        protected override void End()
        {
            var installFile = PSHelper.GetUnresolvedPath(this, InstallFile);

            try
            {
                WriteObject(new VsixInstaller(this, PipelineStopToken).Install(Installer, installFile));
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
                    Installer));
            }
        }
    }
}
