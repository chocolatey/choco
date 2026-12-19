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
using Chocolatey.PowerShell.Shared;
using System;
using System.Management.Automation;

namespace Chocolatey.PowerShell.Commands
{
    [Cmdlet(VerbsCommon.Get, "OSArchitectureWidth")]
    [Obsolete("This command is no longer supported and will be removed in Chocolatey CLI v3.0.")]
    public class GetOsArchitectureWidthCommand : ChocolateyCmdlet
    {
        [Parameter(Position = 0)]
        [Alias("Compare")]
        public object CompareTo { get; set; }

        protected override void End()
        {
            if (string.IsNullOrEmpty(PSHelper.ConvertTo<string>(CompareTo)))
            {
                WriteObject(ArchitectureWidth.Get());
            }
            else
            {
                WriteObject(ArchitectureWidth.Matches(CompareTo));
            }
        }
    }
}