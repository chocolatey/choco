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
using Chocolatey.PowerShell.Helpers;
using Chocolatey.PowerShell.Shared;
using FluentAssertions;
using Moq;
using PackageVariables = chocolatey.StringResources.EnvironmentVariables.Package;
using SystemVariables = chocolatey.StringResources.EnvironmentVariables.System;

namespace Chocolatey.PowerShell.Tests.Helpers
{
    // ReSharper disable InconsistentNaming

    public class NativeInstallerSpecs
    {
        private const string SystemRoot = @"C:\Windows";
        private const string Msiexec = @"C:\Windows\System32\msiexec.exe";
        private const string Wusa = @"C:\Windows\System32\wusa.exe";
        private const string InstallerPath = @"C:\installers\setup.exe";

        public class When_choosing_the_installer_file : TinySpec
        {
            public override void Context()
            {
            }

            public override void Because()
            {
            }

            [InlineData("a.exe", "", false, "a.exe", "")]
            [InlineData("a.exe", "b.exe", false, "b.exe", "64-bit ")]
            [InlineData("", "b.exe", false, "b.exe", "64-bit ")]
            [InlineData("a.exe", "b.exe", true, "a.exe", "32-bit ")]
            [InlineData("a.exe", "", true, "a.exe", "")]
            public void Should_choose_the_file_for_the_architecture(string file, string file64, bool use32Bit, string expectedPath, string expectedBitness)
            {
                NativeInstaller.SelectInstallerFile("package", file, file64, use32Bit, out var bitnessMessage).Should().Be(expectedPath);
                bitnessMessage.Should().Be(expectedBitness);
            }

            [Fact]
            public void Should_not_support_32_bit_without_a_32_bit_file()
            {
                Action select = () => NativeInstaller.SelectInstallerFile("package", string.Empty, "b.exe", true, out _);

                select.Should().Throw<NotSupportedException>().WithMessage("32-bit installation is not supported for package");
            }

            [Fact]
            public void Should_require_a_file()
            {
                Action select = () => NativeInstaller.SelectInstallerFile("package", string.Empty, string.Empty, false, out _);

                select.Should().Throw<ArgumentException>().WithMessage("Package parameters incorrect, either File or File64 must be specified.");
            }
        }

        public class When_getting_the_installer_type : TinySpec
        {
            private static readonly InstallerType[] InstallerTypes = { InstallerType.Exe, InstallerType.Msi, InstallerType.Msp, InstallerType.Msu };
            private static readonly InstallerType[] UninstallerTypes = { InstallerType.Exe, InstallerType.Msi };

            public override void Context()
            {
            }

            public override void Because()
            {
            }

            [InlineData("exe", InstallerType.Exe)]
            [InlineData("msi", InstallerType.Msi)]
            [InlineData("MSI", InstallerType.Msi)]
            [InlineData("Msp", InstallerType.Msp)]
            [InlineData("msu", InstallerType.Msu)]
            public void Should_use_the_named_type_in_any_case(string fileType, InstallerType expected)
            {
                var commandRuntime = new Mock<ICommandRuntime>();
                var cmdlet = new TestCmdlet { CommandRuntime = commandRuntime.Object };

                NativeInstaller.GetInstallerType(cmdlet, fileType, InstallerTypes).Should().Be(expected);
                commandRuntime.Verify(r => r.WriteWarning(It.IsAny<string>()), Times.Never);
            }

            [InlineData("zip")]
            [InlineData(".msi")]
            [InlineData("")]
            public void Should_warn_and_use_exe_for_an_unrecognized_type(string fileType)
            {
                var commandRuntime = new Mock<ICommandRuntime>();
                var cmdlet = new TestCmdlet { CommandRuntime = commandRuntime.Object };

                NativeInstaller.GetInstallerType(cmdlet, fileType, InstallerTypes).Should().Be(InstallerType.Exe);
                commandRuntime.Verify(r => r.WriteWarning($"FileType '{fileType}' is unrecognized, using 'exe' instead."), Times.Once);
            }

