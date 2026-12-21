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
    [Cmdlet(VerbsLifecycle.Install, "ChocolateyShortcut", SupportsShouldProcess = true, ConfirmImpact = ConfirmImpact.Medium)]
    [OutputType(typeof(void))]
    public class InstallChocolateyShortcutCommand : ChocolateyCmdlet
    {
        [Parameter(Mandatory = true, Position = 0)]
        public string ShortcutFilePath { get; set; }

        [Parameter(Mandatory = true, Position = 1)]
        public string TargetPath { get; set; }

        [Parameter(Position = 2)]
        public string WorkingDirectory { get; set; }

        [Parameter(Position = 3)]
        public string Arguments { get; set; }

        [Parameter(Position = 4)]
        public string IconLocation { get; set; }

        [Parameter(Position = 5)]
        public string Description { get; set; }

        [Parameter(Position = 6)]
        public int WindowStyle { get; set; }

        [Parameter]
        public SwitchParameter RunAsAdmin { get; set; }

        [Parameter]
        public SwitchParameter PinToTaskbar { get; set; }

        protected override void End()
        {
            var options = new ShortcutOptions
            {
                ShortcutFilePath = ShortcutFilePath,
                TargetPath = TargetPath,
                WorkingDirectory = WorkingDirectory,
                Arguments = Arguments,
                IconLocation = IconLocation,
                Description = Description,
                WindowStyle = WindowStyle,
                RunAsAdministrator = RunAsAdmin,
                PinToTaskbar = PinToTaskbar,
            };

            try
            {
                ShortcutHelper.CreateShortcut(this, options);
            }
            catch (Exception error) when (!(error is PipelineStoppedException || error is ActionPreferenceStopException))
            {
                WriteError(new ErrorRecord(
                    error,
                    $"{ErrorId}.CannotCreateShortcut",
                    ErrorCategory.WriteError,
                    ShortcutFilePath));
            }
        }
    }
}
