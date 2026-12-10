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
using System.IO;
using System.Management.Automation;
using Chocolatey.PowerShell.Helpers;
using Chocolatey.PowerShell.Shared;

namespace Chocolatey.PowerShell.Commands
{
    [Cmdlet(VerbsLifecycle.Start, "ChocolateyProcess")]
    [OutputType(typeof(int))]
    public class StartChocolateyProcessCommand : ChocolateyCmdlet
    {
        [Parameter(Position = 0)]
        public string[] Statements { get; set; } = Array.Empty<string>();

        [Parameter(Position = 1)]
        public string ExeToRun { get; set; } = "powershell";

        [Parameter]
        [Obsolete("To check elevation, use Assert-ChocolateyElevation. The -Elevated parameter will be removed in Chocolatey CLI v3.0.")]
        public SwitchParameter Elevated { get; set; } = true;

        [Parameter]
        public SwitchParameter Minimized { get; set; }

        [Parameter]
        public SwitchParameter NoSleep { get; set; }

        [Parameter]
        public int[] ValidExitCodes { get; set; } = { 0 };

        [Parameter]
        public string WorkingDirectory { get; set; } = string.Empty;

        [Parameter]
        public string SensitiveStatements { get; set; } = string.Empty;

        protected override void End()
        {
            var options = new ChocolateyProcessOptions
            {
                Statements = string.Join(" ", Statements ?? Array.Empty<string>()),
                ExeToRun = ExeToRun,
                RequireElevation = Elevated.IsPresent,
                Minimized = Minimized,
                NoSleep = NoSleep,
                ValidExitCodes = ValidExitCodes,
                WorkingDirectory = WorkingDirectory,
                SensitiveStatements = SensitiveStatements,
            };

            try
            {
                WriteObject(ProcessRunner.Run(this, options, PipelineStopToken));
            }
            catch (UnauthorizedAccessException error)
            {
                ThrowNotElevatedError(error);
            }
            catch (InvalidDataException error)
            {
                ThrowTerminatingError(new ErrorRecord(
                    error,
                    $"{ErrorId}.FileIsText",
                    ErrorCategory.InvalidData,
                    ExeToRun));
            }
            catch (Win32Exception error)
            {
                ThrowTerminatingError(new ErrorRecord(
                    error,
                    $"{ErrorId}.ProcessNotStarted",
                    ErrorCategory.OpenError,
                    ExeToRun));
            }
            catch (InvalidOperationException error)
            {
                ThrowTerminatingError(new ErrorRecord(
                    error,
                    $"{ErrorId}.ExitCodeNotValid",
                    ErrorCategory.InvalidResult,
                    ExeToRun));
            }
            catch (OperationCanceledException)
            {
                throw new PipelineStoppedException();
            }
        }
    }
}
