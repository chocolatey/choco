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
using System.IO.Compression;
using System.Linq;
using System.Management.Automation;
using System.Management.Automation.Runspaces;
using System.Text;
using Chocolatey.PowerShell.Commands;
using FluentAssertions;
using PackageVariables = chocolatey.StringResources.EnvironmentVariables.Package;
using SystemVariables = chocolatey.StringResources.EnvironmentVariables.System;

namespace Chocolatey.PowerShell.Tests.Commands
{
    // ReSharper disable InconsistentNaming

    /// <summary>
    /// Specs for Install-ChocolateyZipPackage and Uninstall-ChocolateyZipPackage. The commands run in a runspace
    /// against a temporary folder. Installs use a local archive and the built-in decompression, so they need neither
    /// a network nor 7-Zip.
    /// </summary>
    public class ZipPackageCommandSpecs
    {
        public abstract class ZipPackageCommandSpecsBase : EnvironmentSpecsBase
        {
            protected const string PackageName = "zippkg";

            protected string Root;
            protected string PackageFolder;
            protected string Destination;
            protected List<string> Output = new List<string>();
            protected List<ErrorRecord> Errors = new List<ErrorRecord>();
            protected RuntimeException Error;

            protected override string[] ManagedVariables { get; } =
            {
                SystemVariables.Temp,
                PackageVariables.ChocolateyPackageName,
                PackageVariables.ChocolateyPackageVersion,
                PackageVariables.ChocolateyPackageFolder,
                PackageVariables.ChocolateyPackageInstallLocation,
                PackageVariables.ChocolateyInstallDirectoryPackage,
                PackageVariables.ChocolateyUseBuiltinCompression,
                PackageVariables.ChocolateyForceX86,
                PackageVariables.ChocolateyUrlOverride,
                PackageVariables.ChocolateyUrl64bitOverride,
                PackageVariables.ChocolateyChecksum32,
                PackageVariables.ChocolateyChecksumType32,
                PackageVariables.ChocolateyChecksum64,
                PackageVariables.ChocolateyChecksumType64,
            };

            public override void Context()
            {
                // The root is chosen before the base class clears TEMP.
                Root = Path.Combine(Path.GetTempPath(), "ChocolateyZipPackageSpecs", Guid.NewGuid().ToString("N"));
                PackageFolder = Path.Combine(Root, "lib", PackageName);
                Destination = Path.Combine(Root, "dest");

                base.Context();

                Directory.CreateDirectory(Root);
                Environment.SetEnvironmentVariable(PackageVariables.ChocolateyPackageFolder, PackageFolder);
            }

            public override void AfterObservations()
            {
                base.AfterObservations();

                if (Directory.Exists(Root))
                {
                    foreach (var file in Directory.GetFiles(Root, "*", SearchOption.AllDirectories))
                    {
                        File.SetAttributes(file, FileAttributes.Normal);
                    }

                    Directory.Delete(Root, recursive: true);
                }
            }

            /// <summary>
            /// Runs each command, as added by one of the <paramref name="commands"/>, in turn in the same new runspace,
            /// keeping the output as text, the non-terminating errors, and the first terminating error, after which
            /// no more commands are run.
            /// </summary>
            protected void Run(params Action<System.Management.Automation.PowerShell>[] commands)
            {
                var sessionState = InitialSessionState.CreateDefault();
                sessionState.Commands.Add(new SessionStateCmdletEntry("Install-ChocolateyZipPackage", typeof(InstallChocolateyZipPackageCommand), null));
                sessionState.Commands.Add(new SessionStateCmdletEntry("Uninstall-ChocolateyZipPackage", typeof(UninstallChocolateyZipPackageCommand), null));

                using (var runspace = RunspaceFactory.CreateRunspace(sessionState))
                {
                    runspace.Open();

                    foreach (var addCommand in commands)
                    {
                        using (var powerShell = System.Management.Automation.PowerShell.Create())
                        {
                            powerShell.Runspace = runspace;
                            addCommand(powerShell);

                            try
                            {
                                Output.AddRange(powerShell.Invoke().Select(item => item?.ToString()));
                            }
                            catch (RuntimeException error)
                            {
                                Error = error;
                                return;
                            }
                            finally
                            {
                                Errors.AddRange(powerShell.Streams.Error);
                            }
                        }
                    }
                }
            }