            [Fact]
            public void Should_warn_and_use_exe_when_there_is_no_type()
            {
                var commandRuntime = new Mock<ICommandRuntime>();
                var cmdlet = new TestCmdlet { CommandRuntime = commandRuntime.Object };

                NativeInstaller.GetInstallerType(cmdlet, null, InstallerTypes).Should().Be(InstallerType.Exe);
                commandRuntime.Verify(r => r.WriteWarning("FileType '' is unrecognized, using 'exe' instead."), Times.Once);
            }

            [InlineData("exe", InstallerType.Exe, false)]
            [InlineData("msi", InstallerType.Msi, false)]
            [InlineData("msp", InstallerType.Exe, true)]
            [InlineData("msu", InstallerType.Exe, true)]
            public void Should_use_only_the_supported_types(string fileType, InstallerType expected, bool warns)
            {
                var commandRuntime = new Mock<ICommandRuntime>();
                var cmdlet = new TestCmdlet { CommandRuntime = commandRuntime.Object };

                NativeInstaller.GetInstallerType(cmdlet, fileType, UninstallerTypes).Should().Be(expected);
                commandRuntime.Verify(
                    r => r.WriteWarning($"FileType '{fileType}' is unrecognized, using 'exe' instead."),
                    warns ? Times.Once() : Times.Never());
            }
        }

        public class When_building_the_install_command : TinySpec
        {
            private const string FilePath = @"C:\tools\setup.file";

            public override void Context()
            {
            }

            public override void Because()
            {
            }

            [InlineData(InstallerType.Msi, false, Msiexec, "/i \"C:\\tools\\setup.file\" /S /norestart")]
            [InlineData(InstallerType.Msi, true, Msiexec, "/i \"C:\\tools\\setup.file\" /norestart")]
            [InlineData(InstallerType.Msp, false, Msiexec, "/update \"C:\\tools\\setup.file\" /S /norestart")]
            [InlineData(InstallerType.Msp, true, Msiexec, "/update \"C:\\tools\\setup.file\" /norestart")]
            [InlineData(InstallerType.Msu, false, Wusa, "\"C:\\tools\\setup.file\" /S /norestart")]
            [InlineData(InstallerType.Msu, true, Wusa, "\"C:\\tools\\setup.file\" /norestart")]
            [InlineData(InstallerType.Exe, false, FilePath, "/S /norestart")]
            [InlineData(InstallerType.Exe, true, FilePath, "/norestart")]
            public void Should_run_the_installer_with_the_arguments(InstallerType fileType, bool overrideArgs, string expectedExe, string expectedArguments)
            {
                var command = NativeInstaller.GetInstallCommand(fileType, FilePath, "/S", "/norestart", overrideArgs, SystemRoot);

                command.ExeToRun.Should().Be(expectedExe);
                command.Arguments.Should().Be(expectedArguments);
            }

            [Fact]
            public void Should_keep_spaces_inside_the_arguments()
            {
                NativeInstaller.GetInstallCommand(InstallerType.Exe, FilePath, "/exe ", "/norestart ", false, SystemRoot).Arguments.Should().Be("/exe  /norestart ");
            }

            [Fact]
            public void Should_leave_out_empty_arguments()
            {
                NativeInstaller.GetInstallCommand(InstallerType.Msi, FilePath, string.Empty, string.Empty, false, SystemRoot).Arguments.Should().Be("/i \"C:\\tools\\setup.file\"");
            }
        }

        public class When_building_the_uninstall_command : TinySpec
        {
            private const string FilePath = @"C:\tools\uninstall.exe";

            public override void Context()
            {
            }

            public override void Because()
            {
            }

            [InlineData(InstallerType.Msi, false, Msiexec, "/x /S /norestart")]
            [InlineData(InstallerType.Msi, true, Msiexec, "/x /norestart")]
            [InlineData(InstallerType.Exe, false, FilePath, "/S /norestart")]
            [InlineData(InstallerType.Exe, true, FilePath, "/norestart")]
            public void Should_run_the_uninstaller_with_the_arguments(InstallerType fileType, bool overrideArgs, string expectedExe, string expectedArguments)
            {
                var command = NativeInstaller.GetUninstallCommand(fileType, FilePath, "/S", "/norestart", overrideArgs, SystemRoot);

                command.ExeToRun.Should().Be(expectedExe);
                command.Arguments.Should().Be(expectedArguments);
            }

