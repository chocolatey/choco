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
using System.Management.Automation;
using Chocolatey.PowerShell.Helpers;
using FluentAssertions;
using Moq;

namespace Chocolatey.PowerShell.Tests.Helpers
{
    public class ShortcutHelperSpecs
    {
        /// <summary>
        /// Records every property set on it, in order, and writes a placeholder shortcut file when saved.
        /// </summary>
        public class FakeShortcut : IShellShortcut
        {
            private readonly string _path;

            public FakeShortcut(string path)
            {
                _path = path;
            }

            public List<string> Calls { get; } = new List<string>();

            public Exception SaveError { get; set; }

            public string TargetPath { set { Calls.Add($"TargetPath={value}"); } }

            public string WorkingDirectory { set { Calls.Add($"WorkingDirectory={value}"); } }

            public string Arguments { set { Calls.Add($"Arguments={value}"); } }

            public string IconLocation { set { Calls.Add($"IconLocation={value}"); } }

            public string Description { set { Calls.Add($"Description={value}"); } }

            public int WindowStyle { set { Calls.Add($"WindowStyle={value}"); } }

            public void Save()
            {
                Calls.Add("Save");

                if (SaveError != null)
                {
                    throw SaveError;
                }

                File.WriteAllBytes(_path, new byte[76]);
            }
        }

        /// <summary>
        /// Gives <see cref="ShortcutHelper"/> a temporary folder to resolve relative paths against (the
        /// PowerShell location, unless a spec moves it), file-system stand-ins for the PowerShell provider, a fake
        /// shortcut, a record of pinned paths, and a cmdlet whose ShouldProcess calls answer
        /// <see cref="ShouldProcess"/> and whose warnings and debug messages are recorded.
        /// </summary>
        public abstract class ShortcutHelperSpecsBase : TinySpec
        {
            protected string Root;
            protected string PowerShellLocation;
            protected string ExistingTarget;
            protected string ExistingIcon;
            protected Mock<ICommandRuntime> CommandRuntime;
            protected TestCmdlet Cmdlet;
            protected bool ShouldProcess = true;
            protected FakeShortcut Shortcut;
            protected string OpenedPath;
            protected List<string> Pinned = new List<string>();
            protected List<string> Warnings = new List<string>();
            protected List<string> DebugMessages = new List<string>();
            protected Exception SaveError;
            protected Exception Error;
            protected ShortcutOptions Options;

            public override void Context()
            {
                Root = Path.Combine(Path.GetTempPath(), "ChocolateyTests", Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(Root);
                PowerShellLocation = Root;
                ExistingTarget = Path.Combine(Root, "tool.exe");
                ExistingIcon = Path.Combine(Root, "tool.ico");
                File.WriteAllText(ExistingTarget, string.Empty);
                File.WriteAllText(ExistingIcon, string.Empty);

                CommandRuntime = new Mock<ICommandRuntime>();
                CommandRuntime
                    .Setup(r => r.ShouldProcess(It.IsAny<string>(), It.IsAny<string>()))
                    .Returns(() => ShouldProcess);
                CommandRuntime
                    .Setup(r => r.WriteWarning(It.IsAny<string>()))
                    .Callback<string>(message => Warnings.Add(message));
                CommandRuntime
                    .Setup(r => r.WriteDebug(It.IsAny<string>()))
                    .Callback<string>(message => DebugMessages.Add(message));
                Cmdlet = new TestCmdlet { CommandRuntime = CommandRuntime.Object };

                Options = new ShortcutOptions
                {
                    ShortcutFilePath = "tool.lnk",
                    TargetPath = ExistingTarget,
                };
            }

            public override void Because()
            {
                try
                {
                    ShortcutHelper.CreateShortcut(
                        Cmdlet,
                        Options,
                        path => Resolve(path, PowerShellLocation),
                        path =>
                        {
                            var fullPath = Resolve(path, PowerShellLocation);
                            return File.Exists(fullPath) || Directory.Exists(fullPath);
                        },
                        path => Directory.CreateDirectory(Resolve(path, PowerShellLocation)),
                        path =>
                        {
                            OpenedPath = path;
                            Shortcut = new FakeShortcut(path) { SaveError = SaveError };
                            return Shortcut;
                        },
                        path => Pinned.Add(path));
                }
                catch (Exception error)
                {
                    Error = error;
                }
            }

            public override void AfterObservations()
            {
                Directory.Delete(Root, recursive: true);
            }

            protected static string Resolve(string path, string directory)
            {
                return Path.IsPathRooted(path) ? path : Path.Combine(directory, path);
            }
        }

