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
using System.Text;
using Chocolatey.PowerShell.Helpers;
using FluentAssertions;

namespace Chocolatey.PowerShell.Tests.Helpers
{
    // ReSharper disable InconsistentNaming

    public class ProcessRunnerSpecs
    {
        private const string HelpersModulePath = @"C:\ProgramData\chocolatey\helpers\chocolateyInstaller.psm1";

        public class When_building_the_powershell_block : TinySpec
        {
            // NO_SLEEP_VALUE is replaced with the value each case expects.
            private const string ExpectedBlock = @"      $noSleep = NO_SLEEP_VALUE
      #$env:ChocolateyEnvironmentDebug='false'
      #$env:ChocolateyEnvironmentVerbose='false'
      & import-module -name 'C:\ProgramData\chocolatey\helpers\chocolateyInstaller.psm1' -Verbose:$false | Out-Null;
      try{
        $progressPreference=""SilentlyContinue""
        Write-Output 'hello'
        if(!$noSleep){start-sleep 6}
      }
      catch{
        if(!$noSleep){start-sleep 8}
        throw
      }";

            public override void Context()
            {
            }

            public override void Because()
            {
            }

            [InlineData(false, "$False")]
            [InlineData(true, "$True")]
            public void Should_run_the_statements_after_importing_the_helpers(bool noSleep, string expectedNoSleep)
            {
                ProcessRunner.GetPowerShellBlock("Write-Output 'hello'", noSleep, HelpersModulePath).Should().Be(
                    WithCrLfLineEndings(ExpectedBlock.Replace("NO_SLEEP_VALUE", expectedNoSleep)));
            }

            // The block is expected to have CRLF line endings, so the expected text is given them here rather than
            // depending on the line endings of this file.
            private static string WithCrLfLineEndings(string text)
            {
                return text.Replace("\r\n", "\n").Replace("\n", "\r\n");
            }
        }

        public class When_building_the_powershell_arguments : TinySpec
        {
            private const string Block = "Write-Output 'hello'";
            private const string Prefix = "-NoLogo -NonInteractive -NoProfile -ExecutionPolicy Bypass -InputFormat Text -OutputFormat Text -EncodedCommand ";

            private string _arguments;

            public override void Context()
            {
            }

            public override void Because()
            {
                _arguments = ProcessRunner.GetPowerShellArguments(Block);
            }

            [Fact]
            public void Should_pass_the_block_as_an_encoded_command()
            {
                _arguments.Should().StartWith(Prefix);
            }

            [Fact]
            public void Should_encode_the_block_as_utf16_base64()
            {
                var encoded = _arguments.Substring(Prefix.Length);
                Encoding.Unicode.GetString(Convert.FromBase64String(encoded)).Should().Be(Block);
            }
        }

        public class When_choosing_the_default_working_directory : TinySpec
        {
            public override void Context()
            {
            }

            public override void Because()
            {
            }

            [InlineData(@"C:\packages\example", @"C:\packages\example")]
            [InlineData(@"\\server\share\packages", @"C:\Temp")]
            [InlineData("", @"C:\Temp")]
            [InlineData(null, @"C:\Temp")]
            public void Should_use_the_current_location_unless_it_is_missing_or_a_unc_path(string location, string expected)
            {
                ProcessRunner.GetDefaultWorkingDirectory(location, @"C:\Temp").Should().Be(expected);
            }
        }

        public class When_checking_for_a_chocolatey_success_code : TinySpec
        {
            public override void Context()
            {
            }

            public override void Because()
            {
            }

            [InlineData(0, true)]
            [InlineData(1605, true)]
            [InlineData(1614, true)]
            [InlineData(1641, true)]
            [InlineData(3010, true)]
            [InlineData(1, false)]
            [InlineData(21, false)]
            [InlineData(1603, false)]
            public void Should_only_accept_the_chocolatey_success_codes(int exitCode, bool expected)
            {
                ProcessRunner.IsChocolateySuccessCode(exitCode).Should().Be(expected);
            }
        }

        public class When_explaining_an_exit_code : TinySpec
        {
            private const string Addendum = " This is most likely an issue with the 'example' package and not with Chocolatey itself. Please follow up with the package maintainer(s) directly.";

            public override void Context()
            {
            }

            public override void Because()
            {
            }

            [InlineData(2, "Setup was cancelled.")]
            [InlineData(4, "A fatal error occurred during installation process." + Addendum)]
            [InlineData(1602, "User (you) cancelled the installation.")]
            [InlineData(1618, "Another installation currently in progress. Try again later.")]
            [InlineData(1632, "Installation of this MSI is not supported on this platform. Contact package maintainer(s) if you feel this is in error or if you need an architecture that is not available with the current packaging.")]
            [InlineData(1633, "Installation of this MSI is not supported on this platform. Contact package maintainer(s) if you feel this is in error or if you need an architecture that is not available with the current packaging.")]
            [InlineData(0, "")]
            [InlineData(1, "")]
            [InlineData(3010, "")]
            [InlineData(9999, "")]
            public void Should_give_the_known_explanation(int exitCode, string expected)
            {
                ProcessRunner.GetExitCodeMessage(exitCode, "example").Should().Be(expected);
            }

            [Fact]
            public void Should_name_the_package_in_the_msi_log_suggestion()
            {
                ProcessRunner.GetExitCodeMessage(1603, "example").Should().Contain(@"'--install-arguments=""'/l*v c:\example_msi_install.log'""'");
            }
        }
    }

    // ReSharper restore InconsistentNaming
}