            [InlineData(InstallerType.Msi, "/x  ")]
            [InlineData(InstallerType.Exe, " ")]
            public void Should_join_empty_arguments_with_spaces(InstallerType fileType, string expectedArguments)
            {
                NativeInstaller.GetUninstallCommand(fileType, FilePath, string.Empty, string.Empty, false, SystemRoot).Arguments.Should().Be(expectedArguments);
            }
        }

        public class When_finding_paths_in_arguments : TinySpec
        {
            public override void Context()
            {
            }

            public override void Because()
            {
            }

            [InlineData("/l \"C:\\logs\\a.log\"", "C:\\logs\\a.log")]
            [InlineData("/l \"C:\\Program Files\\logs\\a.log\"", "C:\\Program Files\\logs\\a.log")]
            [InlineData("TARGETDIR='D:\\apps'", "D:\\apps")]
            [InlineData("/log:C:\\logs\\b.log", "C:\\logs\\b.log")]
            [InlineData("/log:C:\\b\\b.log /l \"C:\\q\\a.log\"", "C:\\b\\b.log|C:\\q\\a.log")]
            [InlineData("/l \"C:\\q\\a.log\" /log:C:\\b\\b.log", "C:\\q\\a.log|C:\\b\\b.log")]
            [InlineData("/S", "")]
            public void Should_find_quoted_and_unquoted_paths(string arguments, string expected)
            {
                string.Join("|", NativeInstaller.GetPathsInArguments(arguments)).Should().Be(expected);
            }

            [Fact]
            public void Should_find_paths_in_each_set_of_arguments()
            {
                NativeInstaller.GetPathsInArguments("/l \"C:\\a\\a.log\"", null, "/log:C:\\b\\b.log").Should().Equal("C:\\a\\a.log", "C:\\b\\b.log");
            }
        }

        public class When_getting_the_error_record_for_an_exception : TinySpec
        {
            public override void Context()
            {
            }

            public override void Because()
            {
            }

            [InlineData(typeof(InvalidDataException), "CommandError.FileIsText", ErrorCategory.InvalidData)]
            [InlineData(typeof(System.ComponentModel.Win32Exception), "CommandError.ProcessNotStarted", ErrorCategory.OpenError)]
            [InlineData(typeof(NotSupportedException), "CommandError.ArchitectureNotSupported", ErrorCategory.NotImplemented)]
            [InlineData(typeof(ArgumentException), "CommandError.FileNotSpecified", ErrorCategory.InvalidArgument)]
            [InlineData(typeof(InvalidOperationException), "CommandError.ExitCodeNotValid", ErrorCategory.InvalidResult)]
            public void Should_use_the_error_id_and_category_for_the_exception(Type exceptionType, string expectedErrorId, ErrorCategory expectedCategory)
            {
                var error = (Exception)Activator.CreateInstance(exceptionType);

                NativeInstaller.TryGetErrorRecord(error, "CommandError", "package", out var errorRecord).Should().BeTrue();
                errorRecord.FullyQualifiedErrorId.Should().Be(expectedErrorId);
                errorRecord.CategoryInfo.Category.Should().Be(expectedCategory);
                errorRecord.TargetObject.Should().Be("package");
                errorRecord.Exception.Should().BeSameAs(error);
            }

            [InlineData(typeof(UnauthorizedAccessException))]
            [InlineData(typeof(OperationCanceledException))]
            [InlineData(typeof(IOException))]
            public void Should_leave_other_exceptions_to_the_command(Type exceptionType)
            {
                var error = (Exception)Activator.CreateInstance(exceptionType);

                NativeInstaller.TryGetErrorRecord(error, "CommandError", "package", out var errorRecord).Should().BeFalse();
                errorRecord.Should().BeNull();
            }
        }

        public class When_getting_the_download_directory : TinySpec
        {
            public override void Context()
            {
            }

            public override void Because()
            {
            }

            [InlineData(@"C:\Temp", "package", "1.0.0", @"C:\Temp\package\1.0.0")]
            [InlineData(@"C:\Temp", "package", null, @"C:\Temp\package")]
            [InlineData(@"C:\Temp\chocolatey\Chocolatey", "package", "1.0.0", @"C:\Temp\chocolatey\package\1.0.0")]
            public void Should_use_the_package_name_and_version(string temp, string packageName, string packageVersion, string expected)
            {
                NativeInstaller.GetDownloadDirectory(temp, packageName, packageVersion).Should().Be(expected);
            }
        }

