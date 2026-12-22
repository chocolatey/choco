Describe 'Remove-ChocolateyShim helper function tests' -Tags RemoveChocolateyShim, Cmdlets {
    BeforeAll {
        Initialize-ChocolateyTestInstall

        $testLocation = Get-ChocolateyTestLocation
        Import-Module "$testLocation\helpers\chocolateyInstaller.psm1"

        $binLocation = Join-Path $testLocation 'bin'
    }

    AfterAll {
        Remove-Module "chocolateyInstaller" -Force
    }

    Context 'Unit tests' -Tags WhatIf {
        BeforeAll {
            $Preamble = [scriptblock]::Create("Import-Module '$testLocation\helpers\chocolateyInstaller.psm1' -Global")
            $Name = 'shim-whatif'
            $files = @("$Name.bat", $Name, "$Name.exe") | ForEach-Object { Join-Path $binLocation $_ }
            $files | ForEach-Object { Set-Content -Path $_ -Value 'test' }
        }

        AfterAll {
            $files | Where-Object { Test-Path $_ } | Remove-Item -Force
        }

        It 'Asks to remove each file' {
            $Command = [scriptblock]::Create("Remove-ChocolateyShim -Name '$Name' -WhatIf")

            $results = Get-WhatIfResult -Preamble $Preamble -Command $Command
            $results.WhatIf | Should -HaveCount 3 -Because $results.Output
            $results.WhatIf[0] | Should -BeExactly "What if: Performing the operation ""Remove batch file"" on target ""$($files[0])""." -Because $results.Output
            $results.WhatIf[1] | Should -BeExactly "What if: Performing the operation ""Remove bash file"" on target ""$($files[1])""." -Because $results.Output
            $results.WhatIf[2] | Should -BeExactly "What if: Performing the operation ""Remove shim"" on target ""$($files[2])""." -Because $results.Output
        }

        It 'Does not remove the files' {
            $files | Should -Exist
        }
    }

    Context 'Removing a shim and batch redirect files' {
        BeforeAll {
            $Name = 'shim-remove'
            $files = @("$Name.bat", $Name, "$Name.exe") | ForEach-Object { Join-Path $binLocation $_ }
            $files | ForEach-Object { Set-Content -Path $_ -Value 'test' }

            Remove-ChocolateyShim -Name $Name
        }

        It 'Removes the <Kind>' -ForEach @(
            @{ Kind = 'batch file'; Extension = '.bat' }
            @{ Kind = 'bash file'; Extension = '' }
            @{ Kind = 'shim'; Extension = '.exe' }
        ) {
            Join-Path $binLocation "$Name$Extension" | Should -Not -Exist
        }
    }

    Context 'Removing a shim whose batch redirect file is locked' {
        BeforeAll {
            $Name = 'shim-locked'
            $files = @("$Name.bat", $Name, "$Name.exe") | ForEach-Object { Join-Path $binLocation $_ }
            $files | ForEach-Object { Set-Content -Path $_ -Value 'test' }
            $lockedFile = [System.IO.File]::Open($files[0], 'Open', 'Read', 'None')
        }

        AfterAll {
            $lockedFile.Dispose()
            $files | Where-Object { Test-Path $_ } | Remove-Item -Force
        }

        It 'Does not stop a script that sets $ErrorActionPreference to Stop' {
            { $ErrorActionPreference = 'Stop'; Remove-ChocolateyShim -Name $Name } | Should -Not -Throw
        }

        It 'Still removes the <Kind>' -ForEach @(
            @{ Kind = 'bash file'; Extension = '' }
            @{ Kind = 'shim'; Extension = '.exe' }
        ) {
            Join-Path $binLocation "$Name$Extension" | Should -Not -Exist
        }

        It 'Leaves the locked batch file' {
            $files[0] | Should -Exist
        }

        It 'Writes a warning for the batch file' {
            $Output = @(Remove-ChocolateyShim -Name $Name 3>&1)

            $Output | Should -HaveCount 1
            $Output[0] | Should -BeOfType ([System.Management.Automation.WarningRecord])
            $Output[0].Message | Should -BeLike "Cannot remove $($files[0]):*"
        }
    }

    Context 'Removing a shim that does not exist' {
        It 'Does not fail' {
            { Remove-ChocolateyShim -Name 'shim-missing' -Path 'C:\Other\Missing.exe' } | Should -Not -Throw
        }
    }

    Context 'Deprecated aliases' {
        It 'Can be called as <_>' -ForEach @('Remove-BinFile', 'Uninstall-BinFile') {
            (Get-Alias -Name $_).ResolvedCommandName | Should -Be 'Remove-ChocolateyShim'
        }

        It 'Warns that <_> is deprecated' -ForEach @('Remove-BinFile', 'Uninstall-BinFile') {
            # Calling the alias as "& $_" makes the invocation name "&", which hides the alias, so call it by name.
            $Command = [scriptblock]::Create("$_ -Name 'shim-alias'")
            $warnings = @(& $Command 3>&1 | Where-Object { $_ -is [System.Management.Automation.WarningRecord] })

            $warnings | Should -HaveCount 1
            $warnings[0].Message | Should -BeExactly "The '$_' alias is deprecated and will be removed in a future version. Use 'Remove-ChocolateyShim' to ensure compatibility with future versions of Chocolatey."
        }
    }
}
