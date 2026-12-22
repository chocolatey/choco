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
using System.IO;
using System.Management.Automation;
using Chocolatey.PowerShell.Helpers;
using FluentAssertions;

namespace Chocolatey.PowerShell.Tests.Helpers
{
    // ReSharper disable InconsistentNaming

    public class ExtractArchiveHelperSpecs
    {
        public class When_getting_the_error_record_for_an_extraction_failure : TinySpec
        {
            private const string Target = @"C:\temp\archive.zip";

            public override void Context()
            {
            }

            public override void Because()
            {
            }

            [InlineData("FileNotFound", "Command.FileNotFound", ErrorCategory.ObjectNotFound, true)]
            [InlineData("InvalidOperation", "Command.ApplicationMissing", ErrorCategory.InvalidOperation, false)]
            [InlineData("NotSupported", "Command.UnsupportedArchitecture", ErrorCategory.NotImplemented, true)]
            [InlineData("SevenZip", "Command.ExtractionFailed", ErrorCategory.InvalidResult, true)]
            [InlineData("InvalidData", "Command.Unknown", ErrorCategory.NotSpecified, true)]
            public void Should_map_the_exception(string exceptionKind, string errorId, ErrorCategory category, bool hasTarget)
            {
                var error = CreateException(exceptionKind);

                var record = ExtractArchiveHelper.GetErrorRecord(error, "Command", Target);

                record.Exception.Should().BeSameAs(error);
                record.FullyQualifiedErrorId.Should().Be(errorId);
                record.CategoryInfo.Category.Should().Be(category);
                record.TargetObject.Should().Be(hasTarget ? Target : null);
            }

            private static Exception CreateException(string exceptionKind)
            {
                switch (exceptionKind)
                {
                    case "FileNotFound":
                        return new FileNotFoundException("missing", Target);
                    case "InvalidOperation":
                        return new InvalidOperationException("Could not locate the 7z.exe executable.");
                    case "NotSupported":
                        return new NotSupportedException("32-bit archive is not supported for package");
                    case "SevenZip":
                        return new SevenZipException("failed");
                    default:
                        return new InvalidDataException("not an archive");
                }
            }
        }
    }

    // ReSharper restore InconsistentNaming
}
