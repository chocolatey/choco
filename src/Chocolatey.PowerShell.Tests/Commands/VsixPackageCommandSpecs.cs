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
using System.IO;
using System.Linq;
using System.Management.Automation;
using System.Management.Automation.Runspaces;
using Chocolatey.PowerShell.Commands;
using FluentAssertions;

namespace Chocolatey.PowerShell.Tests.Commands
{
    // ReSharper disable InconsistentNaming

    /// <summary>
    /// Specs for Install-ChocolateyVsixPackage and Install-Vsix, run in a runspace. Every case fails before a VSIX
    /// installer would be run.
    /// </summary>
    public class VsixPackageCommandSpecs
    {
        public abstract class CommandSpecsBase : TinySpec
        {
            protected RuntimeException Error;
            protected List<object> Output;
            protected List<string> Warnings;

            public override void Context()
            {
            }

            public override void Because()
            {
                var sessionState = InitialSessionState.CreateDefault();
                sessionState.Commands.Add(new SessionStateCmdletEntry("Install-ChocolateyVsixPackage", typeof(InstallChocolateyVsixPackageCommand), null));
#pragma warning disable CS0618 // Type or member is obsolete
                sessionState.Commands.Add(new SessionStateCmdletEntry("Install-Vsix", typeof(InstallVsixCommand), null));
#pragma warning restore CS0618 // Type or member is obsolete

                using (var runspace = RunspaceFactory.CreateRunspace(sessionState))
                using (var powerShell = System.Management.Automation.PowerShell.Create())
                {
                    runspace.Open();
                    powerShell.Runspace = runspace;
                    AddCommand(powerShell);

                    try
                    {
                        Output = powerShell.Invoke().Select(item => item?.BaseObject).ToList();
                    }
                    catch (RuntimeException error)
                    {
                        Error = error;
                    }
                    finally
                    {
                        Warnings = powerShell.Streams.Warning.Select(warning => warning.Message).ToList();
                    }
                }
            }

            protected abstract void AddCommand(System.Management.Automation.PowerShell powerShell);
        }

        public class When_the_visual_studio_version_is_not_installed : CommandSpecsBase
        {
            protected override void AddCommand(System.Management.Automation.PowerShell powerShell)
            {
                // No Visual Studio registers version 96.
                powerShell
                    .AddCommand("Install-ChocolateyVsixPackage")
                    .AddParameter("PackageName", "package")
                    .AddParameter("VsixUrl", Path.Combine(Path.GetTempPath(), "does-not-exist.vsix"))
                    .AddParameter("VsVersion", 96);
            }

            [Fact]
            [NUnit.Framework.Platform("Win")]
            public void Should_report_that_visual_studio_is_not_installed()
            {
                Error.ErrorRecord.FullyQualifiedErrorId.Should().StartWith("InstallChocolateyVsixPackageCommandError.VisualStudioNotFound,");
                Error.Message.Should().Be("Visual Studio is not installed or the specified version is not present.");
            }

            [Fact]
            [NUnit.Framework.Platform("Win")]
            public void Should_not_download_anything()
            {
                Output.Should().BeNull();
            }
        }

        public class When_the_vsix_installer_cannot_be_started : CommandSpecsBase
        {
            protected override void AddCommand(System.Management.Automation.PowerShell powerShell)
            {
                powerShell
                    .AddCommand("Install-Vsix")
                    .AddParameter("Installer", Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "VsixInstaller.exe"))
                    .AddParameter("InstallFile", Path.Combine(Path.GetTempPath(), "package.vsix"));
            }

            [Fact]
            [NUnit.Framework.Platform("Win")]
            public void Should_report_that_the_installer_was_not_started()
            {
                Error.ErrorRecord.FullyQualifiedErrorId.Should().StartWith("InstallVsixCommandError.InstallerNotStarted,");
            }

            [Fact]
            [NUnit.Framework.Platform("Win")]
            public void Should_warn_that_the_command_is_obsolete()
            {
                Warnings.Should().Contain("The command 'Install-Vsix' is obsolete. Use Install-ChocolateyVsixPackage instead. This command is no longer supported and will be removed in Chocolatey CLI v3.0.");
            }
        }
    }

    // ReSharper restore InconsistentNaming
}
