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
using System.Text.RegularExpressions;
using chocolatey.resources;
using FluentAssertions;

namespace chocolatey.tests.infrastructure.app.services
{
    public class ChocolateyInstallerModuleSpecs
    {
        public class When_listing_the_helper_scripts_to_load : TinySpec
        {
            private const string HelperFunctionsResourcePrefix = "chocolatey.resources.helpers.functions.";

            private List<string> _listedFiles;
            private List<string> _embeddedFiles;

            public override void Context()
            {
            }

            public override void Because()
            {
                var assembly = typeof(ChocolateyResourcesAssembly).Assembly;

                string module;
                using (var reader = new StreamReader(assembly.GetManifestResourceStream("chocolatey.resources.helpers.chocolateyInstaller.psm1")))
                {
                    module = reader.ReadToEnd();
                }

                var list = Regex.Match(module, @"\$helperFunctionFiles = @\((?<files>[^)]*)\)").Groups["files"].Value;
                _listedFiles = Regex.Matches(list, "'(?<file>[^']+)'")
                    .Cast<Match>()
                    .Select(match => match.Groups["file"].Value)
                    .ToList();

                _embeddedFiles = assembly.GetManifestResourceNames()
                    .Where(name => name.StartsWith(HelperFunctionsResourcePrefix, StringComparison.Ordinal) && name.EndsWith(".ps1", StringComparison.Ordinal))
                    .Select(name => name.Substring(HelperFunctionsResourcePrefix.Length))
                    .ToList();
            }

            [Fact]
            public void Should_find_the_list_in_the_module()
            {
                _listedFiles.Should().NotBeEmpty();
            }

            [Fact]
            public void Should_list_every_helper_script_that_ships()
            {
                _listedFiles.Should().BeEquivalentTo(_embeddedFiles);
            }
        }
    }
}
