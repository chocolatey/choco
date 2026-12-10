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
using Chocolatey.PowerShell.Helpers;
using FluentAssertions;

namespace Chocolatey.PowerShell.Tests.Helpers
{
    // ReSharper disable InconsistentNaming

    public class ElevationSpecs
    {
        public class When_asserting_elevation_in_an_elevated_process : TinySpec
        {
            private Exception _error;

            public override void Context()
            {
            }

            public override void Because()
            {
                _error = Record(() => Elevation.AssertWith(() => true));
            }

            [Fact]
            public void Should_not_throw()
            {
                _error.Should().BeNull();
            }
        }

        public class When_asserting_elevation_in_a_process_that_is_not_elevated : TinySpec
        {
            private Exception _error;

            public override void Context()
            {
            }

            public override void Because()
            {
                _error = Record(() => Elevation.AssertWith(() => false));
            }

            [Fact]
            public void Should_throw_an_unauthorized_access_exception()
            {
                _error.Should().BeOfType<UnauthorizedAccessException>();
            }

            [Fact]
            public void Should_say_that_administrative_rights_are_required()
            {
                _error.Message.Should().Be(Elevation.NotElevatedMessage);
            }
        }

        private static Exception Record(Action action)
        {
            try
            {
                action();
                return null;
            }
            catch (Exception error)
            {
                return error;
            }
        }
    }

    // ReSharper restore InconsistentNaming
}