        public class When_paths_are_relative : ShortcutHelperSpecsBase
        {
            public override void Context()
            {
                base.Context();
                PowerShellLocation = Path.Combine(Root, "location");
                Directory.CreateDirectory(PowerShellLocation);
                File.WriteAllText(Path.Combine(PowerShellLocation, "relative.exe"), string.Empty);
                File.WriteAllText(Path.Combine(PowerShellLocation, "relative.ico"), string.Empty);

                Options.ShortcutFilePath = Path.Combine("menu", "tool.lnk");
                Options.WorkingDirectory = "work";
                Options.TargetPath = "relative.exe";
                Options.IconLocation = "relative.ico";
            }

            [Fact]
            public void Should_open_the_shortcut_in_the_powershell_location()
            {
                OpenedPath.Should().Be(Path.Combine(PowerShellLocation, "menu", "tool.lnk"));
            }

            [Fact]
            public void Should_create_the_shortcut_folder_in_the_powershell_location()
            {
                Directory.Exists(Path.Combine(PowerShellLocation, "menu")).Should().BeTrue();
            }

            [Fact]
            public void Should_create_the_working_directory_in_the_powershell_location()
            {
                Directory.Exists(Path.Combine(PowerShellLocation, "work")).Should().BeTrue();
            }

            [Fact]
            public void Should_check_the_target_and_icon_in_the_powershell_location()
            {
                Warnings.Should().BeEmpty();
            }

            [Fact]
            public void Should_store_the_relative_values_as_given()
            {
                Shortcut.Calls.Should().Contain(new[] { "TargetPath=relative.exe", "WorkingDirectory=work", "IconLocation=relative.ico" });
            }
        }

        public class When_creating_a_shortcut_with_every_option : ShortcutHelperSpecsBase
        {
            public override void Context()
            {
                base.Context();
                Options.ShortcutFilePath = Path.Combine("menu", "tool.lnk");
                Options.WorkingDirectory = "work";
                Options.Arguments = "--start";
                Options.IconLocation = ExistingIcon;
                Options.Description = "The tool";
                Options.WindowStyle = 3;
                Options.PinToTaskbar = true;
            }

            [Fact]
            public void Should_not_fail()
            {
                Error.Should().BeNull();
            }

            [Fact]
            public void Should_open_the_shortcut_at_the_resolved_path()
            {
                OpenedPath.Should().Be(Path.Combine(Root, "menu", "tool.lnk"));
            }

            [Fact]
            public void Should_set_every_property_in_order_then_save()
            {
                Shortcut.Calls.Should().Equal(
                    $"TargetPath={ExistingTarget}",
                    "WorkingDirectory=work",
                    "Arguments=--start",
                    $"IconLocation={ExistingIcon}",
                    "Description=The tool",
                    "WindowStyle=3",
                    "Save");
            }

            [Fact]
            public void Should_create_the_shortcut_folder()
            {
                Directory.Exists(Path.Combine(Root, "menu")).Should().BeTrue();
            }

            [Fact]
            public void Should_create_the_working_directory()
            {
                Directory.Exists(Path.Combine(Root, "work")).Should().BeTrue();
            }

            [Fact]
            public void Should_not_warn()
            {
                Warnings.Should().BeEmpty();
            }

            [Fact]
            public void Should_write_the_debug_messages()
            {
                DebugMessages.Should().Equal("Creating Shortcut...", "Shortcut created.");
            }

            [Fact]
            public void Should_pin_the_shortcut()
            {
                Pinned.Should().Equal(Path.Combine(Root, "menu", "tool.lnk"));
            }

            [Fact]
            public void Should_ask_to_create_the_shortcut()
            {
                CommandRuntime.Verify(r => r.ShouldProcess(Path.Combine(Root, "menu", "tool.lnk"), "Create shortcut"), Times.Once);
            }
        }

        public class When_creating_a_shortcut_with_only_the_required_options : ShortcutHelperSpecsBase
        {
            [Fact]
            public void Should_set_the_working_directory_and_arguments_to_empty_strings_and_nothing_else()
            {
                Shortcut.Calls.Should().Equal(
                    $"TargetPath={ExistingTarget}",
                    "WorkingDirectory=",
                    "Arguments=",
                    "Save");
            }

