Describe 'New-ChocolateyShim helper function tests' -Tags NewChocolateyShim, Cmdlets {
    BeforeAll {
        Initialize-ChocolateyTestInstall

        $testLocation = Get-ChocolateyTestLocation
        Import-Module "$testLocation\helpers\chocolateyInstaller.psm1"

        $binLocation = Join-Path $testLocation 'bin'
        $packageTools = Join-Path $testLocation 'lib\shim-tests\tools'
        $null = New-Item -Path $packageTools -ItemType Directory -Force
        $target = Join-Path $packageTools 'whoami.exe'
        Copy-Item -Path "$env:SystemRoot\System32\whoami.exe" -Destination $target
        $expectedOutput = & "$env:SystemRoot\System32\whoami.exe"
    }

    AfterAll {
        $packageFolder = Join-Path $testLocation 'lib\shim-tests'
        if (Test-Path $packageFolder) {
            Remove-Item -Path $packageFolder -Recurse -Force
        }

        Remove-Module "chocolateyInstaller" -Force
    }

    Context 'Unit tests' -Tags WhatIf {
        BeforeAll {
            $Preamble = [scriptblock]::Create("Import-Module '$testLocation\helpers\chocolateyInstaller.psm1' -Global")
        }

        It 'Asks to create the shim' {
            $Command = [scriptblock]::Create("New-ChocolateyShim -Name 'shim-whatif' -Path '$target' -WhatIf")

            $results = Get-WhatIfResult -Preamble $Preamble -Command $Command
            $results.WhatIf | Should -HaveCount 1 -Because $results.Output
            $results.WhatIf[0] | Should -BeExactly "What if: Performing the operation ""Create shim"" on target ""$binLocation\shim-whatif.exe""." -Because $results.Output
        }

        It 'Does not create the shim' {
            Join-Path $binLocation 'shim-whatif.exe' | Should -Not -Exist
        }
    }

    Context 'Creating a shim for a file <Description>' -ForEach @(
        @{ Description = 'in the install folder'; Name = 'shim-relative'; InInstallFolder = $true }
        @{ Description = 'outside the install folder'; Name = 'shim-absolute'; InInstallFolder = $false }
    ) {
        BeforeAll {
            $path = if ($InInstallFolder) { $target } else { "$env:SystemRoot\System32\whoami.exe" }
            New-ChocolateyShim -Name $Name -Path $path
        }

        AfterAll {
            Remove-ChocolateyShim -Name $Name
        }

        It 'Creates the shim' {
            Join-Path $binLocation "$Name.exe" | Should -Exist
        }

        It 'Does not create the batch redirect files' {
            Join-Path $binLocation "$Name.bat" | Should -Not -Exist
            Join-Path $binLocation $Name | Should -Not -Exist
        }

        It 'Runs the target file' {
            & (Join-Path $binLocation "$Name.exe") | Should -Be $expectedOutput
        }
    }

    Context 'Replacing existing batch redirect files' {
        BeforeAll {
            $Name = 'shim-replace'
            Set-Content -Path (Join-Path $binLocation "$Name.bat") -Value 'old batch'
            Set-Content -Path (Join-Path $binLocation $Name) -Value 'old bash'

            New-ChocolateyShim -Name $Name -Path $target
        }

        AfterAll {
            Remove-ChocolateyShim -Name $Name
        }

        It 'Removes the batch redirect files' {
            Join-Path $binLocation "$Name.bat" | Should -Not -Exist
            Join-Path $binLocation $Name | Should -Not -Exist
        }

        It 'Creates the shim' {
            Join-Path $binLocation "$Name.exe" | Should -Exist
        }
    }

    Context 'Replacing a batch redirect file that is locked' {
        BeforeAll {
            $Name = 'shim-locked'
            $batchFile = Join-Path $binLocation "$Name.bat"
            Set-Content -Path $batchFile -Value 'old batch'
            $lockedFile = [System.IO.File]::Open($batchFile, 'Open', 'Read', 'None')
        }

        AfterAll {
            $lockedFile.Dispose()
            Remove-ChocolateyShim -Name $Name
        }

        It 'Stops a script that sets $ErrorActionPreference to Stop' {
            { $ErrorActionPreference = 'Stop'; New-ChocolateyShim -Name $Name -Path $target } | Should -Throw -ExpectedMessage '*cannot access the file*'
        }

        It 'Writes an error for the batch file' {
            $ErrorActionPreference = 'Continue'
            $Output = @(New-ChocolateyShim -Name $Name -Path $target 2>&1)

            $Output | Should -HaveCount 1
            $Output[0] | Should -BeOfType ([System.Management.Automation.ErrorRecord])
            $Output[0].TargetObject | Should -Be $batchFile
        }

        It 'Still creates the shim when the error does not stop the script' {
            Join-Path $binLocation "$Name.exe" | Should -Exist
        }

        It 'Stops when it is called with -ErrorAction Stop' {
            { New-ChocolateyShim -Name $Name -Path $target -ErrorAction Stop } | Should -Throw -ExpectedMessage '*cannot access the file*'
        }
    }

    Context 'Deprecated aliases' {
        It 'Can be called as <_>' -ForEach @('Generate-BinFile', 'Add-BinFile', 'Install-BinFile') {
            (Get-Alias -Name $_).ResolvedCommandName | Should -Be 'New-ChocolateyShim'
        }

        It 'Warns that <_> is deprecated' -ForEach @('Generate-BinFile', 'Add-BinFile', 'Install-BinFile') {
            # Calling the alias as "& $_" makes the invocation name "&", which hides the alias, so call it by name.
            $Command = [scriptblock]::Create("$_ -Name 'shim-alias' -Path '$target' -WhatIf")
            $warnings = @(& $Command 3>&1 | Where-Object { $_ -is [System.Management.Automation.WarningRecord] })

            $warnings | Should -HaveCount 1
            $warnings[0].Message | Should -BeExactly "The '$_' alias is deprecated and will be removed in a future version. Use 'New-ChocolateyShim' to ensure compatibility with future versions of Chocolatey."
        }
    }
}
