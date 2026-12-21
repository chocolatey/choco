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

namespace Chocolatey.PowerShell.Helpers
{
    /// <summary>
    /// The shortcut that <see cref="ShortcutHelper"/> creates.
    /// </summary>
    public class ShortcutOptions
    {
        /// <summary>
        /// The path of the shortcut file. A relative path is resolved against the PowerShell location.
        /// </summary>
        public string ShortcutFilePath { get; set; }

        /// <summary>
        /// The file, folder, or address the shortcut opens. Stored as given.
        /// </summary>
        public string TargetPath { get; set; }

        /// <summary>
        /// The folder the target starts in. Stored as given; created when it does not exist, unless it
        /// contains an environment variable such as <c>%AppData%</c>. A relative path is created against the
        /// PowerShell location.
        /// </summary>
        public string WorkingDirectory { get; set; }

        /// <summary>
        /// The arguments passed to the target.
        /// </summary>
        public string Arguments { get; set; }

        /// <summary>
        /// The icon for the shortcut. Left unchanged when empty.
        /// </summary>
        public string IconLocation { get; set; }

        /// <summary>
        /// The shortcut's comment. Left unchanged when empty.
        /// </summary>
        public string Description { get; set; }

        /// <summary>
        /// How the target's window opens. Left unchanged when <c>0</c>.
        /// </summary>
        public int WindowStyle { get; set; }

        /// <summary>
        /// Whether to turn on "Run as administrator" for the shortcut.
        /// </summary>
        public bool RunAsAdministrator { get; set; }

        /// <summary>
        /// Whether to pin the shortcut to the taskbar.
        /// </summary>
        public bool PinToTaskbar { get; set; }
    }
}