            [Fact]
            public void Should_not_pin_the_shortcut()
            {
                Pinned.Should().BeEmpty();
            }
        }

        public class When_the_target_does_not_exist : ShortcutHelperSpecsBase
        {
            public override void Context()
            {
                base.Context();
                Options.TargetPath = "missing.exe";
            }

            [Fact]
            public void Should_warn_with_the_target_as_given()
            {
                Warnings.Should().Equal("'missing.exe' does not exist. If it is not created the shortcut will not be valid.");
            }

            [Fact]
            public void Should_still_create_the_shortcut()
            {
                Shortcut.Calls.Should().Contain("Save");
            }
        }

        public class When_the_target_is_a_folder : ShortcutHelperSpecsBase
        {
            public override void Context()
            {
                base.Context();
                Options.TargetPath = Root;
            }

            [Fact]
            public void Should_not_warn()
            {
                Warnings.Should().BeEmpty();
            }
        }

        public class When_the_target_is_a_web_address : ShortcutHelperSpecsBase
        {
            public override void Context()
            {
                base.Context();
                Options.TargetPath = "https://example.com/";
            }

            [Fact]
            public void Should_not_warn()
            {
                Warnings.Should().BeEmpty();
            }

            [Fact]
            public void Should_store_the_address()
            {
                Shortcut.Calls.Should().Contain("TargetPath=https://example.com/");
            }
        }

        public class When_checking_whether_a_target_is_a_web_address : TinySpec
        {
            public override void Context()
            {
            }

            public override void Because()
            {
            }

            [InlineData("https://example.com/", true)]
            [InlineData("http://example.com/", true)]
            [InlineData("ftp://example.com/file", true)]
            [InlineData("steam://run/1", true)]
            [InlineData("irc://example.com", true)]
            [InlineData("calculator:", true)]
            [InlineData("notepad.exe", false)]
            [InlineData(@"tools\tool.exe", false)]
            [InlineData("%windir%\\notepad.exe", false)]
            [InlineData("", false)]
            [InlineData(null, false)]
            public void Should_recognize_addresses_that_are_not_files(string target, bool expected)
            {
                ShortcutHelper.IsWebAddress(target).Should().Be(expected);
            }

            [NUnit.Framework.Platform("Win")]
            [InlineData(@"C:\Windows\notepad.exe")]
            [InlineData(@"\\server\share\tool.exe")]
            [InlineData("file:///C:/Windows/notepad.exe")]
            public void Should_not_treat_a_windows_path_as_an_address(string target)
            {
                ShortcutHelper.IsWebAddress(target).Should().BeFalse();
            }
        }

        public class When_the_icon_does_not_exist : ShortcutHelperSpecsBase
        {
            public override void Context()
            {
                base.Context();
                Options.IconLocation = "missing.ico";
            }

            [Fact]
            public void Should_warn_with_the_icon_as_given()
            {
                Warnings.Should().Equal("'missing.ico' does not exist. A default icon will be used.");
            }

            [Fact]
            public void Should_still_set_the_icon()
            {
                Shortcut.Calls.Should().Contain("IconLocation=missing.ico");
            }
        }

        public class When_the_icon_has_an_index : ShortcutHelperSpecsBase
        {
            public override void Context()
            {
                base.Context();
                Options.IconLocation = ExistingIcon + ",3";
            }

            [Fact]
            public void Should_not_warn()
            {
                Warnings.Should().BeEmpty();
            }

            [Fact]
            public void Should_store_the_icon_as_given()
            {
                Shortcut.Calls.Should().Contain($"IconLocation={ExistingIcon},3");
            }
        }

        public class When_the_target_and_icon_contain_environment_variables : ShortcutHelperSpecsBase
        {
            private const string Variable = "CHOCOLATEY_SHORTCUT_SPECS_ROOT";

            public override void Context()
            {
                base.Context();
                Environment.SetEnvironmentVariable(Variable, Root);
                Options.TargetPath = $@"%{Variable}%\tool.exe";
                Options.IconLocation = $@"%{Variable}%\tool.ico,-2";
            }

            public override void AfterObservations()
            {
                Environment.SetEnvironmentVariable(Variable, null);
                base.AfterObservations();
            }

            [Fact]
            public void Should_not_warn()
            {
                Warnings.Should().BeEmpty();
            }

