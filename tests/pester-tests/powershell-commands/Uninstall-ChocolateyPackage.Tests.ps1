Describe 'Uninstall-ChocolateyPackage helper function tests' -Tags Cmdlets, UninstallChocolateyPackage {
    BeforeDiscovery {
        # Set during discovery, as the -Skip values of the contexts are read then.
        $isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
    }

    BeforeAll {
        Initialize-ChocolateyTestInstall

        $testLocation = Get-ChocolateyTestLocation
        $modulePath = "$testLocation\helpers\chocolateyInstaller.psm1"
        Import-Module $modulePath

        # cmd.exe stands in for an uninstaller, so the arguments decide the exit code.
        $cmd = "$env:SystemRoot\System32\cmd.exe"
    }

    Context 'Command' {
        It 'Is a cmdlet' {
            (Get-Command Uninstall-ChocolateyPackage).CommandType | Should -Be 'Cmdlet'
        }
    }

    Context 'Running an exe uninstaller' -Skip:(-not $isAdmin) {
        BeforeAll {
            $result = Invoke-TestPowerShell -ModulePath $modulePath -DebugOutput -Command @"
Uninstall-ChocolateyPackage -PackageName 'example' -FileType 'exe' -SilentArgs '/c exit 0' -File '$cmd'
"@
        }

        It 'Reports the uninstallation' {
            $result.Output | Should -Contain 'Uninstalling example...'
            $result.Output | Should -Contain 'example has been uninstalled.'
        }

        It 'Runs the uninstaller with the silent arguments followed by a space' {
            $result.Output | Should -Contain "DEBUG: Running [`"$cmd`" /c exit 0 ]. This may take a while, depending on the statements."
        }
    }

    Context 'Running an uninstaller with arguments that override the package arguments' -Skip:(-not $isAdmin) {
        BeforeAll {
            $result = Invoke-TestPowerShell -ModulePath $modulePath -DebugOutput -Command @"
`$env:chocolateyInstallArguments = '/c exit 0'
`$env:chocolateyInstallOverride = 'true'
Uninstall-ChocolateyPackage -PackageName 'example' -FileType 'exe' -SilentArgs '/c exit 5' -File '$cmd'
"@
        }

        It 'Says that the arguments are replaced' {
            $result.Output | Should -Contain "Overriding package arguments with '/c exit 0'"
        }

        It 'Runs the uninstaller with only the arguments given to Chocolatey' {
            $result.Output | Should -Contain "DEBUG: Running [`"$cmd`" /c exit 0]. This may take a while, depending on the statements."
            $result.Output | Should -Contain 'example has been uninstalled.'
        }
    }

    Context 'Running an uninstaller of an unrecognized type' -Skip:(-not $isAdmin) {
        BeforeAll {
            $result = Invoke-TestPowerShell -ModulePath $modulePath -Command @"
Uninstall-ChocolateyPackage -PackageName 'example' -FileType 'msu' -SilentArgs '/c exit 0' -File '$cmd'
"@
        }

        It 'Warns and runs it as an exe' {
            $result.Output | Should -Contain "WARNING: FileType 'msu' is unrecognized, using 'exe' instead."
            $result.Output | Should -Contain 'example has been uninstalled.'
        }
    }

    Context 'Running an uninstaller without administrative rights' -Skip:$isAdmin {
        BeforeAll {
            $caught = $null
            try {
                Uninstall-ChocolateyPackage -PackageName 'example' -FileType 'exe' -SilentArgs '/c exit 0' -File $cmd
            }
            catch {
                $caught = $_
            }
        }

        It 'Uses the error id for a process that is not elevated' {
            $caught.FullyQualifiedErrorId | Should -Match '^UninstallChocolateyPackageCommandError\.NotElevated,'
        }
    }
}
