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
using Chocolatey.PowerShell.Helpers;
using FluentAssertions;

namespace Chocolatey.PowerShell.Tests.Helpers
{
    // ReSharper disable InconsistentNaming

    public class ScriptHelperSpecs
    {
        public class When_naming_the_batch_file : TinySpec
        {
            public override void Context()
            {
            }

            public override void Because()
            {
            }

            [InlineData(@"C:\Tools\scripts\Install-WindowsImage.ps1", @"C:\ProgramData\chocolatey\bin\Install-WindowsImage.bat")]
            [InlineData(@"C:\Tools\scripts\my.command.ps1", @"C:\ProgramData\chocolatey\bin\my.command.bat")]
            [InlineData(@"C:\Tools\scripts\NoExtension", @"C:\ProgramData\chocolatey\bin\NoExtension.bat")]
            [InlineData(@"C:\Tools\my scripts\With Space.ps1", @"C:\ProgramData\chocolatey\bin\With Space.bat")]
            public void Should_name_it_after_the_script(string scriptPath, string expected)
            {
                ScriptHelper.GetBatchFilePath(@"C:\ProgramData\chocolatey\bin", scriptPath).Should().Be(expected);
            }
        }

        public class When_writing_the_batch_file_content : TinySpec
        {
            public override void Context()
            {
            }

            public override void Because()
            {
            }

            [InlineData(@"C:\Tools\scripts\Install-WindowsImage.ps1", @"C:\Tools\scripts\Install-WindowsImage.ps1")]
            [InlineData(@"C:\Tools\it's here\Command.ps1", @"C:\Tools\it''s here\Command.ps1")]
            [InlineData("C:\\Tools\\it\u2019s here\\Command.ps1", @"C:\Tools\it?s here\Command.ps1")]
            [InlineData("C:\\Users\\J\u00fcrgen\\Command.ps1", @"C:\Users\J?rgen\Command.ps1")]
            [InlineData(@"C:\Tools\100%\Command.ps1", @"C:\Tools\100%%\Command.ps1")]
            [InlineData(@"C:\Tools\%PATH%\Command.ps1", @"C:\Tools\%%PATH%%\Command.ps1")]
            [InlineData(@"C:\Tools\'50%'\Command.ps1", @"C:\Tools\''50%%''\Command.ps1")]
            [InlineData(@"C:\Tools\$HOME & `more`\Command.ps1", @"C:\Tools\$HOME & `more`\Command.ps1")]
            public void Should_run_the_script_with_the_arguments_given_to_the_batch_file(string scriptPath, string expectedPath)
            {
                ScriptHelper.GetBatchFileContent(scriptPath).Should().Be(
                    "@echo off\r\n"
                    + $"powershell -NoProfile -ExecutionPolicy unrestricted -Command \"& '{expectedPath}'  %*\"\r\n");
            }
        }

        public class When_checking_for_an_install_directory_override : TinySpec
        {
            public override void Context()
            {
            }

            public override void Because()
            {
            }

            [InlineData("my-package", "my-package", true)]
            [InlineData("my-package", "My-Package", true)]
            [InlineData("my-package", "other-package", false)]
            [InlineData("my-package", null, false)]
            [InlineData("my-package", "", false)]
            [InlineData(null, null, false)]
            [InlineData("", "", false)]
            public void Should_only_match_the_package_being_installed(string packageName, string installDirectoryPackage, bool expected)
            {
                ScriptHelper.IsInstallDirectoryOverridden(packageName, installDirectoryPackage).Should().Be(expected);
            }
        }
    }

    // ReSharper restore InconsistentNaming
}