        public class When_selecting_the_original_location : TinySpec
        {
            private const string Url = @"\\share\setup.exe";
            private const string Url64 = @"\\share\setup64.exe";

            private TestCmdlet _cmdlet;

            public override void Context()
            {
                _cmdlet = new TestCmdlet { CommandRuntime = new Mock<ICommandRuntime>().Object };
            }

            public override void Because()
            {
            }

            [InlineData(64, null, Url64)]
            [InlineData(64, "true", Url)]
            // Any value forces 32-bit, as Chocolatey CLI only ever sets the variable to 'true'.
            [InlineData(64, "false", Url)]
            [InlineData(32, null, Url)]
            public void Should_choose_the_location_for_the_architecture(int architectureWidth, string forceX86, string expected)
            {
                NativeInstaller.SelectOriginalLocation(_cmdlet, Url, Url64, architectureWidth, forceX86).Should().Be(expected);
            }

            [Fact]
            public void Should_use_the_32_bit_location_when_there_is_no_64_bit_location()
            {
                NativeInstaller.SelectOriginalLocation(_cmdlet, Url, string.Empty, 64, null).Should().Be(Url);
            }
        }

        /// <summary>
        /// Runs an installer or uninstaller with the process stubbed out, recording what would have been run.
        /// <see cref="Elevation.IsElevated"/> is overridden, so the specs do not depend on whether the runner is elevated.
        /// </summary>
        public abstract class RunSpecsBase : EnvironmentSpecsBase
        {
            private Func<bool> _originalIsElevated;

            protected Mock<ICommandRuntime> CommandRuntime;
            protected TestCmdlet Cmdlet;
            protected List<ChocolateyProcessOptions> Runs;
            protected Exception Error;

            protected virtual bool IsElevated => true;

            protected virtual int ExitCode => 0;

            protected override string[] ManagedVariables { get; } =
            {
                PackageVariables.ChocolateyForceX86,
                PackageVariables.ChocolateyInstallArguments,
                PackageVariables.ChocolateyInstallOverride,
                PackageVariables.ChocolateyInstallerType,
                PackageVariables.ChocolateyExitCode,
                SystemVariables.ChocolateyInstall,
            };

            public override void Context()
            {
                base.Context();

                CommandRuntime = new Mock<ICommandRuntime>();
                Cmdlet = new TestCmdlet { CommandRuntime = CommandRuntime.Object };
                Runs = new List<ChocolateyProcessOptions>();

                _originalIsElevated = Elevation.IsElevated;
                Elevation.IsElevated = () => IsElevated;
            }

            public override void Because()
            {
                try
                {
                    Run(options =>
                    {
                        Runs.Add(options);
                        return ExitCode;
                    });
                }
                catch (Exception error)
                {
                    Error = error;
                }
            }

            public override void AfterObservations()
            {
                Elevation.IsElevated = _originalIsElevated;
                base.AfterObservations();
            }

            protected abstract void Run(Func<ChocolateyProcessOptions, int> runProcess);

            protected void VerifyHost(string message)
            {
                CommandRuntime.Verify(r => r.WriteVerbose(message), Times.Once);
            }

            protected void VerifyWarning(string message)
            {
                CommandRuntime.Verify(r => r.WriteWarning(message), Times.Once);
            }

            protected static string SystemMsiexec => $@"{Environment.GetEnvironmentVariable(SystemVariables.SystemRoot)}\System32\msiexec.exe";
        }

        public abstract class InstallSpecsBase : RunSpecsBase
        {
            protected ChocolateyInstallerOptions Options;

            protected virtual int ArchitectureWidth => 64;

            public override void Context()
            {
                base.Context();

                Options = new ChocolateyInstallerOptions
                {
                    PackageName = "package",
                    FileType = "exe",
                    SilentArgs = "/S",
                    File = InstallerPath,
                };
            }

            protected override void Run(Func<ChocolateyProcessOptions, int> runProcess)
            {
                NativeInstaller.Install(Cmdlet, Options, ArchitectureWidth, runProcess);
            }
        }

        public class When_installing_an_exe : InstallSpecsBase
        {
            protected override int ExitCode => 3010;