            protected string CreateFile(string relativePath, string content = "content")
            {
                var path = Path.Combine(Root, relativePath);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, content);

                return path;
            }
        }

        public abstract class InstallSpecsBase : ZipPackageCommandSpecsBase
        {
            protected string ArchivePath;
            protected string PackageTempFolder;

            public override void Context()
            {
                base.Context();

                ArchivePath = Path.Combine(Root, "source", "archive.zip");
                PackageTempFolder = Path.Combine(Root, "temp", PackageName, "1.0.0");

                Environment.SetEnvironmentVariable(SystemVariables.Temp, Path.Combine(Root, "temp"));
                Environment.SetEnvironmentVariable(PackageVariables.ChocolateyPackageName, PackageName);
                Environment.SetEnvironmentVariable(PackageVariables.ChocolateyPackageVersion, "1.0.0");
                Environment.SetEnvironmentVariable(PackageVariables.ChocolateyUseBuiltinCompression, "true");

                CreateArchive(ArchivePath, "tools/app.exe", "tools/readme.txt", "other/data.txt");
            }

            protected static void CreateArchive(string path, params string[] entries)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));

                using (var file = File.Create(path))
                using (var archive = new ZipArchive(file, ZipArchiveMode.Create))
                {
                    foreach (var name in entries)
                    {
                        using (var writer = new StreamWriter(archive.CreateEntry(name).Open()))
                        {
                            writer.Write(name);
                        }
                    }
                }
            }

            protected string Extracted(string entry)
            {
                return Path.Combine(Destination, entry.Replace('/', Path.DirectorySeparatorChar));
            }
        }

        public class When_installing_from_a_local_archive : InstallSpecsBase
        {
            public override void Because()
            {
                Run(powerShell => powerShell
                    .AddCommand("Install-ChocolateyZipPackage")
                    .AddParameter("PackageName", PackageName)
                    .AddParameter("Url", ArchivePath)
                    .AddParameter("UnzipLocation", Destination));
            }

            [Fact]
            public void Should_not_fail()
            {
                Error.Should().BeNull();
                Errors.Should().BeEmpty();
            }

            [Fact]
            public void Should_return_the_unzip_location()
            {
                Output.Should().Equal(Destination);
            }

            [Fact]
            public void Should_copy_the_archive_to_the_temporary_folder_of_the_package()
            {
                File.Exists(Path.Combine(PackageTempFolder, "archive.zip")).Should().BeTrue();
            }

            [Fact]
            public void Should_extract_every_file()
            {
                File.ReadAllText(Extracted("tools/app.exe")).Should().Be("tools/app.exe");
                File.ReadAllText(Extracted("tools/readme.txt")).Should().Be("tools/readme.txt");
                File.ReadAllText(Extracted("other/data.txt")).Should().Be("other/data.txt");
            }

            [Fact]
            public void Should_log_the_extracted_files_in_the_package_folder()
            {
                File.ReadAllLines(Path.Combine(PackageFolder, "archive.zip.txt")).Should().Equal(
                    Extracted("tools/app.exe"),
                    Extracted("tools/readme.txt"),
                    Extracted("other/data.txt"));
            }

            [Fact]
            public void Should_set_the_install_location()
            {
                Environment.GetEnvironmentVariable(PackageVariables.ChocolateyPackageInstallLocation).Should().Be(Destination);
            }
        }

        public class When_installing_from_the_file_parameter : InstallSpecsBase
        {
            public override void Because()
            {
                Run(powerShell => powerShell
                    .AddCommand("Install-ChocolateyZipPackage")
                    .AddParameter("PackageName", PackageName)
                    .AddParameter("File", ArchivePath)
                    .AddParameter("Destination", Destination));
            }

            [Fact]
            public void Should_extract_the_archive()
            {
                Error.Should().BeNull();
                File.Exists(Extracted("tools/app.exe")).Should().BeTrue();
            }
        }

        public class When_installing_with_positional_parameters : InstallSpecsBase
        {
            public override void Because()
            {
                Run(powerShell => powerShell
                    .AddCommand("Install-ChocolateyZipPackage")
                    .AddArgument(PackageName)
                    .AddArgument(ArchivePath)
                    .AddArgument(Destination));
            }

            [Fact]
            public void Should_extract_the_archive()
            {
                Error.Should().BeNull();
                Output.Should().Equal(Destination);
                File.Exists(Extracted("tools/app.exe")).Should().BeTrue();
            }
        }

        public class When_installing_a_specific_folder : InstallSpecsBase
        {
            public override void Because()
            {
                Run(powerShell => powerShell
                    .AddCommand("Install-ChocolateyZipPackage")
                    .AddParameter("PackageName", PackageName)
                    .AddParameter("Url", ArchivePath)
                    .AddParameter("UnzipLocation", Destination)
                    .AddParameter("SpecificFolder", "tools"));
            }

            [Fact]
            public void Should_extract_the_files_in_the_folder()
            {
                File.Exists(Extracted("tools/app.exe")).Should().BeTrue();
                File.Exists(Extracted("tools/readme.txt")).Should().BeTrue();
            }

            [Fact]
            public void Should_not_extract_other_files()
            {
                File.Exists(Extracted("other/data.txt")).Should().BeFalse();
            }
        }

        public class When_installing_with_logging_disabled : InstallSpecsBase
        {
            public override void Because()
            {
                Run(powerShell => powerShell
                    .AddCommand("Install-ChocolateyZipPackage")
                    .AddParameter("PackageName", PackageName)
                    .AddParameter("Url", ArchivePath)
                    .AddParameter("UnzipLocation", Destination)
                    .AddParameter("DisableLogging"));
            }

            [Fact]
            public void Should_extract_the_archive()
            {
                File.Exists(Extracted("tools/app.exe")).Should().BeTrue();
            }

            [Fact]
            public void Should_not_log_the_extracted_files()
            {
                File.Exists(Path.Combine(PackageFolder, "archive.zip.txt")).Should().BeFalse();
            }
        }

        public class When_installing_an_archive_that_does_not_exist : InstallSpecsBase
        {
            public override void Because()
            {
                Run(powerShell => powerShell
                    .AddCommand("Install-ChocolateyZipPackage")
                    .AddParameter("PackageName", PackageName)
                    .AddParameter("Url", Path.Combine(Root, "source", "missing.zip"))
                    .AddParameter("UnzipLocation", Destination));
            }

            [Fact]
            public void Should_throw_the_download_error()
            {
                Error.ErrorRecord.FullyQualifiedErrorId.Should().StartWith("InstallChocolateyZipPackageCommandError.UnknownError,");
            }

            [Fact]
            public void Should_not_extract_anything()
            {
                Directory.Exists(Destination).Should().BeFalse();
            }
        }

        public class When_installing_an_archive_that_is_not_valid : InstallSpecsBase
        {
            public override void Context()
            {
                base.Context();
                File.WriteAllText(ArchivePath, "not an archive");
            }

            public override void Because()
            {
                Run(powerShell => powerShell
                    .AddCommand("Install-ChocolateyZipPackage")
                    .AddParameter("PackageName", PackageName)
                    .AddParameter("Url", ArchivePath)
                    .AddParameter("UnzipLocation", Destination));
            }

            [Fact]
            public void Should_throw_the_extraction_error_for_the_downloaded_file()
            {
                Error.ErrorRecord.FullyQualifiedErrorId.Should().StartWith("InstallChocolateyZipPackageCommandError.Unknown,");
                Error.ErrorRecord.TargetObject.Should().Be(Path.Combine(PackageTempFolder, "archive.zip"));
            }

            [Fact]
            public void Should_not_return_the_unzip_location()
            {
                Output.Should().BeEmpty();
            }
        }

        public class When_uninstalling_after_installing : InstallSpecsBase
        {
            public override void Because()
            {
                Run(
                    powerShell => powerShell
                        .AddCommand("Install-ChocolateyZipPackage")
                        .AddParameter("PackageName", PackageName)
                        .AddParameter("Url", ArchivePath)
                        .AddParameter("UnzipLocation", Destination),
                    powerShell => powerShell
                        .AddCommand("Uninstall-ChocolateyZipPackage")
                        .AddParameter("PackageName", PackageName)
                        .AddParameter("ZipFileName", "archive.zip"));
            }

            [Fact]
            public void Should_return_the_unzip_location_and_the_extraction_log()
            {
                Error.Should().BeNull();
                Output.Should().Equal(Destination, Path.Combine(PackageFolder, "archive.zip.txt"));
            }

            [Fact]
            public void Should_remove_the_extracted_files()
            {
                File.Exists(Extracted("tools/app.exe")).Should().BeFalse();
                File.Exists(Extracted("tools/readme.txt")).Should().BeFalse();
                File.Exists(Extracted("other/data.txt")).Should().BeFalse();
            }
        }

        public abstract class UninstallSpecsBase : ZipPackageCommandSpecsBase
        {
            protected string LogPath;

            public override void Context()
            {
                base.Context();
                LogPath = Path.Combine(PackageFolder, "archive.zip.txt");
            }

            protected void WriteLog(string path, params string[] lines)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllLines(path, lines, Encoding.UTF8);
            }

            protected void Uninstall(System.Management.Automation.PowerShell powerShell)
            {
                powerShell
                    .AddCommand("Uninstall-ChocolateyZipPackage")
                    .AddParameter("PackageName", PackageName)
                    .AddParameter("ZipFileName", "archive.zip");
            }
        }

        public class When_uninstalling_with_an_extraction_log : UninstallSpecsBase
        {
            private string _file;
            private string _folder;
            private string _readOnlyFile;
            private string _bracketFile;
            private string _bracketPatternMatch;
            private string _afterMissingFile;
            private string _unlistedFile;

            public override void Context()
            {
                base.Context();

                _file = CreateFile(@"dest\a.txt");
                _folder = Path.GetDirectoryName(CreateFile(@"dest\sub\nested\n.txt"));
                _folder = Path.GetDirectoryName(_folder);
                _readOnlyFile = CreateFile(@"dest\readonly.txt");
                File.SetAttributes(_readOnlyFile, FileAttributes.ReadOnly | FileAttributes.Hidden);
                _bracketFile = CreateFile(@"dest\b[1].txt");
                _bracketPatternMatch = CreateFile(@"dest\b1.txt");
                _afterMissingFile = CreateFile(@"dest\after.txt");
                _unlistedFile = CreateFile(@"dest\keep.txt");

                WriteLog(
                    LogPath,
                    _file,
                    _folder,
                    string.Empty,
                    "   ",
                    Path.Combine(Destination, "missing.txt"),
                    _readOnlyFile,
                    _bracketFile,
                    _afterMissingFile);
            }

            public override void Because()
            {
                Run(Uninstall);
            }

            [Fact]
            public void Should_not_fail()
            {
                Error.Should().BeNull();
                Errors.Should().BeEmpty();
            }

            [Fact]
            public void Should_return_the_path_of_the_extraction_log()
            {
                Output.Should().Equal(LogPath);
            }

            [Fact]
            public void Should_remove_the_listed_files()
            {
                File.Exists(_file).Should().BeFalse();
            }

            [Fact]
            public void Should_remove_a_listed_folder_with_its_contents()
            {
                Directory.Exists(_folder).Should().BeFalse();
            }

            [Fact]
            public void Should_remove_hidden_and_read_only_files()
            {
                File.Exists(_readOnlyFile).Should().BeFalse();
            }

            [Fact]
            public void Should_carry_on_after_a_file_that_does_not_exist()
            {
                File.Exists(_afterMissingFile).Should().BeFalse();
            }

            [Fact]
            public void Should_take_brackets_in_a_path_literally()
            {
                File.Exists(_bracketFile).Should().BeFalse();
                File.Exists(_bracketPatternMatch).Should().BeTrue();
            }

            [Fact]
            public void Should_keep_files_that_are_not_listed()
            {
                File.Exists(_unlistedFile).Should().BeTrue();
            }

            [Fact]
            public void Should_keep_the_extraction_log()
            {
                File.Exists(LogPath).Should().BeTrue();
            }
        }

        public class When_uninstalling_with_logs_under_both_names : UninstallSpecsBase
        {
            private string _installLogPath;
            private string _firstFile;
            private string _secondFile;

            public override void Context()
            {
                base.Context();

                _installLogPath = Path.Combine(PackageFolder, "archive.zipInstall.txt");
                _firstFile = CreateFile(@"dest\first.txt");
                _secondFile = CreateFile(@"dest\second.txt");

                WriteLog(_installLogPath, _firstFile);
                WriteLog(LogPath, _secondFile);
            }

            public override void Because()
            {
                Run(Uninstall);
            }

            [Fact]
            public void Should_use_the_install_log()
            {
                Output.Should().Equal(_installLogPath);
                File.Exists(_firstFile).Should().BeFalse();
            }

            [Fact]
            public void Should_not_use_the_other_log()
            {
                File.Exists(_secondFile).Should().BeTrue();
            }
        }

        public class When_uninstalling_without_an_extraction_log : UninstallSpecsBase
        {
            public override void Because()
            {
                Run(Uninstall);
            }

            [Fact]
            public void Should_not_fail()
            {
                Error.Should().BeNull();
                Errors.Should().BeEmpty();
            }

            [Fact]
            public void Should_not_return_anything()
            {
                Output.Should().BeEmpty();
            }
        }

        public class When_uninstalling_without_a_package_folder : UninstallSpecsBase
        {
            public override void Context()
            {
                base.Context();
                Environment.SetEnvironmentVariable(PackageVariables.ChocolateyPackageFolder, null);
            }

            public override void Because()
            {
                Run(Uninstall);
            }

            [Fact]
            public void Should_write_a_non_terminating_error()
            {
                Error.Should().BeNull();
                Errors.Should().ContainSingle();
                Errors[0].FullyQualifiedErrorId.Should().StartWith("UninstallChocolateyZipPackageCommandError.PackageFolderNotSet,");
                Errors[0].Exception.Message.Should().Be("Cannot find the extraction log for 'archive.zip', because the chocolateyPackageFolder environment variable is not set.");
            }

            [Fact]
            public void Should_not_return_anything()
            {
                Output.Should().BeEmpty();
            }
        }

        public class When_uninstalling_with_what_if : UninstallSpecsBase
        {
            private string _file;

            public override void Context()
            {
                base.Context();

                _file = CreateFile(@"dest\a.txt");
                WriteLog(LogPath, _file);
            }

            public override void Because()
            {
                Run(powerShell =>
                {
                    Uninstall(powerShell);
                    powerShell.AddParameter("WhatIf");
                });
            }

            [Fact]
            public void Should_return_the_path_of_the_extraction_log()
            {
                Error.Should().BeNull();
                Output.Should().Equal(LogPath);
            }

            [Fact]
            public void Should_not_remove_the_listed_files()
            {
                File.Exists(_file).Should().BeTrue();
            }
        }

        public class When_uninstalling_with_relative_paths_in_the_log : UninstallSpecsBase
        {
            private string _file;
            private string _processDirectoryFile;
            private string _originalDirectory;

            public override void Context()
            {
                base.Context();

                _file = CreateFile(@"dest\relative.txt");
                _processDirectoryFile = CreateFile(@"process\relative.txt");
                WriteLog(LogPath, "relative.txt");

                _originalDirectory = Environment.CurrentDirectory;
                Environment.CurrentDirectory = Path.GetDirectoryName(_processDirectoryFile);
            }

            public override void Because()
            {
                try
                {
                    Run(
                        powerShell => powerShell.AddCommand("Set-Location").AddParameter("LiteralPath", Destination),
                        Uninstall);
                }
                finally
                {
                    Environment.CurrentDirectory = _originalDirectory;
                }
            }

            [Fact]
            public void Should_remove_the_file_relative_to_the_powershell_location()
            {
                Error.Should().BeNull();
                File.Exists(_file).Should().BeFalse();
            }

            [Fact]
            public void Should_not_remove_the_file_relative_to_the_process_directory()
            {
                File.Exists(_processDirectoryFile).Should().BeTrue();
            }
        }

        public class When_uninstalling_a_file_that_is_in_use : UninstallSpecsBase
        {
            private string _lockedFile;
            private string _afterLockedFile;

            public override void Context()
            {
                base.Context();

                _lockedFile = CreateFile(@"dest\locked.txt");
                _afterLockedFile = CreateFile(@"dest\after.txt");
                WriteLog(LogPath, _lockedFile, _afterLockedFile);
            }

            public override void Because()
            {
                using (new FileStream(_lockedFile, FileMode.Open, FileAccess.Read, FileShare.None))
                {
                    Run(Uninstall);
                }
            }

            [Fact]
            [NUnit.Framework.Platform("Win")]
            public void Should_skip_the_file_without_an_error()
            {
                Error.Should().BeNull();
                Errors.Should().BeEmpty();
                File.Exists(_lockedFile).Should().BeTrue();
            }

            [Fact]
            public void Should_remove_the_remaining_files()
            {
                File.Exists(_afterLockedFile).Should().BeFalse();
            }
        }
    }

    // ReSharper restore InconsistentNaming
}