            [Fact]
            public void Should_store_them_as_given()
            {
                Shortcut.Calls.Should().Contain(new[] { $@"TargetPath=%{Variable}%\tool.exe", $@"IconLocation=%{Variable}%\tool.ico,-2" });
            }
        }

        public class When_getting_the_file_of_an_icon_location : TinySpec
        {
            private const string Variable = "CHOCOLATEY_SHORTCUT_SPECS_ICONS";

            public override void Context()
            {
                Environment.SetEnvironmentVariable(Variable, @"C:\icons");
            }

            public override void Because()
            {
            }

            public override void AfterObservations()
            {
                Environment.SetEnvironmentVariable(Variable, null);
            }

            [InlineData(@"C:\icons\app.ico", @"C:\icons\app.ico")]
            [InlineData(@"C:\icons\app.dll,3", @"C:\icons\app.dll")]
            [InlineData(@"C:\icons\app.dll,-201", @"C:\icons\app.dll")]
            [InlineData(@"C:\a,b\app.ico", @"C:\a,b\app.ico")]
            [InlineData(@"C:\icons\app.dll,x", @"C:\icons\app.dll,x")]
            [InlineData(@"%" + Variable + @"%\app.dll,1", @"C:\icons\app.dll")]
            [InlineData(@"%CHOCOLATEY_SHORTCUT_SPECS_UNDEFINED%\app.ico", @"%CHOCOLATEY_SHORTCUT_SPECS_UNDEFINED%\app.ico")]
            public void Should_remove_the_index_and_expand_environment_variables(string iconLocation, string expected)
            {
                ShortcutHelper.GetIconFile(iconLocation).Should().Be(expected);
            }
        }

        public class When_the_working_directory_contains_an_environment_variable : ShortcutHelperSpecsBase
        {
            public override void Context()
            {
                base.Context();
                Options.WorkingDirectory = Path.Combine("%TEMP%", "work");
            }

            [Fact]
            public void Should_not_create_it()
            {
                Directory.Exists(Path.Combine(Root, "%TEMP%")).Should().BeFalse();
            }

            [Fact]
            public void Should_store_it_as_given()
            {
                Shortcut.Calls.Should().Contain("WorkingDirectory=" + Path.Combine("%TEMP%", "work"));
            }
        }

        public class When_the_working_directory_contains_a_variable_name_with_parentheses : ShortcutHelperSpecsBase
        {
            public override void Context()
            {
                base.Context();
                Options.WorkingDirectory = Path.Combine("%ProgramFiles(x86)%", "work");
            }

            [Fact]
            public void Should_not_create_it()
            {
                Directory.Exists(Path.Combine(Root, "%ProgramFiles(x86)%")).Should().BeFalse();
            }

            [Fact]
            public void Should_store_it_as_given()
            {
                Shortcut.Calls.Should().Contain("WorkingDirectory=" + Path.Combine("%ProgramFiles(x86)%", "work"));
            }
        }

        public class When_the_shortcut_folder_is_a_file : ShortcutHelperSpecsBase
        {
            public override void Context()
            {
                base.Context();
                File.WriteAllText(Path.Combine(Root, "blocked"), string.Empty);
                Options.ShortcutFilePath = Path.Combine("blocked", "tool.lnk");
                SaveError = new IOException("Unable to save shortcut.");
            }

            [Fact]
            public void Should_not_fail()
            {
                Error.Should().BeNull();
            }

            [Fact]
            public void Should_warn_that_the_shortcut_was_not_created()
            {
                Warnings.Should().Equal("Unable to create shortcut. Error captured was Unable to save shortcut..");
            }
        }

        public class When_the_shortcut_is_a_url_file : ShortcutHelperSpecsBase
        {
            public override void Context()
            {
                base.Context();
                Options.ShortcutFilePath = Path.Combine("menu", "site.URL");
                Options.WorkingDirectory = "work";
            }

            [Fact]
            public void Should_not_fail()
            {
                Error.Should().BeNull();
            }

            [Fact]
            public void Should_warn_that_url_files_are_not_supported()
            {
                Warnings.Should().Equal($"Unable to create shortcut. '{Path.Combine(Root, "menu", "site.URL")}' is a .url file, which is not supported. Use a .lnk file instead.");
            }

            [Fact]
            public void Should_not_open_a_shortcut()
            {
                OpenedPath.Should().BeNull();
            }

