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

using Chocolatey.PowerShell.Helpers;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Management.Automation;
using System.Text;
using System.Threading;

namespace Chocolatey.PowerShell.Shared
{
    /// <summary>
    /// Base class for all Chocolatey cmdlets.
    /// Contains a number of helpers and common code that is used by all cmdlets.
    /// </summary>
    public abstract class ChocolateyCmdlet : PSCmdlet
    {
        // Place deprecated command names and their corresponding replacement in this dictionary to have those commands
        // warn users about the deprecation when they are called by those names.
        private readonly Dictionary<string, string> _deprecatedCommandNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            // Use the following format to provide a deprecation notice. If the new command name is an empty string,
            // the warning will inform the user it is to be removed instead of renamed.
            //
            // { "Deprecated-CommandName", "New-CommandName" },
            { "Add-BinFile", "New-ChocolateyShim" },
            { "Generate-BinFile", "New-ChocolateyShim" },
            { "Install-BinFile", "New-ChocolateyShim" },
            { "Remove-BinFile", "Remove-ChocolateyShim" },
            { "Uninstall-BinFile", "Remove-ChocolateyShim" },
            { "Start-ChocolateyProcessAsAdmin", "Start-ChocolateyProcess" },
            { "Install-ChocolateyInstallPackage", "Start-ChocolateyInstaller" },
        };

