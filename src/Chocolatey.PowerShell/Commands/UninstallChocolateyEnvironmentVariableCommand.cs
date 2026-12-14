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
    [Cmdlet(VerbsLifecycle.Uninstall, "ChocolateyEnvironmentVariable", SupportsShouldProcess = true, ConfirmImpact = ConfirmImpact.Medium)]
    [OutputType(typeof(void))]
    public class UninstallChocolateyEnvironmentVariableCommand : ChocolateyCmdlet
    {
        [Parameter(Mandatory = true, Position = 0)]
        [Alias("VariableName")]
        public string Name { get; set; }

        [Parameter(Position = 1)]
        [Alias("VariableType")]
        public EnvironmentVariableTarget Scope { get; set; } = EnvironmentVariableTarget.User;

        protected override void End()
        {
            var targetScope = EnvironmentHelper.ResolveVariableScope(Scope, ProcessInformation.IsElevated());

            if (targetScope != Scope)
            {
                WriteDebug($"Removing '{Name}' variable from scope '{Scope}' redirected to '{targetScope}'.");
            }

            void removeVariable()
            {
                EnvironmentHelper.SetVariable(this, Name, targetScope, value: null);
            }

            if (targetScope == EnvironmentVariableTarget.Machine)
            {
                Elevation.RunElevated(this, removeVariable, $"Uninstall-ChocolateyEnvironmentVariable -Name '{Name}' -Scope {targetScope}");
            }
            else
            {
                removeVariable();
            }

            if (targetScope != EnvironmentVariableTarget.Process)
            {
                EnvironmentHelper.SetVariable(this, Name, EnvironmentVariableTarget.Process, value: null);
            }
        }
    }
}
