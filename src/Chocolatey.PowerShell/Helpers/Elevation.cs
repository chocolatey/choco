// Copyright © 2017 - 2025 Chocolatey Software, Inc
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

namespace Chocolatey.PowerShell.Helpers
{
    /// <summary>
    /// Helpers for asserting elevation of the current process.
    /// </summary>
    public static class Elevation
    {
        // Settable for testing purposes only, so specs can take the fallback path on an elevated runner.
        internal static Func<bool> IsElevated { get; set; } = ProcessInformation.IsElevated;

        /// <summary>
        /// The message for the exception thrown when the process is not elevated.
        /// </summary>
        public const string NotElevatedMessage = "This operation requires administrative rights, but the current process is not elevated. Please run it again from an elevated session.";

        /// <summary>
        /// Asserts that the current process has administrative rights.
        /// </summary>
        /// <exception cref="UnauthorizedAccessException">Thrown if the current process is not elevated.</exception>
        public static void Assert()
        {
            AssertWith(IsElevated);
        }

        /// <summary>
        /// Asserts that the current process has administrative rights.
        /// </summary>
        /// <remarks>This overload exists for unit testing purposes; prefer calling <see cref="Assert()"/>.</remarks>
        /// <param name="isElevated">Gets whether the current process is elevated.</param>
        /// <exception cref="UnauthorizedAccessException">Thrown if <paramref name="isElevated"/> returns <c>false</c>.</exception>
        internal static void AssertWith(Func<bool> isElevated)
        {
            if (!isElevated())
            {
                throw new UnauthorizedAccessException(NotElevatedMessage);
            }
        }
    }
}