        // Place any extra guidance for a deprecated command name in this dictionary to have it added to the end of the
        // deprecation warning for that name.
        private readonly Dictionary<string, string> _deprecatedCommandNotes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "Start-ChocolateyProcessAsAdmin", "To check for administrative rights, use 'Assert-ChocolateyElevation' instead of 'Start-ChocolateyProcess'." },
        };

        // These members are used to coordinate use of StopProcessing()
        private readonly object _lock = new object();
        private readonly CancellationTokenSource _pipelineStopTokenSource = new CancellationTokenSource();

        /// <summary>
        /// A cancellation token that will be triggered when <see cref="StopProcessing" /> is called.
        /// Use this cancellation token for any .NET methods called that accept a cancellation token,
        /// and prefer overloads that accept a cancellation token.
        /// This will allow <c>Ctrl+C</c> / <see cref="Cmdlet.StopProcessing" /> to be handled appropriately by commands.
        /// </summary>
        protected CancellationToken PipelineStopToken
        {
            get
            {
                return _pipelineStopTokenSource.Token;
            }
        }

        /// <summary>
        /// Convenience accessor for <see cref="InvocationInfo.BoundParameters" />, the bound parameters for the
        /// cmdlet call.
        /// </summary>
        protected Dictionary<string, object> BoundParameters
        {
            get
            {
                return MyInvocation.BoundParameters;
            }
        }

        /// <summary>
        /// The canonical error ID for the command to assist with traceability.
        /// For more specific error IDs where needed, use <c>"{ErrorId}.EventName"</c>.
        /// </summary>
        protected string ErrorId
        {
            get
            {
                return GetType().Name + "Error";
            }
        }

        /// <summary>
        /// Gets the directory that Chocolatey is installed in.
        /// </summary>
        protected string ChocolateyInstallLocation
        {
            get
            {
                return PSHelper.GetInstallLocation(this);
            }
        }

        /// <summary>
        /// For compatibility reasons, we always add the -IgnoredArguments parameter, so that newly added parameters
        /// won't break things too much if a package is run with an older version of Chocolatey.
        /// </summary>
        [Parameter(ValueFromRemainingArguments = true)]
        public object[] IgnoredArguments { get; set; }

        /// <summary>
        /// Sets whether the cmdlet writes its parameters and name to the debug log when it is called and
        /// when it completes its operation (after End() is called).
        /// This should remain set to true for all commands that are considered part of the public Chocolatey CLI API,
        /// unless there are concerns about potentially sensitive information making it into a log file from the parameters of the command.
        /// </summary>
        protected virtual bool Logging { get; } = true;

        private void WriteWarningForDeprecatedCommands()
        {
            if (_deprecatedCommandNames.TryGetValue(MyInvocation.InvocationName, out var replacement))
            {
                var message = string.IsNullOrEmpty(replacement)
                    ? $"The command '{MyInvocation.InvocationName}' is deprecated and will be removed in a future version."
                    : $"The '{MyInvocation.InvocationName}' alias is deprecated and will be removed in a future version. Use '{replacement}' to ensure compatibility with future versions of Chocolatey.";

                if (_deprecatedCommandNotes.TryGetValue(MyInvocation.InvocationName, out var note))
                {
                    message += " " + note;
                }

                WriteWarning(message);
            }
        }

        /// <summary>
        /// Reports that the current process is not elevated as a terminating error.
        /// </summary>
        /// <param name="error">The exception thrown when the elevation was asserted.</param>
        protected void ThrowNotElevatedError(UnauthorizedAccessException error)
        {
            ThrowTerminatingError(new ErrorRecord(
                error,
                $"{ErrorId}.NotElevated",
                ErrorCategory.PermissionDenied,
                targetObject: null));
        }

        protected sealed override void BeginProcessing()
        {
            WriteWarningForDeprecatedCommands();
            WriteCmdletCallDebugMessage();
            Begin();
        }

        /// <summary>
        /// Override this method to define the cmdlet's <c>begin {}</c> block behaviour.
        /// Note that parameters that are defined as ValueFromPipeline or ValueFromPipelineByPropertyName
        /// will not be available for the duration of this method.
        /// </summary>
        protected virtual void Begin()
        {
        }

        protected sealed override void ProcessRecord()
        {
            Process();
        }

        /// <summary>
        /// Override this method to define the cmdlet's <c>process {}</c> block behaviour.
        /// This is called once for every item the cmdlet receives to a pipeline parameter, or only once if the value is supplied directly.
        /// Parameters that are defined as ValueFromPipeline or ValueFromPipelineByPropertyName will be available during this method call.
        /// </summary>
        protected virtual void Process()
        {
        }

        protected sealed override void EndProcessing()
        {
            End();
            WriteCmdletCompletionDebugMessage();
        }

        /// <summary>
        /// Override this method to define the cmdlet's <c>end {}</c> block behaviour.
        /// Note that parameters that are defined as ValueFromPipeline or ValueFromPipelineByPropertyName
        /// may not be available or have complete data during this method call.
        /// </summary>
        protected virtual void End()
        {
        }

        protected sealed override void StopProcessing()
        {
            lock (_lock)
            {
                _pipelineStopTokenSource.Cancel();
                Stop();
            }
        }

        /// <summary>
        /// Override this method to define the cmdlet's behaviour when being asked to stop/cancel processing,
        /// such as when <c>Ctrl+C</c> is pressed at the command line, a downstream cmdlet throws a terminating
        /// error during a <c>process {}</c> block, or <c>Select-Object -First $x</c> is included after the
        /// cmdlet in a pipeline.
        /// This method will be called by <see cref="StopProcessing"/>, after an exclusive lock is obtained.
        /// </summary>
        /// <remarks>
        /// <list type="bullet">
        /// <item>
        /// <b>Do not call this method.</b> <see cref="ChocolateyCmdlet"/> calls this method as part of
        /// <see cref="Cmdlet.StopProcessing"/> handling.
        /// </item>
        /// <item>
        /// <b>This method is typically called from a background thread</b>; some operations may not work as
        /// expected, including most calls to <see cref="WriteObject(object)"/> and other streams which
        /// may throw exceptions if called from a background thread.
        /// </item>
        /// <item>
        /// The <see cref="PipelineStopToken"/> will be triggered before this method is called.
        /// This method should be overridden only if the cmdlet implementing it has its own Stop or Dispose
        /// behaviour that needs to be managed which are not dependent on the <see cref="PipelineStopToken"/>.
        /// </item>
        /// </list>
        /// </remarks>
        protected virtual void Stop()
        {
        }

        /// <summary>
        /// Write a message directly to the host console, bypassing any output streams.
        /// </summary>
        /// <param name="message">The message to be written to the host console.</param>
        protected void WriteHost(string message)
        {
            PSHelper.WriteHost(this, message);
        }

        /// <summary>
        /// Write an object to the pipeline, enumerating its contents.
        /// Use <see cref="Cmdlet.WriteObject(object, bool)"/> to disable enumerating collections.
        /// </summary>
        /// <param name="value">The value(s) to write to the output pipeline.</param>
        protected new void WriteObject(object value)
        {
            PSHelper.WriteObject(this, value);
        }

        protected void WriteCmdletCallDebugMessage()
        {
            if (!Logging)
            {
                return;
            }

            var logMessage = new StringBuilder()
                .Append("Running ")
                .Append(MyInvocation.InvocationName);

            foreach (var param in MyInvocation.BoundParameters)
            {
                var paramNameLower = param.Key.ToLower();

                if (paramNameLower == "ignoredarguments")
                {
                    continue;
                }

                var paramValue = paramNameLower == "sensitivestatements" || paramNameLower == "password"
                    ? "[REDACTED]"
                    : param.Value is IList list
                        ? string.Join(" ", list)
                        : LanguagePrimitives.ConvertTo(param.Value, typeof(string));

                logMessage.Append($" -{param.Key} '{paramValue}'");
            }

            WriteDebug(logMessage.ToString());
        }

        protected void WriteCmdletCompletionDebugMessage()
        {
            if (!Logging)
            {
                return;
            }

            WriteDebug($"Finishing '{MyInvocation.InvocationName}'");
        }
    }
}