            public override void Context()
            {
                base.Context();
                Options.ValidExitCodes = new[] { 0, 3010 };
            }

            [Fact]
            public void Should_not_fail()
            {
                Error.Should().BeNull();
            }

            [Fact]
            public void Should_run_the_installer_once_with_the_arguments()
            {
                Runs.Should().ContainSingle();
                Runs[0].ExeToRun.Should().Be(InstallerPath);
                Runs[0].Statements.Should().Be("/S");
            }

            [Fact]
            public void Should_pass_the_valid_exit_codes()
            {
                Runs[0].ValidExitCodes.Should().Equal(0, 3010);
            }

            [Fact]
            public void Should_run_the_installer_in_its_folder()
            {
                Runs[0].WorkingDirectory.Should().Be(@"C:\installers");
            }

            [Fact]
            public void Should_require_elevation_to_run_the_installer()
            {
                Runs[0].RequireElevation.Should().BeTrue();
            }

            [Fact]
            public void Should_set_the_installer_type()
            {
                Environment.GetEnvironmentVariable(PackageVariables.ChocolateyInstallerType).Should().Be("exe");
            }

            [Fact]
            public void Should_set_the_exit_code()
            {
                Environment.GetEnvironmentVariable(PackageVariables.ChocolateyExitCode).Should().Be("3010");
            }

            [Fact]
            public void Should_report_the_installation()
            {
                VerifyHost("Installing package...");
                VerifyHost("package has been installed.");
            }
        }

        public class When_installing_without_a_file_type : InstallSpecsBase
        {
            public override void Context()
            {
                base.Context();
                Options.FileType = string.Empty;
                Options.File = @"C:\installers\setup.MSI";
            }

            [Fact]
            public void Should_use_the_file_extension()
            {
                Environment.GetEnvironmentVariable(PackageVariables.ChocolateyInstallerType).Should().Be("msi");
                Runs[0].ExeToRun.Should().Be(SystemMsiexec);
            }

            [Fact]
            public void Should_say_that_the_extension_is_used()
            {
                CommandRuntime.Verify(r => r.WriteDebug("No FileType supplied. Using the file extension to determine FileType"), Times.Once);
            }
        }

        public class When_installing_an_unrecognized_file_type : InstallSpecsBase
        {
            public override void Context()
            {
                base.Context();
                Options.FileType = "zip";
            }

            [Fact]
            public void Should_warn_and_use_exe()
            {
                VerifyWarning("FileType 'zip' is unrecognized, using 'exe' instead.");
                Environment.GetEnvironmentVariable(PackageVariables.ChocolateyInstallerType).Should().Be("exe");
                Runs[0].ExeToRun.Should().Be(InstallerPath);
            }
        }

        public class When_installing_with_arguments_given_to_chocolatey : InstallSpecsBase
        {
            public override void Context()
            {
                base.Context();
                Environment.SetEnvironmentVariable(PackageVariables.ChocolateyInstallArguments, "TARGETDIR=C:\\apps");
            }

            [Fact]
            public void Should_add_them_after_the_package_arguments()
            {
                Runs[0].Statements.Should().Be("/S TARGETDIR=C:\\apps");
            }

            [Fact]
            public void Should_suggest_the_install_directory_option()
            {
                CommandRuntime.Verify(r => r.WriteWarning(It.Is<string>(m => m.StartsWith("Pro / Business supports a single, ubiquitous install directory option."))), Times.Once);
            }
        }

        public class When_installing_with_arguments_that_override_the_package_arguments : InstallSpecsBase
        {
            public override void Context()
            {
                base.Context();
                Environment.SetEnvironmentVariable(PackageVariables.ChocolateyInstallArguments, "/quiet");
                Environment.SetEnvironmentVariable(PackageVariables.ChocolateyInstallOverride, "true");
            }

            [Fact]
            public void Should_use_only_the_arguments_given_to_chocolatey()
            {
                Runs[0].Statements.Should().Be("/quiet");
            }

            [Fact]
            public void Should_say_that_the_arguments_are_replaced()
            {
                VerifyHost("Overriding package arguments with '/quiet' (replacing '/S')");
            }
        }