            [Fact]
            public void Should_not_create_any_folders()
            {
                Directory.Exists(Path.Combine(Root, "menu")).Should().BeFalse();
                Directory.Exists(Path.Combine(Root, "work")).Should().BeFalse();
            }
        }

        public class When_saving_the_shortcut_fails : ShortcutHelperSpecsBase
        {
            public override void Context()
            {
                base.Context();
                Options.RunAsAdministrator = true;
                Options.PinToTaskbar = true;
                SaveError = new InvalidOperationException("Something broke");
            }

            [Fact]
            public void Should_not_fail()
            {
                Error.Should().BeNull();
            }

            [Fact]
            public void Should_warn_with_the_error_message()
            {
                Warnings.Should().Equal("Unable to create shortcut. Error captured was Something broke.");
            }

            [Fact]
            public void Should_not_report_the_shortcut_as_created()
            {
                DebugMessages.Should().Equal("Creating Shortcut...");
            }

            [Fact]
            public void Should_not_pin_the_shortcut()
            {
                Pinned.Should().BeEmpty();
            }
        }

        public class When_the_working_directory_cannot_be_created : ShortcutHelperSpecsBase
        {
            public override void Context()
            {
                base.Context();
                File.WriteAllText(Path.Combine(Root, "file"), string.Empty);
                Options.WorkingDirectory = Path.Combine("file", "work");
            }

            [Fact]
            public void Should_throw()
            {
                Error.Should().BeAssignableTo<IOException>();
            }

            [Fact]
            public void Should_not_open_the_shortcut()
            {
                OpenedPath.Should().BeNull();
            }
        }

        public class When_not_confirmed : ShortcutHelperSpecsBase
        {
            public override void Context()
            {
                base.Context();
                ShouldProcess = false;
                Options.ShortcutFilePath = Path.Combine("menu", "tool.lnk");
                Options.WorkingDirectory = "work";
                Options.TargetPath = "missing.exe";
            }

            [Fact]
            public void Should_still_warn_about_the_target()
            {
                Warnings.Should().Equal("'missing.exe' does not exist. If it is not created the shortcut will not be valid.");
            }

            [Fact]
            public void Should_not_open_the_shortcut()
            {
                OpenedPath.Should().BeNull();
            }

            [Fact]
            public void Should_not_create_any_folder()
            {
                Directory.Exists(Path.Combine(Root, "menu")).Should().BeFalse();
                Directory.Exists(Path.Combine(Root, "work")).Should().BeFalse();
            }
        }

        public class When_running_as_administrator : ShortcutHelperSpecsBase
        {
            public override void Context()
            {
                base.Context();
                Options.RunAsAdministrator = true;
            }

            [Fact]
            public void Should_set_the_run_as_administrator_flag()
            {
                File.ReadAllBytes(Path.Combine(Root, "tool.lnk"))[21].Should().Be(0x20);
            }

            [Fact]
            public void Should_not_change_any_other_byte()
            {
                var bytes = File.ReadAllBytes(Path.Combine(Root, "tool.lnk"));
                bytes[21] = 0;
                bytes.Should().OnlyContain(b => b == 0).And.HaveCount(76);
            }
        }

        public class When_setting_run_as_administrator_on_a_shortcut_with_other_flags : TinySpec
        {
            private string _path;

            public override void Context()
            {
                _path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".lnk");
                var bytes = new byte[76];
                bytes[21] = 0x42;
                File.WriteAllBytes(_path, bytes);
            }

            public override void Because()
            {
                ShortcutHelper.SetRunAsAdministrator(_path);
            }

            public override void AfterObservations()
            {
                File.Delete(_path);
            }

            [Fact]
            public void Should_keep_the_other_flags()
            {
                File.ReadAllBytes(_path)[21].Should().Be(0x62);
            }
        }

        public class When_setting_run_as_administrator_on_a_file_too_short_to_be_a_shortcut : TinySpec
        {
            private string _path;

            public override void Context()
            {
                _path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".lnk");
                File.WriteAllBytes(_path, new byte[21]);
            }

            public override void Because()
            {
                ShortcutHelper.SetRunAsAdministrator(_path);
            }

            public override void AfterObservations()
            {
                File.Delete(_path);
            }

            [Fact]
            public void Should_leave_it_unchanged()
            {
                File.ReadAllBytes(_path).Should().HaveCount(21).And.OnlyContain(b => b == 0);
            }
        }
    }
}
