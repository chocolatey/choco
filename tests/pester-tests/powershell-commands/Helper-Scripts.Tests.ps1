Describe 'Loading the helper scripts' -Tags Cmdlets, HelperScripts {
    BeforeAll {
        Initialize-ChocolateyTestInstall

        $testLocation = Get-ChocolateyTestLocation

        # A copy of the helpers folder, so that a file can be added without changing the test installation.
        $helpersPath = Join-Path $TestDrive 'helpers'
        Copy-Item -Path "$testLocation\helpers" -Destination $helpersPath -Recurse

        # An old copy of a helper script that has been replaced by a cmdlet.
        Set-Content -Path "$helpersPath\functions\Get-WebFile.ps1" -Value "function Get-WebFile { 'helper script' }"

        $result = Invoke-TestPowerShell -ModulePath "$helpersPath\chocolateyInstaller.psm1" -Command @'
foreach ($name in 'Format-FileSize', 'Get-WebFile') {
    "$name=$((Get-Command -Name $name).CommandType)"
}
'@
    }

    It 'Loads a helper script that ships' {
        $result.Output | Should -Contain 'Format-FileSize=Function' -Because ($result.Output -join "`n")
    }

    It 'Does not load a helper script that does not ship' {
        $result.Output | Should -Contain 'Get-WebFile=Cmdlet' -Because ($result.Output -join "`n")
    }
}
