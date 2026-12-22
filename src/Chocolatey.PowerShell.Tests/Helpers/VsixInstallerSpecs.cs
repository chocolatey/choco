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
using System.Diagnostics;
using System.IO;
using System.Management.Automation;
using System.Threading;
using Chocolatey.PowerShell.Helpers;
using FluentAssertions;
using Microsoft.Win32;
using Moq;
using PackageVariables = chocolatey.StringResources.EnvironmentVariables.Package;

namespace Chocolatey.PowerShell.Tests.Helpers
{
    // ReSharper disable InconsistentNaming

    public class VsixInstallerSpecs
    {
        /// <summary>
        /// Gives each spec a temporary key under <c>HKCU\Software\ChocolateyTests</c> to stand in for the Visual Studio
        /// key, with a subkey for each version that <see cref="Versions"/> names.
        /// </summary>
        public abstract class FindInstallerSpecsBase : TinySpec
        {
            private string _rootPath;
            private RegistryKey _visualStudioKey;

            protected string Result;
            protected Exception Error;

            /// <summary>
            /// The version keys to create, each with the InstallDir value to give it, or <c>null</c> for none.
            /// </summary>
            protected abstract Dictionary<string, string> Versions { get; }

            protected abstract int VisualStudioVersion { get; }

            public override void Context()
            {
                _rootPath = $@"Software\ChocolateyTests\{Guid.NewGuid():N}";
                _visualStudioKey = Registry.CurrentUser.CreateSubKey(_rootPath);

                foreach (var version in Versions)
                {
                    using (var versionKey = _visualStudioKey.CreateSubKey(version.Key))
                    {
                        if (version.Value != null)
                        {
                            versionKey.SetValue("InstallDir", version.Value);
                        }
                    }
                }
            }

            public override void Because()
            {
                try
                {
                    Result = VsixInstaller.FindInstaller(_visualStudioKey, VisualStudioVersion);
                }
                catch (Exception error)
                {
                    Error = error;
                }
            }

            public override void AfterObservations()
            {
                _visualStudioKey?.Dispose();
                Registry.CurrentUser.DeleteSubKeyTree(_rootPath, throwOnMissingSubKey: false);
            }
        }

