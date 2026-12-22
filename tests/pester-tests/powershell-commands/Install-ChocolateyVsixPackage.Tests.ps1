Describe 'Install-ChocolateyVsixPackage and Install-Vsix' -Tags Cmdlets, InstallChocolateyVsixPackage {
    BeforeAll {
        Initialize-ChocolateyTestInstall

        $testLocation = Get-ChocolateyTestLocation
        $modulePath = "$testLocation\helpers\chocolateyInstaller.psm1"

        # A stand-in for the VSIX installer, which writes its arguments to a file, one per line, and exits with the
        # code in an environment variable.
        $ideFolder = Join-Path $TestDrive 'IDE'
        $null = New-Item -ItemType Directory -Path $ideFolder
        $installer = Join-Path $ideFolder 'VSIXInstaller.exe'
        Add-Type -OutputType ConsoleApplication -OutputAssembly $installer -TypeDefinition @'
public static class Program
{
    public static int Main(string[] args)
    {
        System.IO.File.WriteAllLines(System.Environment.GetEnvironmentVariable("ChocolateyPesterVsixLog"), args);
        int exitCode;
        return int.TryParse(System.Environment.GetEnvironmentVariable("ChocolateyPesterVsixExitCode"), out exitCode) ? exitCode : 0;
    }
}
'@

        $argumentsLog = Join-Path $TestDrive 'arguments.txt'
        $packageName = 'ChocolateyPesterVsix'
        $downloadPath = Join-Path $env:TEMP "$packageName.vsix"
        $vsixFile = Join-Path $TestDrive 'package.vsix'
        Set-Content -Path $vsixFile -Value 'not a real VSIX package'

        # Errors that end the command are written by the host, which wraps long lines, so whitespace is ignored.
        function Get-OutputText {
            param($Result)

            ($Result.Output -join '') -replace '\s'
        }

        function Get-MessagePattern {
            param([string]$Message)

            "*$([WildcardPattern]::Escape($Message -replace '\s'))*"
        }
    }

    BeforeEach {
        $env:ChocolateyPesterVsixLog = $argumentsLog
        $env:ChocolateyPesterVsixExitCode = $null
        Remove-Item -LiteralPath $argumentsLog, $downloadPath -ErrorAction SilentlyContinue
    }

    AfterAll {
        Remove-Item Env:\ChocolateyPesterVsixLog, Env:\ChocolateyPesterVsixExitCode -ErrorAction SilentlyContinue
        Remove-Item -LiteralPath $downloadPath -ErrorAction SilentlyContinue
    }

    Context 'Running the VSIX installer (old and new)' {
        It 'Runs the installer quietly with the file' {
            $null = Invoke-TestPowerShell -ModulePath $modulePath -Command "Install-Vsix -Installer '$installer' -InstallFile '$vsixFile'"

            Get-Content -Path $argumentsLog | Should -Be @('/q', $vsixFile)
        }

        It 'Returns the exit code of the installer' {
            $env:ChocolateyPesterVsixExitCode = '1001'

            $result = Invoke-TestPowerShell -ModulePath $modulePath -Command "Install-Vsix -Installer '$installer' -InstallFile '$vsixFile'"

            $result.Output | Should -Contain '1001'
        }

        It 'Writes what it installs' {
            $result = Invoke-TestPowerShell -ModulePath $modulePath -Command "Install-Vsix -Installer '$installer' -InstallFile '$vsixFile'"

            $result.Output | Should -Contain "Installing $vsixFile using $installer"
        }

        It 'Warns that the install folder of a VSIX package cannot be changed' {
            $result = Invoke-TestPowerShell -ModulePath $modulePath -Command @"
`$env:ChocolateyPackageName = '$packageName'
`$env:ChocolateyInstallDirectoryPackage = '$packageName'
Install-Vsix -Installer '$installer' -InstallFile '$vsixFile'
"@

            $result.Output | Should -Contain 'WARNING: Install Directory override not available for VSIX packages.'
        }
    }

    Context 'Running the VSIX installer (new only)' {
        It 'Passes a file path with spaces as one argument' {
            $folder = Join-Path $TestDrive 'with space'
            $null = New-Item -ItemType Directory -Path $folder -Force
            $file = Join-Path $folder 'package.vsix'

            $null = Invoke-TestPowerShell -ModulePath $modulePath -Command "Install-Vsix -Installer '$installer' -InstallFile '$file'"

            Get-Content -Path $argumentsLog | Should -Be @('/q', $file)
        }

        It 'Resolves a relative file path against the PowerShell location' {
            $null = Invoke-TestPowerShell -ModulePath $modulePath -Command @"
Set-Location -LiteralPath '$TestDrive'
Install-Vsix -Installer '$installer' -InstallFile 'package.vsix'
"@

            Get-Content -Path $argumentsLog | Should -Be @('/q', $vsixFile)
        }
    }

    Context 'Installing for a version of Visual Studio that is not installed (old and new)' {
        BeforeAll {
            # No Visual Studio registers version 96.
            $result = Invoke-TestPowerShell -ModulePath $modulePath -Command "Install-ChocolateyVsixPackage -PackageName '$packageName' -VsixUrl '$vsixFile' -VsVersion 96"
        }

        It 'Reports that Visual Studio is not installed' {
            Get-OutputText $result | Should -BeLike (Get-MessagePattern 'Visual Studio is not installed or the specified version is not present.')
        }

        It 'Does not download the package' {
            $downloadPath | Should -Not -Exist
        }

        It 'Does not run an installer' {
            $argumentsLog | Should -Not -Exist
        }
    }

    Context 'Installing for a registered version of Visual Studio (old and new)' -Tag VMOnly {
        BeforeAll {
            # Registers the stand-in installer as Visual Studio version 97, which no Visual Studio uses.
            $visualStudioKeyPath = 'SOFTWARE\Microsoft\VisualStudio'
            $registry = [Microsoft.Win32.RegistryKey]::OpenBaseKey('LocalMachine', 'Registry32')
            $createdVisualStudioKey = $null -eq $registry.OpenSubKey($visualStudioKeyPath)
            $versionKey = $registry.CreateSubKey("$visualStudioKeyPath\97.0")
            $versionKey.SetValue('InstallDir', "$ideFolder\")
            $versionKey.Dispose()
        }

        AfterAll {
            $registry.DeleteSubKeyTree("$visualStudioKeyPath\97.0", $false)
            if ($createdVisualStudioKey) {
                $registry.DeleteSubKeyTree($visualStudioKeyPath, $false)
            }

            $registry.Dispose()
        }

        It 'Installs the downloaded package with the installer of that version' {
            $null = Invoke-TestPowerShell -ModulePath $modulePath -Command "Install-ChocolateyVsixPackage -PackageName '$packageName' -VsixUrl '$vsixFile' -VsVersion 97"

            Get-Content -Path $argumentsLog | Should -Be @('/q', $downloadPath)
        }

        It 'Uses the most recent version when no version is given' {
            $null = Invoke-TestPowerShell -ModulePath $modulePath -Command "Install-ChocolateyVsixPackage -PackageName '$packageName' -VsixUrl '$vsixFile'"

            Get-Content -Path $argumentsLog | Should -Be @('/q', $downloadPath)
        }

        It 'Outputs the path of the downloaded package' {
            $result = Invoke-TestPowerShell -ModulePath $modulePath -Command "Install-ChocolateyVsixPackage -PackageName '$packageName' -VsixUrl '$vsixFile' -VsVersion 97"

            $result.Output | Should -Contain $downloadPath
        }

        It 'Accepts a package that is already installed' {
            $env:ChocolateyPesterVsixExitCode = '1001'

            $result = Invoke-TestPowerShell -ModulePath $modulePath -Command @"
`$ErrorActionPreference = 'Stop'
Install-ChocolateyVsixPackage -PackageName '$packageName' -VsixUrl '$vsixFile' -VsVersion 97
'finished'
"@

            $result.Output | Should -Contain 'finished'
        }

        It 'Fails when the installer fails' {
            $env:ChocolateyPesterVsixExitCode = '2003'

            $result = Invoke-TestPowerShell -ModulePath $modulePath -Command "Install-ChocolateyVsixPackage -PackageName '$packageName' -VsixUrl '$vsixFile' -VsVersion 97"

            Get-OutputText $result | Should -BeLike (Get-MessagePattern "There was an error installing '$packageName'. The exit code returned was 2003.")
        }

        It 'Fails when the package cannot be downloaded' {
            $missing = Join-Path $TestDrive 'missing.vsix'

            $result = Invoke-TestPowerShell -ModulePath $modulePath -Command "Install-ChocolateyVsixPackage -PackageName '$packageName' -VsixUrl '$missing' -VsVersion 97"

            Get-OutputText $result | Should -BeLike (Get-MessagePattern "There were errors attempting to retrieve the vsix from $missing. The error message was '")
            $argumentsLog | Should -Not -Exist
        }
    }
}
