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
using System.Management.Automation.Runspaces;
using Chocolatey.PowerShell.Commands;
using Chocolatey.PowerShell.Helpers;
using Chocolatey.PowerShell.Tests.Helpers;
using FluentAssertions;
using Microsoft.Win32;

namespace Chocolatey.PowerShell.Tests.Commands
{
    // ReSharper disable InconsistentNaming

    public class InstallChocolateyEnvironmentVariableCommandSpecs
    {
        /// <summary>
        /// Runs the cmdlet in a runspace with <see cref="Elevation.IsElevated"/> overridden, so both paths are
        /// tested whether the runner is elevated or not. Machine variables go to the temporary registry keys
        /// of the base class.
        /// </summary>
        public abstract class MachineVariableSpecsBase : EnvironmentHelperSpecs.EnvironmentHelperSpecsBase
        {
            protected RuntimeException Error;

            protected abstract bool IsElevated { get; }

            protected virtual string Value => @"C:\tools";

            public override void Because()
            {
                var sessionState = InitialSessionState.CreateDefault();
                sessionState.Commands.Add(new SessionStateCmdletEntry("Install-ChocolateyEnvironmentVariable", typeof(InstallChocolateyEnvironmentVariableCommand), null));

                var originalIsElevated = Elevation.IsElevated;
                Elevation.IsElevated = () => IsElevated;

                try
                {
                    using (var runspace = RunspaceFactory.CreateRunspace(sessionState))
                    using (var powerShell = System.Management.Automation.PowerShell.Create())
                    {
                        runspace.Open();
                        powerShell.Runspace = runspace;
                        powerShell
                            .AddCommand("Install-ChocolateyEnvironmentVariable")
                            .AddParameter("Name", VariableName)
                            .AddParameter("Value", Value)
                            .AddParameter("Scope", EnvironmentVariableTarget.Machine)
                            .Invoke();
                    }
                }
                catch (RuntimeException error)
                {
                    Error = error;
                }
                finally
                {
                    Elevation.IsElevated = originalIsElevated;
                }
            }
        }

        public class When_setting_a_machine_variable_with_elevation : MachineVariableSpecsBase
        {
            protected override bool IsElevated => true;

            [Fact]
            public void Should_not_throw()
            {
                Error.Should().BeNull();
            }

            [Fact]
            public void Should_set_the_machine_variable()
            {
                MachineEnvironmentKey.GetValue(VariableName, null, RegistryValueOptions.DoNotExpandEnvironmentNames).Should().Be(Value);
            }
        }

        public class When_setting_a_machine_variable_without_elevation : MachineVariableSpecsBase
        {
            protected override bool IsElevated => false;

            [Fact]
            public void Should_throw_the_not_elevated_error()
            {
                Error.ErrorRecord.FullyQualifiedErrorId.Should().StartWith("InstallChocolateyEnvironmentVariableCommandError.NotElevated,");
            }

            [Fact]
            public void Should_not_set_the_machine_variable()
            {
                MachineEnvironmentKey.GetValue(VariableName, null, RegistryValueOptions.DoNotExpandEnvironmentNames).Should().BeNull();
            }
        }

        public class When_setting_a_machine_variable_referencing_an_environment_variable_with_elevation : When_setting_a_machine_variable_with_elevation
        {
            protected override string Value => @"%SystemRoot%\tools";
        }

        public class When_setting_a_machine_variable_referencing_an_environment_variable_without_elevation : When_setting_a_machine_variable_without_elevation
        {
            protected override string Value => @"%SystemRoot%\tools";
        }
    }
}
