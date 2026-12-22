Describe 'Obsolete commands' -Tags Cmdlets, ObsoleteCommands {
    BeforeDiscovery {
        $unsupported = 'This command is no longer supported and will be removed in Chocolatey CLI v3.0.'
        $notForPackages = 'This function is not intended for use by packages and will be removed in Chocolatey CLI v3.0.'

        # Each command is run in a way that does not change anything outside the process it runs in.
        $obsoleteCommands = @(
            @{
                Name    = 'Format-FileSize'
                Message = $notForPackages
                Command = 'Format-FileSize 1024'
            }
            @{
                Name    = 'Get-EnvironmentVariable'
                Message = $unsupported
                Command = 'Get-EnvironmentVariable -Name ''TEMP'' -Scope Process'
            }
            @{
                Name    = 'Get-EnvironmentVariableNames'
                Message = $unsupported
                Command = 'Get-EnvironmentVariableNames -Scope Process'
            }
            @{
                Name    = 'Get-FtpFile'
                Message = "Use Get-ChocolateyWebFile instead. $unsupported"
                Command = @'
$source = [System.IO.Path]::GetTempFileName()
try { Get-FtpFile -Url ([System.Uri]$source).AbsoluteUri -FileName "$source.copy" -Quiet }
finally { Remove-Item -LiteralPath $source, "$source.copy" -ErrorAction SilentlyContinue }
'@
            }
            @{
                Name    = 'Get-OSArchitectureWidth'
                Message = $unsupported
                Command = 'Get-OSArchitectureWidth'
            }
            @{
                Name    = 'Get-VirusCheckValid'
                Message = $notForPackages
                Command = 'Get-VirusCheckValid'
            }
            @{
                Name    = 'Get-WebFile'
                Message = "Use Get-ChocolateyWebFile instead. $unsupported"
                # The warning is written before the command runs, so the request does not need to succeed.
                Command = 'Get-WebFile -Url ''http://localhost:1/file.zip'' -FileName (Join-Path $env:TEMP ''obsolete-test.zip'') -Quiet -ErrorAction SilentlyContinue'
            }
            @{
                Name    = 'Get-WebHeaders'
                Message = $unsupported
                Command = 'Get-WebHeaders'
            }
            @{
                Name    = 'Install-Vsix'
                Message = "Use Install-ChocolateyVsixPackage instead. $unsupported"
                # The warning is written before the command runs, so the installer does not need to exist.
                Command = 'Install-Vsix -Installer (Join-Path $env:TEMP ''obsolete-test\VSIXInstaller.exe'') -InstallFile (Join-Path $env:TEMP ''obsolete-test.vsix'') -ErrorAction SilentlyContinue'
            }
            @{
                Name    = 'Set-EnvironmentVariable'
                Message = "Use Install-/Uninstall-ChocolateyEnvironmentVariable instead. $unsupported"
                Command = 'Set-EnvironmentVariable -Name ''ChocolateyObsoleteTest'' -Value ''value'' -Scope Process -WhatIf'
            }
            @{
                Name    = 'Set-PowerShellExitCode'
                Message = $unsupported
                # The function treats 0 as no exit code, so it does not ask the host to exit.
                Command = 'Set-PowerShellExitCode 0'
            }
            @{
                Name    = 'Test-ProcessAdminRights'
                Message = "Use Assert-ChocolateyElevation instead. $unsupported"
                Command = 'Test-ProcessAdminRights'
            }
            @{
                Name    = 'Write-FunctionCallLogMessage'
                Message = $notForPackages
                Command = 'Write-FunctionCallLogMessage -Invocation $MyInvocation -Parameters @{}'
            }
        )
    }

    BeforeAll {
        Initialize-ChocolateyTestInstall

        $testLocation = Get-ChocolateyTestLocation
        $modulePath = "$testLocation\helpers\chocolateyInstaller.psm1"
        Import-Module $modulePath

        function Get-ObsoleteMessage {
            param($Command)

            $attributes = if ($Command -is [System.Management.Automation.CmdletInfo]) {
                $Command.ImplementingType.GetCustomAttributes([ObsoleteAttribute], $false)
            }
            else {
                $Command.ScriptBlock.Attributes
            }

            $attributes | Where-Object { $_ -is [ObsoleteAttribute] } | ForEach-Object { $_.Message }
        }
    }

    Context 'Which commands are obsolete' {
        BeforeAll {
            $obsolete = @{}
            Get-Command -CommandType Function, Cmdlet |
                Where-Object { $_.ModuleName -in 'chocolateyInstaller', 'Chocolatey.PowerShell' } |
                ForEach-Object {
                    $message = Get-ObsoleteMessage -Command $_
                    if ($message) {
                        $obsolete[$_.Name] = $message
                    }
                }
        }

        # Get-UACEnabled was already obsolete.
        It 'Marks only the expected commands as obsolete' -ForEach @(@{ Expected = @($obsoleteCommands.Name) + 'Get-UACEnabled' }) {
            @($obsolete.Keys | Sort-Object) | Should -Be @($Expected | Sort-Object)
        }

        It 'Gives <Name> the expected message' -ForEach $obsoleteCommands {
            $obsolete[$Name] | Should -BeExactly $Message
        }
    }

    Context 'Calling an obsolete command' {
        It 'Warns that <Name> is obsolete' -ForEach $obsoleteCommands {
            $result = Invoke-TestPowerShell -ModulePath $modulePath -Command $Command

            $result.Output | Should -Contain "WARNING: The command '$Name' is obsolete. $Message"
        }
    }
}
