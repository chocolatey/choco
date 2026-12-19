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
using Chocolatey.PowerShell.Helpers;
using FluentAssertions;
using PackageVariables = chocolatey.StringResources.EnvironmentVariables.Package;

namespace Chocolatey.PowerShell.Tests.Commands
{
    // ReSharper disable InconsistentNaming

    /// <summary>
    /// Specs for the commands that run native installers: Start-ChocolateyInstaller, Install-ChocolateyPackage, and
    /// Uninstall-ChocolateyPackage. The commands run in a runspace with <see cref="Elevation.IsElevated"/> overridden,
    /// and every case fails before an installer would be downloaded or run.
    /// </summary>
    public class NativeInstallerCommandSpecs
    {
        public abstract class CommandSpecsBase : EnvironmentSpecsBase
        {
            protected RuntimeException Error;
            protected List<string> Warnings;

            protected virtual bool IsElevated => false;

            protected override string[] ManagedVariables { get; } =
            {
                PackageVariables.ChocolateyForceX86,
            };

            public override void Because()
            {
                var sessionState = InitialSessionState.CreateDefault();
                sessionState.Commands.Add(new SessionStateCmdletEntry("Start-ChocolateyInstaller", typeof(StartChocolateyInstallerCommand), null));
                sessionState.Commands.Add(new SessionStateCmdletEntry("Install-ChocolateyPackage", typeof(InstallChocolateyPackageCommand), null));
                sessionState.Commands.Add(new SessionStateCmdletEntry("Uninstall-ChocolateyPackage", typeof(UninstallChocolateyPackageCommand), null));
                sessionState.Commands.Add(new SessionStateAliasEntry("Install-ChocolateyInstallPackage", "Start-ChocolateyInstaller"));

                var originalIsElevated = Elevation.IsElevated;
                Elevation.IsElevated = () => IsElevated;

                try
                {
                    using (var runspace = RunspaceFactory.CreateRunspace(sessionState))
                    using (var powerShell = System.Management.Automation.PowerShell.Create())
                    {
                        runspace.Open();
                        powerShell.Runspace = runspace;
                        AddCommand(powerShell);

                        try
                        {
                            powerShell.Invoke();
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
                finally
                {
                    Elevation.IsElevated = originalIsElevated;
                }
            }

            protected abstract void AddCommand(System.Management.Automation.PowerShell powerShell);
        }

        public class When_starting_an_installer_without_elevation : CommandSpecsBase
        {
            public override void Context()
            {
                base.Context();
                // Without a 32-bit installer, the command fails before the installer would be run.
                Environment.SetEnvironmentVariable(PackageVariables.ChocolateyForceX86, "true");
            }

            protected override void AddCommand(System.Management.Automation.PowerShell powerShell)
            {
                powerShell
                    .AddCommand("Start-ChocolateyInstaller")
                    .AddParameter("PackageName", "package")
                    .AddParameter("File64", @"C:\installers\setup64.exe");
            }

            [Fact]
            public void Should_not_check_for_elevation()
            {
                Error.ErrorRecord.FullyQualifiedErrorId.Should().StartWith("StartChocolateyInstallerCommandError.ArchitectureNotSupported,");
            }

            [Fact]
            public void Should_not_warn()
            {
                Warnings.Should().BeEmpty();
            }
        }

        public class When_starting_an_installer_by_its_old_name : CommandSpecsBase
        {
            public override void Context()
            {
                base.Context();
                // Without a 32-bit installer, the command fails before the installer would be run.
                Environment.SetEnvironmentVariable(PackageVariables.ChocolateyForceX86, "true");
            }

            protected override void AddCommand(System.Management.Automation.PowerShell powerShell)
            {
                powerShell
                    .AddCommand("Install-ChocolateyInstallPackage")
                    .AddParameter("PackageName", "package")
                    .AddParameter("File64", @"C:\installers\setup64.exe");
            }

            [Fact]
            public void Should_warn_that_the_old_name_is_deprecated()
            {
                Warnings.Should().Contain("The 'Install-ChocolateyInstallPackage' alias is deprecated and will be removed in a future version. Use 'Start-ChocolateyInstaller' to ensure compatibility with future versions of Chocolatey.");
            }
        }

        public class When_starting_a_32_bit_installation_without_a_32_bit_installer : CommandSpecsBase
        {
            protected override bool IsElevated => true;

            public override void Context()
            {
                base.Context();
                Environment.SetEnvironmentVariable(PackageVariables.ChocolateyForceX86, "true");
            }

            protected override void AddCommand(System.Management.Automation.PowerShell powerShell)
            {
                powerShell
                    .AddCommand("Start-ChocolateyInstaller")
                    .AddParameter("PackageName", "package")
                    .AddParameter("File64", @"C:\installers\setup64.exe");
            }

            [Fact]
            public void Should_throw_the_architecture_not_supported_error()
            {
                Error.ErrorRecord.FullyQualifiedErrorId.Should().StartWith("StartChocolateyInstallerCommandError.ArchitectureNotSupported,");
                Error.ErrorRecord.Exception.Message.Should().Be("32-bit installation is not supported for package");
            }
        }

        public class When_installing_a_package_without_elevation : CommandSpecsBase
        {
            public override void Context()
            {
                base.Context();
                // Without a 32-bit installer, the command fails before the installer would be run.
                Environment.SetEnvironmentVariable(PackageVariables.ChocolateyForceX86, "true");
            }

            protected override void AddCommand(System.Management.Automation.PowerShell powerShell)
            {
                powerShell
                    .AddCommand("Install-ChocolateyPackage")
                    .AddParameter("PackageName", "package")
                    .AddParameter("Url64", @"C:\installers\setup64.exe")
                    .AddParameter("UseOriginalLocation");
            }

            [Fact]
            public void Should_not_check_for_elevation()
            {
                Error.ErrorRecord.FullyQualifiedErrorId.Should().StartWith("InstallChocolateyPackageCommandError.ArchitectureNotSupported,");
            }
        }

        public class When_uninstalling_a_package_without_elevation : CommandSpecsBase
        {
            protected override void AddCommand(System.Management.Automation.PowerShell powerShell)
            {
                // An uninstaller that does not exist, so the command fails when starting it.
                powerShell
                    .AddCommand("Uninstall-ChocolateyPackage")
                    .AddParameter("PackageName", "package")
                    .AddParameter("FileType", "exe")
                    .AddParameter("File", Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "uninstall.exe"));
            }

            [Fact]
            public void Should_not_check_for_elevation()
            {
                Error.ErrorRecord.FullyQualifiedErrorId.Should().StartWith("UninstallChocolateyPackageCommandError.ProcessNotStarted,");
            }
        }
    }

    // ReSharper restore InconsistentNaming
}
