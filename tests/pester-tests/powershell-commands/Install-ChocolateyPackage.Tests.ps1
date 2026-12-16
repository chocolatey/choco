Describe 'Install-ChocolateyPackage helper function tests' -Tags Cmdlets, InstallChocolateyPackage {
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
            (Get-Command Install-ChocolateyPackage).CommandType | Should -Be 'Cmdlet'
        }
    }

    Context 'Installing from the original location' -Skip:(-not $isAdmin) {
        BeforeAll {
            $result = Invoke-TestPowerShell -ModulePath $modulePath -DebugOutput -Command @"
Install-ChocolateyPackage -PackageName 'example' -FileType 'exe' -SilentArgs '/c exit 0' -Url '$cmd' -UseOriginalLocation -BeforeInstall { 'BeforeInstall:ran' }
"@
        }

        It 'Runs the before install script and returns its output' {
            $result.Output | Should -Contain 'BeforeInstall:ran'
        }

        It 'Runs the installer in place' {
            $result.Output | Should -Contain "DEBUG: Running [`"$cmd`" /c exit 0]. This may take a while, depending on the statements."
            $result.Output | Should -Contain 'example has been installed.'
        }

        It 'Does not download the installer' {
            $result.Output | Where-Object { $_ -like 'Downloading*' -or $_ -like 'Copying*' } | Should -BeNullOrEmpty
        }
    }

    Context 'Installing from a local file' -Skip:(-not $isAdmin) {
        BeforeAll {
            $tempFolder = Join-Path $TestDrive 'temp'
            $result = Invoke-TestPowerShell -ModulePath $modulePath -DebugOutput -Command @"
`$env:TEMP = '$tempFolder'
`$env:chocolateyPackageName = 'example'
`$env:chocolateyPackageVersion = '1.0.0'
Install-ChocolateyPackage -PackageName 'example' -FileType 'exe' -SilentArgs '/c exit 0' -Url '$cmd'
"@
            $packageTempFolder = Join-Path $tempFolder 'example\1.0.0'
        }

        It 'Copies the installer to the package folder in the temporary folder' {
            Get-ChildItem -Path $packageTempFolder -File | Should -Not -BeNullOrEmpty
        }

        It 'Runs the copied installer' {
            $runPattern = '^' + [regex]::Escape("DEBUG: Running [`"$packageTempFolder\") + '[^"]+" /c exit 0\]'
            $result.Output | Where-Object { $_ -match $runPattern } | Should -Not -BeNullOrEmpty
            $result.Output | Should -Contain 'example has been installed.'
        }
    }

    Context 'Installing without administrative rights' -Skip:$isAdmin {
        BeforeAll {
            $caught = $null
            try {
                Install-ChocolateyPackage -PackageName 'example' -FileType 'exe' -SilentArgs '/c exit 0' -Url $cmd -UseOriginalLocation
            }
            catch {
                $caught = $_
            }
        }

        It 'Uses the error id for a process that is not elevated' {
            $caught.FullyQualifiedErrorId | Should -Match '^InstallChocolateyPackageCommandError\.NotElevated,'
        }
    }
}