        public class When_finding_the_most_recent_version : FindInstallerSpecsBase
        {
            protected override Dictionary<string, string> Versions { get; } = new Dictionary<string, string>
            {
                { "9.0", @"C:\VS9\IDE\" },
                { "10.0", @"C:\VS10\IDE\" },
                { "14.0", @"C:\VS14\IDE\" },
                { "12.0", @"C:\VS12\IDE\" },
                { "15.0", null },
                { "Setup", @"C:\Setup\" },
            };

            protected override int VisualStudioVersion => 0;

            [Fact]
            public void Should_use_the_highest_version_with_an_install_folder()
            {
                Result.Should().Be(@"C:\VS14\IDE\VsixInstaller.exe");
            }
        }

        public class When_finding_the_most_recent_version_by_number : FindInstallerSpecsBase
        {
            protected override Dictionary<string, string> Versions { get; } = new Dictionary<string, string>
            {
                { "9.0", @"C:\VS9\IDE\" },
                { "10.0", @"C:\VS10\IDE\" },
            };

            protected override int VisualStudioVersion => 0;

            [Fact]
            public void Should_compare_the_versions_as_numbers()
            {
                Result.Should().Be(@"C:\VS10\IDE\VsixInstaller.exe");
            }
        }

        public class When_finding_a_specific_version : FindInstallerSpecsBase
        {
            protected override Dictionary<string, string> Versions { get; } = new Dictionary<string, string>
            {
                { "12.0", @"C:\VS12\IDE\" },
                { "14.0", @"C:\VS14\IDE\" },
            };

            protected override int VisualStudioVersion => 12;

            [Fact]
            public void Should_use_that_version()
            {
                Result.Should().Be(@"C:\VS12\IDE\VsixInstaller.exe");
            }
        }

        public class When_finding_a_version_that_only_matches_the_end_of_another : FindInstallerSpecsBase
        {
            protected override Dictionary<string, string> Versions { get; } = new Dictionary<string, string>
            {
                { "14.0", @"C:\VS14\IDE\" },
            };

            protected override int VisualStudioVersion => 4;

            [Fact]
            public void Should_not_find_it()
            {
                Error.Should().BeOfType<InvalidOperationException>()
                    .Which.Message.Should().Be("Visual Studio is not installed or the specified version is not present.");
            }
        }

        public class When_finding_a_version_that_has_no_install_folder : FindInstallerSpecsBase
        {
            protected override Dictionary<string, string> Versions { get; } = new Dictionary<string, string>
            {
                { "14.0", null },
                { "15.0", string.Empty },
            };

            protected override int VisualStudioVersion => 15;

            [Fact]
            public void Should_not_find_it()
            {
                Error.Should().BeOfType<InvalidOperationException>()
                    .Which.Message.Should().Be("Visual Studio is not installed or the specified version is not present.");
            }
        }

        public class When_no_version_has_an_install_folder : FindInstallerSpecsBase
        {
            protected override Dictionary<string, string> Versions { get; } = new Dictionary<string, string>
            {
                { "16.0", null },
                { "17.0", null },
            };

            protected override int VisualStudioVersion => 0;

            [Fact]
            public void Should_report_that_visual_studio_is_not_installed()
            {
                Error.Should().BeOfType<InvalidOperationException>()
                    .Which.Message.Should().Be("Visual Studio is not installed or the specified version is not present.");
            }
        }

        public class When_the_most_recent_version_cannot_install_vsix_packages : FindInstallerSpecsBase
        {
            protected override Dictionary<string, string> Versions { get; } = new Dictionary<string, string>
            {
                { "8.0", @"C:\VS8\IDE\" },
                { "9.0", @"C:\VS9\IDE\" },
            };

            protected override int VisualStudioVersion => 0;

            [Fact]
            public void Should_report_the_minimum_version()
            {
                Error.Should().BeOfType<NotSupportedException>()
                    .Which.Message.Should().Be("This installed VS version, 9.0, does not support installing VSIX packages. Version 10 is the minimum acceptable version.");
            }
        }

        public class When_the_specific_version_cannot_install_vsix_packages : FindInstallerSpecsBase
        {
            protected override Dictionary<string, string> Versions { get; } = new Dictionary<string, string>
            {
                { "9.0", @"C:\VS9\IDE\" },
                { "14.0", @"C:\VS14\IDE\" },
            };

            protected override int VisualStudioVersion => 9;

            [Fact]
            public void Should_report_the_minimum_version()
            {
                Error.Should().BeOfType<NotSupportedException>()
                    .Which.Message.Should().Be("This installed VS version, 9.0, does not support installing VSIX packages. Version 10 is the minimum acceptable version.");
            }
        }

        public class When_there_is_no_visual_studio_key : TinySpec
        {
            private Exception _error;

            public override void Context()
            {
            }

            public override void Because()
            {
                try
                {
                    VsixInstaller.FindInstaller(visualStudioKey: null, visualStudioVersion: 0);
                }
                catch (Exception error)
                {
                    _error = error;
                }
            }

            [Fact]
            public void Should_report_that_visual_studio_is_not_installed()
            {
                _error.Should().BeOfType<InvalidOperationException>()
                    .Which.Message.Should().Be("Visual Studio is not installed or the specified version is not present.");
            }
        }

        public class When_naming_the_download : TinySpec
        {
            public override void Context()
            {
            }

            public override void Because()
            {
            }

            [InlineData("package", @"C:\Temp\package.vsix")]
            [InlineData("My Visual Studio Package", @"C:\Temp\MyVisualStudioPackage.vsix")]
            [NUnit.Framework.Platform("Win")]
            public void Should_put_it_in_the_temporary_folder_without_spaces(string packageName, string expected)
            {
                VsixInstaller.GetDownloadPath(@"C:\Temp", packageName).Should().Be(expected);
            }
        }

        public class When_checking_the_exit_code : TinySpec
        {
            public override void Context()
            {
            }

            public override void Because()
            {
            }

            [InlineData(0, true)]
            [InlineData(-1, true)]
            [InlineData(1001, true)]
            [InlineData(1, false)]
            [InlineData(2003, false)]
            public void Should_treat_only_positive_codes_other_than_already_installed_as_failures(int exitCode, bool expected)
            {
                VsixInstaller.IsSuccessExitCode(exitCode).Should().Be(expected);
            }
        }

        public class When_getting_the_installer_arguments : TinySpec
        {
            public override void Context()
            {
            }

            public override void Because()
            {
            }

            [InlineData(@"C:\Temp\package.vsix", @"/q ""C:\Temp\package.vsix""")]
            [InlineData(@"C:\Users\Some One\AppData\Local\Temp\package.vsix", @"/q ""C:\Users\Some One\AppData\Local\Temp\package.vsix""")]
            public void Should_install_the_file_quietly(string installFile, string expected)
            {
                VsixInstaller.GetInstallerArguments(installFile).Should().Be(expected);
            }
        }

        /// <summary>
        /// Installs with a <see cref="TestVsixInstaller"/>, which records the installer it would run instead of running it.
        /// </summary>
        public abstract class InstallSpecsBase : EnvironmentSpecsBase
        {
            protected Mock<ICommandRuntime> CommandRuntime;
            protected TestVsixInstaller Installer;
            protected int Result;

            protected override string[] ManagedVariables { get; } =
            {
                PackageVariables.ChocolateyPackageName,
                PackageVariables.ChocolateyInstallDirectoryPackage,
            };

            public override void Context()
            {
                base.Context();
                CommandRuntime = new Mock<ICommandRuntime>();
                var cmdlet = new TestCmdlet { CommandRuntime = CommandRuntime.Object };
                Installer = new TestVsixInstaller(cmdlet) { ExitCode = 1001 };
            }

            public override void Because()
            {
                Result = Installer.Install(@"C:\VS14\IDE\VsixInstaller.exe", @"C:\Temp\package.vsix");
            }
        }

        public class When_installing_a_vsix_package : InstallSpecsBase
        {
            [Fact]
            public void Should_run_the_installer_quietly_with_the_file()
            {
                Installer.Runs.Should().ContainSingle()
                    .Which.Should().Be((@"C:\VS14\IDE\VsixInstaller.exe", @"/q ""C:\Temp\package.vsix"""));
            }

            [Fact]
            public void Should_return_the_exit_code()
            {
                Result.Should().Be(1001);
            }

            [Fact]
            public void Should_write_what_it_installs()
            {
                // Without a host, the message is written as verbose.
                CommandRuntime.Verify(runtime => runtime.WriteVerbose(@"Installing C:\Temp\package.vsix using C:\VS14\IDE\VsixInstaller.exe"), Times.Once);
            }

            [Fact]
            public void Should_not_warn()
            {
                CommandRuntime.Verify(runtime => runtime.WriteWarning(It.IsAny<string>()), Times.Never);
            }
        }

        public class When_installing_a_package_that_should_go_to_another_folder : InstallSpecsBase
        {
            public override void Context()
            {
                base.Context();
                Environment.SetEnvironmentVariable(PackageVariables.ChocolateyPackageName, "package");
                Environment.SetEnvironmentVariable(PackageVariables.ChocolateyInstallDirectoryPackage, "PACKAGE");
            }

            [Fact]
            public void Should_warn_that_the_install_folder_cannot_be_changed()
            {
                CommandRuntime.Verify(runtime => runtime.WriteWarning("Install Directory override not available for VSIX packages."), Times.Once);
            }

            [Fact]
            public void Should_still_install()
            {
                Installer.Runs.Should().ContainSingle();
            }
        }

        public class When_installing_a_package_while_another_should_go_to_another_folder : InstallSpecsBase
        {
            public override void Context()
            {
                base.Context();
                Environment.SetEnvironmentVariable(PackageVariables.ChocolateyPackageName, "package");
                Environment.SetEnvironmentVariable(PackageVariables.ChocolateyInstallDirectoryPackage, "other");
            }

            [Fact]
            public void Should_not_warn()
            {
                CommandRuntime.Verify(runtime => runtime.WriteWarning(It.IsAny<string>()), Times.Never);
            }
        }

        public class When_running_the_installer : TinySpec
        {
            private TestVsixInstaller _installer;
            private int _exitCode;

            public override void Context()
            {
                _installer = new TestVsixInstaller(new TestCmdlet());
            }

            public override void Because()
            {
            }

            [Fact]
            [NUnit.Framework.Platform("Win")]
            public void Should_return_the_exit_code_of_the_process()
            {
                _exitCode = _installer.RunRealInstaller(Environment.GetEnvironmentVariable("ComSpec"), "/c exit 7");

                _exitCode.Should().Be(7);
            }
        }

        public class When_the_command_is_stopped_while_the_installer_runs : TinySpec
        {
            private TestVsixInstaller _installer;
            private Exception _error;
            private TimeSpan _elapsed;

            public override void Context()
            {
                var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(1));
                _installer = new TestVsixInstaller(new TestCmdlet(), cancellation.Token);
            }

            public override void Because()
            {
            }

            [Fact]
            [NUnit.Framework.Platform("Win")]
            public void Should_stop_waiting_for_the_installer()
            {
                var stopwatch = Stopwatch.StartNew();
                try
                {
                    // Waits for about 30 seconds unless it is stopped.
                    _installer.RunRealInstaller(Path.Combine(Environment.SystemDirectory, "PING.EXE"), "-n 31 127.0.0.1");
                }
                catch (Exception error)
                {
                    _error = error;
                }

                _elapsed = stopwatch.Elapsed;

                _error.Should().BeAssignableTo<OperationCanceledException>();
                _elapsed.Should().BeLessThan(TimeSpan.FromSeconds(20));
            }
        }

        /// <summary>
        /// Records the installer it is asked to run and returns <see cref="ExitCode"/>, or runs the real process through
        /// <see cref="RunRealInstaller"/>.
        /// </summary>
        public class TestVsixInstaller : VsixInstaller
        {
            public TestVsixInstaller(PSCmdlet cmdlet)
                : this(cmdlet, CancellationToken.None)
            {
            }

            public TestVsixInstaller(PSCmdlet cmdlet, CancellationToken cancellationToken)
                : base(cmdlet, cancellationToken)
            {
            }

            public int ExitCode { get; set; }

            public List<(string installer, string arguments)> Runs { get; } = new List<(string installer, string arguments)>();

            public int RunRealInstaller(string installer, string arguments)
            {
                return base.RunInstaller(installer, arguments);
            }

            protected override int RunInstaller(string installer, string arguments)
            {
                Runs.Add((installer, arguments));
                return ExitCode;
            }
        }
    }

    // ReSharper restore InconsistentNaming
}