        public class When_installing_with_32_bit_forced : InstallSpecsBase
        {
            public override void Context()
            {
                base.Context();
                Options.File64 = @"C:\installers\setup64.exe";
                Environment.SetEnvironmentVariable(PackageVariables.ChocolateyForceX86, "true");
            }

            [Fact]
            public void Should_run_the_32_bit_installer()
            {
                Runs[0].ExeToRun.Should().Be(InstallerPath);
                VerifyHost("Installing 32-bit package...");
            }
        }

        public class When_installing_with_paths_in_the_arguments : InstallSpecsBase
        {
            private string _root;

            public override void Context()
            {
                base.Context();
                _root = Path.Combine(Path.GetTempPath(), "NativeInstallerSpecs-" + Guid.NewGuid().ToString("N"));
                Options.SilentArgs = $"/log:{_root}\\unquoted\\a.log /l \"{_root}\\quoted folder\\b.log\"";
            }

            public override void AfterObservations()
            {
                if (Directory.Exists(_root))
                {
                    Directory.Delete(_root, recursive: true);
                }

                base.AfterObservations();
            }

            [Fact]
            public void Should_create_the_folder_of_a_path_without_quotes()
            {
                Directory.Exists(Path.Combine(_root, "unquoted")).Should().BeTrue();
            }

            [Fact]
            public void Should_create_the_folder_of_a_quoted_path()
            {
                Directory.Exists(Path.Combine(_root, "quoted folder")).Should().BeTrue();
            }
        }

        public class When_installing_without_elevation : InstallSpecsBase
        {
            protected override bool IsElevated => false;

            [Fact]
            public void Should_throw_an_unauthorized_access_exception()
            {
                Error.Should().BeOfType<UnauthorizedAccessException>();
            }

            [Fact]
            public void Should_not_run_the_installer()
            {
                Runs.Should().BeEmpty();
            }

            [Fact]
            public void Should_not_report_an_installation()
            {
                CommandRuntime.Verify(r => r.WriteVerbose(It.IsAny<string>()), Times.Never);
            }
        }

        public abstract class UninstallSpecsBase : RunSpecsBase
        {
            protected ChocolateyUninstallerOptions Options;

            public override void Context()
            {
                base.Context();

                Options = new ChocolateyUninstallerOptions
                {
                    PackageName = "package",
                    FileType = "msi",
                    SilentArgs = "{00000000-0000-0000-0000-000000000000} /qn",
                };
            }

            protected override void Run(Func<ChocolateyProcessOptions, int> runProcess)
            {
                NativeInstaller.Uninstall(Cmdlet, Options, runProcess);
            }
        }

        public class When_uninstalling_an_msi : UninstallSpecsBase
        {
            [Fact]
            public void Should_not_fail()
            {
                Error.Should().BeNull();
            }

            [Fact]
            public void Should_run_msiexec_with_the_arguments()
            {
                Runs.Should().ContainSingle();
                Runs[0].ExeToRun.Should().Be(SystemMsiexec);
                Runs[0].Statements.Should().Be("/x {00000000-0000-0000-0000-000000000000} /qn ");
            }

            [Fact]
            public void Should_report_the_uninstallation()
            {
                VerifyHost("Uninstalling package...");
                VerifyHost("package has been uninstalled.");
            }
        }

        public class When_uninstalling_an_unrecognized_file_type : UninstallSpecsBase
        {
            public override void Context()
            {
                base.Context();
                Options.FileType = "msu";
                Options.File = @"C:\tools\uninstall.exe";
                Options.SilentArgs = "/S";
            }

            [Fact]
            public void Should_warn_and_use_exe()
            {
                VerifyWarning("FileType 'msu' is unrecognized, using 'exe' instead.");
                Runs[0].ExeToRun.Should().Be(@"C:\tools\uninstall.exe");
                Runs[0].Statements.Should().Be("/S ");
            }
        }

        public class When_uninstalling_without_elevation : UninstallSpecsBase
        {
            protected override bool IsElevated => false;

            [Fact]
            public void Should_throw_an_unauthorized_access_exception()
            {
                Error.Should().BeOfType<UnauthorizedAccessException>();
            }

            [Fact]
            public void Should_not_run_the_uninstaller()
            {
                Runs.Should().BeEmpty();
            }
        }
    }

    // ReSharper restore InconsistentNaming
}
