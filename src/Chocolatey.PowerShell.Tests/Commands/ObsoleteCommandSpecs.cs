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
using System.Collections.Generic;
using System.Linq;
using System.Management.Automation;
using System.Reflection;
using Chocolatey.PowerShell.Shared;
using FluentAssertions;

namespace Chocolatey.PowerShell.Tests.Commands
{
    // ReSharper disable InconsistentNaming

    public class ObsoleteCommandSpecs
    {
        private const string Unsupported = "This command is no longer supported and will be removed in Chocolatey CLI v3.0.";

        // The command types are found by their command names, rather than with typeof(), so that this file does not
        // reference the obsolete types itself.
        public class When_finding_the_obsolete_commands : TinySpec
        {
            private Dictionary<string, ObsoleteAttribute> _obsoleteCommands;

            public override void Context()
            {
            }

            public override void Because()
            {
                _obsoleteCommands = typeof(ChocolateyCmdlet).Assembly.GetTypes()
                    .Select(type => new
                    {
                        Cmdlet = type.GetCustomAttribute<CmdletAttribute>(),
                        Obsolete = type.GetCustomAttribute<ObsoleteAttribute>(),
                    })
                    .Where(command => command.Cmdlet != null && command.Obsolete != null)
                    .ToDictionary(
                        command => $"{command.Cmdlet.VerbName}-{command.Cmdlet.NounName}",
                        command => command.Obsolete,
                        StringComparer.OrdinalIgnoreCase);
            }

            [Fact]
            public void Should_mark_only_the_expected_commands_as_obsolete()
            {
                _obsoleteCommands.Keys.Should().BeEquivalentTo(
                    "Get-EnvironmentVariable",
                    "Get-EnvironmentVariableNames",
                    "Get-FtpFile",
                    "Get-OSArchitectureWidth",
                    "Get-WebFile",
                    "Get-WebHeaders",
                    "Install-Vsix",
                    "Set-EnvironmentVariable",
                    "Test-ProcessAdminRights");
            }

            [InlineData("Get-EnvironmentVariable", Unsupported)]
            [InlineData("Get-EnvironmentVariableNames", Unsupported)]
            [InlineData("Get-FtpFile", "Use Get-ChocolateyWebFile instead. " + Unsupported)]
            [InlineData("Get-OSArchitectureWidth", Unsupported)]
            [InlineData("Get-WebFile", "Use Get-ChocolateyWebFile instead. " + Unsupported)]
            [InlineData("Get-WebHeaders", Unsupported)]
            [InlineData("Install-Vsix", "Use Install-ChocolateyVsixPackage instead. " + Unsupported)]
            [InlineData("Set-EnvironmentVariable", "Use Install-/Uninstall-ChocolateyEnvironmentVariable instead. " + Unsupported)]
            [InlineData("Test-ProcessAdminRights", "Use Assert-ChocolateyElevation instead. " + Unsupported)]
            public void Should_give_the_message_for_the_command(string commandName, string message)
            {
                _obsoleteCommands.Should().ContainKey(commandName)
                    .WhoseValue.Message.Should().Be(message);
            }
        }
    }

    // ReSharper restore InconsistentNaming
}
