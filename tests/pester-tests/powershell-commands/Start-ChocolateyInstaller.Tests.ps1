Describe 'Start-ChocolateyInstaller helper function tests' -Tags Cmdlets, StartChocolateyInstaller {
    BeforeDiscovery {
        # Set during discovery, as the -Skip values of the contexts are read then.
        $isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
    }

    BeforeAll {
        Initialize-ChocolateyTestInstall

        $testLocation = Get-ChocolateyTestLocation
        $modulePath = "$testLocation\helpers\chocolateyInstaller.psm1"
        Import-Module $modulePath

        # cmd.exe stands in for an installer, so the arguments decide the exit code.
        $cmd = "$env:SystemRoot\System32\cmd.exe"
    }

    Context 'Command' {
        It 'Is a cmdlet' {
            (Get-Command Start-ChocolateyInstaller).CommandType | Should -Be 'Cmdlet'
        }

        It 'Has the alias Install-ChocolateyInstallPackage' {
            $command = Get-Command Install-ChocolateyInstallPackage
            $command.CommandType | Should -Be 'Alias'
            $command.ResolvedCommand.Name | Should -Be 'Start-ChocolateyInstaller'
        }
    }

    Context 'Running an exe installer' -Skip:(-not $isAdmin) {
        BeforeAll {
            $result = Invoke-TestPowerShell -ModulePath $modulePath -DebugOutput -Command @"
Start-ChocolateyInstaller -PackageName 'example' -FileType 'exe' -SilentArgs '/c exit 3010' -File '$cmd' -ValidExitCodes 0, 3010
"ExitCodeVariable:`$env:ChocolateyExitCode"
"InstallerTypeVariable:`$env:ChocolateyInstallerType"
"@
        }

        It 'Reports the installation' {
            $result.Output | Should -Contain 'Installing example...'
            $result.Output | Should -Contain 'example has been installed.'
        }

        It 'Runs the installer with the silent arguments' {
            $result.Output | Should -Contain "DEBUG: Running [`"$cmd`" /c exit 3010]. This may take a while, depending on the statements."
        }

        It 'Sets the Chocolatey exit code' {
            $result.Output | Should -Contain 'ExitCodeVariable:3010'
        }

        It 'Sets the installer type' {
            $result.Output | Should -Contain 'InstallerTypeVariable:exe'
        }
    }

    Context 'Running an installer by the old name' -Skip:(-not $isAdmin) {
        BeforeAll {
            $result = Invoke-TestPowerShell -ModulePath $modulePath -Command @"
Install-ChocolateyInstallPackage -PackageName 'example' -FileType 'exe' -SilentArgs '/c exit 0' -File '$cmd'
"@
        }

        It 'Warns that Install-ChocolateyInstallPackage is deprecated' {
            $result.Output | Should -Contain "WARNING: The 'Install-ChocolateyInstallPackage' alias is deprecated and will be removed in a future version. Use 'Start-ChocolateyInstaller' to ensure compatibility with future versions of Chocolatey."
        }

        It 'Runs the installer' {
            $result.Output | Should -Contain 'example has been installed.'
        }
    }

    Context 'Running an installer that fails' -Skip:(-not $isAdmin) {
        BeforeAll {
            $result = Invoke-TestPowerShell -ModulePath $modulePath -Command @"
try {
    Start-ChocolateyInstaller -PackageName 'example' -FileType 'exe' -SilentArgs '/c exit 5' -File '$cmd'
}
catch {
    "ErrorId:`$(`$_.FullyQualifiedErrorId)"
}
"@
        }

        It 'Uses the error id for an exit code that is not valid' {
            ($result.Output -join "`n") | Should -Match 'ErrorId:StartChocolateyInstallerCommandError\.ExitCodeNotValid,'
        }

        It 'Does not report the installation' {
            $result.Output | Should -Not -Contain 'example has been installed.'
        }
    }

    Context 'Running an installer without a file' {
        It 'Throws with the error id for a missing file' {
            $caught = $null
            try {
                Start-ChocolateyInstaller -PackageName 'example' -FileType 'exe'
            }
            catch {
                $caught = $_
            }

            # Elevation is checked first, so the error depends on whether the tests are elevated.
            $caught.FullyQualifiedErrorId | Should -Match '^StartChocolateyInstallerCommandError\.(FileNotSpecified|NotElevated|ArchitectureNotSupported),'
        }
    }

    Context 'Running an installer without administrative rights' -Skip:$isAdmin {
        BeforeAll {
            $caught = $null
            try {
                Start-ChocolateyInstaller -PackageName 'example' -FileType 'exe' -SilentArgs '/c exit 0' -File $cmd
            }
            catch {
                $caught = $_
            }
        }

        It 'Uses the error id for a process that is not elevated' {
            $caught.FullyQualifiedErrorId | Should -Match '^StartChocolateyInstallerCommandError\.NotElevated,'
        }
    }
}
