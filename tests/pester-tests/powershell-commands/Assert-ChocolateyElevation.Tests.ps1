Describe 'Assert-ChocolateyElevation helper function tests' -Tags Cmdlets, AssertChocolateyElevation {
    BeforeDiscovery {
        # Set during discovery, as the -Skip values of the contexts are read then.
        $isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
    }

    BeforeAll {
        Initialize-ChocolateyTestInstall

        $testLocation = Get-ChocolateyTestLocation
        $modulePath = "$testLocation\helpers\chocolateyInstaller.psm1"
        Import-Module $modulePath
    }

    Context 'Command' {
        It 'Is a cmdlet' {
            (Get-Command Assert-ChocolateyElevation).CommandType | Should -Be 'Cmdlet'
        }
    }

    Context 'Asserting elevation as an administrator' -Skip:(-not $isAdmin) {
        It 'Does not throw' {
            { Assert-ChocolateyElevation } | Should -Not -Throw
        }

        It 'Returns nothing' {
            Assert-ChocolateyElevation | Should -BeNullOrEmpty
        }
    }

    Context 'Asserting elevation without administrative rights' -Skip:$isAdmin {
        BeforeAll {
            $caught = $null
            try {
                Assert-ChocolateyElevation
            }
            catch {
                $caught = $_
            }
        }

        It 'Throws a terminating error' {
            $caught | Should -Not -BeNullOrEmpty
            $caught.Exception | Should -BeOfType [System.UnauthorizedAccessException]
        }

        It 'Says that administrative rights are required' {
            $caught.Exception.Message | Should -BeExactly 'This operation requires administrative rights, but the current process is not elevated. Please run it again from an elevated session.'
        }

        It 'Uses the error id for a process that is not elevated' {
            $caught.FullyQualifiedErrorId | Should -Match '^AssertChocolateyElevationCommandError\.NotElevated,'
        }

        It 'Reports it as a permission error' {
            $caught.CategoryInfo.Category | Should -Be 'PermissionDenied'
        }
    }
}
