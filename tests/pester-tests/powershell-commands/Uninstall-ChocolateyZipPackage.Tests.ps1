Describe 'Uninstall-ChocolateyZipPackage helper function tests' -Tags UninstallChocolateyZipPackage, Cmdlets {
    BeforeAll {
        Initialize-ChocolateyTestInstall

        $testLocation = Get-ChocolateyTestLocation
        Import-Module "$testLocation\helpers\chocolateyInstaller.psm1"

        $originalPackageFolder = $env:chocolateyPackageFolder

        # Creates a file under the test drive, and returns its full path.
        function New-TestFile([string]$Path) {
            $fullPath = Join-Path $TestDrive $Path
            $null = New-Item -ItemType File -Path $fullPath -Force
            $fullPath
        }

        # Writes an extraction log in the package folder, as the extraction would.
        function New-ExtractionLog([string]$Name, [string[]]$Lines) {
            $null = New-Item -ItemType Directory -Path $env:chocolateyPackageFolder -Force
            [System.IO.File]::WriteAllLines((Join-Path $env:chocolateyPackageFolder $Name), $Lines, [System.Text.Encoding]::UTF8)
        }
    }

    AfterAll {
        $env:chocolateyPackageFolder = $originalPackageFolder
        Remove-Module "chocolateyInstaller" -Force
    }

    Context 'Command (new only)' {
        It 'Is a cmdlet' {
            (Get-Command Uninstall-ChocolateyZipPackage).CommandType | Should -Be 'Cmdlet'
        }
    }

    Context 'Removing the extracted files (old and new)' {
        BeforeAll {
            $env:chocolateyPackageFolder = $packageFolder = Join-Path $TestDrive 'lib\zippkg'
            $file = New-TestFile 'remove\a.txt'
            $folder = Split-Path -Parent (Split-Path -Parent (New-TestFile 'remove\sub\nested\n.txt'))
            $readOnlyFile = New-TestFile 'remove\readonly.txt'
            (Get-Item -LiteralPath $readOnlyFile).Attributes = 'ReadOnly, Hidden'
            $afterMissingFile = New-TestFile 'remove\after.txt'
            $unlistedFile = New-TestFile 'remove\keep.txt'

            New-ExtractionLog 'archive.zip.txt' @($file, $folder, '', '   ', (Join-Path $TestDrive 'remove\missing.txt'), $readOnlyFile, $afterMissingFile)

            $output = Uninstall-ChocolateyZipPackage -PackageName 'zippkg' -ZipFileName 'archive.zip' 2>&1
        }

        It 'Returns the path of the extraction log' {
            $output | Should -BeExactly (Join-Path $packageFolder 'archive.zip.txt')
        }

        It 'Removes the listed files' {
            $file | Should -Not -Exist
        }

        It 'Removes a listed folder with its contents' {
            $folder | Should -Not -Exist
        }

        It 'Removes hidden and read-only files' {
            $readOnlyFile | Should -Not -Exist
        }

        It 'Carries on after a file that does not exist' {
            $afterMissingFile | Should -Not -Exist
        }

        It 'Keeps files that are not listed' {
            $unlistedFile | Should -Exist
        }
    }

    Context 'Preferring the install log (old and new)' {
        BeforeAll {
            $env:chocolateyPackageFolder = $packageFolder = Join-Path $TestDrive 'lib\both'
            $firstFile = New-TestFile 'both\first.txt'
            $secondFile = New-TestFile 'both\second.txt'
            New-ExtractionLog 'archive.zipInstall.txt' @($firstFile)
            New-ExtractionLog 'archive.zip.txt' @($secondFile)

            $output = Uninstall-ChocolateyZipPackage -PackageName 'zippkg' -ZipFileName 'archive.zip' 2>&1
        }

        It 'Uses the install log' {
            $output | Should -BeExactly (Join-Path $packageFolder 'archive.zipInstall.txt')
            $firstFile | Should -Not -Exist
        }

        It 'Does not use the other log' {
            $secondFile | Should -Exist
        }
    }

    Context 'Uninstalling without an extraction log (old and new)' {
        BeforeAll {
            $env:chocolateyPackageFolder = Join-Path $TestDrive 'lib\nolog'
            $output = Uninstall-ChocolateyZipPackage -PackageName 'zippkg' -ZipFileName 'archive.zip' 2>&1
        }

        It 'Does not return anything or write an error' {
            $output | Should -BeNullOrEmpty
        }
    }

    Context 'Removing a file with brackets in its name (new only)' {
        BeforeAll {
            $env:chocolateyPackageFolder = Join-Path $TestDrive 'lib\brackets'
            $bracketFile = New-TestFile 'brackets\b[1].txt'
            $patternMatch = New-TestFile 'brackets\b1.txt'
            New-ExtractionLog 'archive.zip.txt' @($bracketFile)

            $null = Uninstall-ChocolateyZipPackage -PackageName 'zippkg' -ZipFileName 'archive.zip'
        }

        It 'Removes the listed file' {
            Test-Path -LiteralPath $bracketFile | Should -BeFalse
        }

        It 'Does not remove a file that matches the name as a wildcard pattern' {
            Test-Path -LiteralPath $patternMatch | Should -BeTrue
        }
    }

    Context 'Uninstalling an archive with brackets in its name (new only)' {
        BeforeAll {
            $env:chocolateyPackageFolder = $packageFolder = Join-Path $TestDrive 'lib\bracketzip'
            $file = New-TestFile 'bracketzip\a.txt'
            New-ExtractionLog 'a[1].zip.txt' @($file)

            $output = Uninstall-ChocolateyZipPackage -PackageName 'zippkg' -ZipFileName 'a[1].zip'
        }

        It 'Finds the extraction log' {
            $output | Should -BeExactly (Join-Path $packageFolder 'a[1].zip.txt')
        }

        It 'Removes the listed files' {
            $file | Should -Not -Exist
        }
    }

    Context 'Uninstalling without a package folder (new only)' {
        BeforeAll {
            Remove-Item -Path Env:\chocolateyPackageFolder
            $output = Uninstall-ChocolateyZipPackage -PackageName 'zippkg' -ZipFileName 'archive.zip' 2>&1
        }

        It 'Writes an error' {
            $output | Should -HaveCount 1
            $output.Exception.Message | Should -BeExactly "Cannot find the extraction log for 'archive.zip', because the chocolateyPackageFolder environment variable is not set."
        }
    }

    Context 'Running with -WhatIf (new only)' -Tags WhatIf {
        BeforeAll {
            $env:chocolateyPackageFolder = Join-Path $TestDrive 'lib\whatif'
            $file = New-TestFile 'whatif\a.txt'
            New-ExtractionLog 'archive.zip.txt' @($file)

            $Preamble = [scriptblock]::Create(@"
Import-Module '$testLocation\helpers\chocolateyInstaller.psm1' -Global
`$env:chocolateyPackageFolder = '$env:chocolateyPackageFolder'
"@)
            $Command = [scriptblock]::Create("Uninstall-ChocolateyZipPackage -PackageName 'zippkg' -ZipFileName 'archive.zip' -WhatIf")
            $results = Get-WhatIfResult -Preamble $Preamble -Command $Command
        }

        It 'Asks to remove the listed files' {
            $results.WhatIf | Should -BeExactly @("What if: Performing the operation ""Remove File"" on target ""$file"".") -Because ($results.Output -join "`n")
        }

        It 'Does not remove the listed files' {
            $file | Should -Exist
        }
    }
}
