Describe 'Install-ChocolateyZipPackage helper function tests' -Tags InstallChocolateyZipPackage, Cmdlets {
    BeforeAll {
        Initialize-ChocolateyTestInstall

        $testLocation = Get-ChocolateyTestLocation
        $modulePath = "$testLocation\helpers\chocolateyInstaller.psm1"
        Import-Module $modulePath

        Add-Type -AssemblyName System.IO.Compression

        # Creates an archive with a file in each of two folders.
        function New-TestArchive([string]$Path) {
            $null = New-Item -ItemType Directory -Path (Split-Path -Path $Path) -Force
            $stream = [System.IO.File]::Create($Path)
            try {
                $archive = New-Object System.IO.Compression.ZipArchive($stream, [System.IO.Compression.ZipArchiveMode]::Create)
                foreach ($name in 'tools/app.txt', 'other/data.txt') {
                    $writer = New-Object System.IO.StreamWriter($archive.CreateEntry($name).Open())
                    $writer.Write($name)
                    $writer.Dispose()
                }
                $archive.Dispose()
            }
            finally {
                $stream.Dispose()
            }
        }

        # Runs the command in a new process, as a package script would, with the variables that Chocolatey CLI sets
        # for a package, keeping the downloads and the package folder under $Folder.
        function Invoke-ZipPackageCommand([string]$Folder, [string]$Command) {
            Invoke-TestPowerShell -ModulePath $modulePath -Command @"
`$env:TEMP = '$Folder\temp'
`$env:chocolateyPackageName = 'zippkg'
`$env:chocolateyPackageVersion = '1.0.0'
`$env:chocolateyPackageFolder = '$Folder\lib\zippkg'
$Command
"@
        }
    }

    AfterAll {
        Remove-Module "chocolateyInstaller" -Force
    }

    Context 'Command (new only)' {
        It 'Is a cmdlet' {
            (Get-Command Install-ChocolateyZipPackage).CommandType | Should -Be 'Cmdlet'
        }
    }

    Context 'Installing from a local archive (old and new)' {
        BeforeAll {
            $Folder = Join-Path $TestDrive 'local'
            New-TestArchive "$Folder\source\archive.zip"

            $result = Invoke-ZipPackageCommand $Folder "Install-ChocolateyZipPackage -PackageName 'zippkg' -Url '$Folder\source\archive.zip' -UnzipLocation '$Folder\dest'"
        }

        It 'Returns the unzip location' {
            $result.Output | Should -Contain "$Folder\dest"
        }

        It 'Reports the extraction' {
            $result.Output | Where-Object { $_ -like "Extracting $Folder\temp\zippkg\1.0.0\*.zip to $Folder\dest..." } | Should -Not -BeNullOrEmpty -Because ($result.Output -join "`n")
        }

        It 'Copies the archive to the package folder in the temporary folder' {
            Get-ChildItem -Path "$Folder\temp\zippkg\1.0.0" -Filter '*.zip' | Should -HaveCount 1
        }

        It 'Extracts every file' {
            Get-Content -Path "$Folder\dest\tools\app.txt" | Should -BeExactly 'tools/app.txt'
            Get-Content -Path "$Folder\dest\other\data.txt" | Should -BeExactly 'other/data.txt'
        }

        It 'Logs the extracted files in the package folder' {
            $log = Get-ChildItem -Path "$Folder\lib\zippkg" -Filter '*.zip.txt'
            $log | Should -HaveCount 1
            Get-Content -Path $log.FullName | Where-Object { $_ } | Sort-Object | Should -Be @("$Folder\dest\other\data.txt", "$Folder\dest\tools\app.txt")
        }

        It 'Does not write an error' {
            $result.Output | Where-Object { $_ -like '*Exception*' -or $_ -like '*error*' } | Should -BeNullOrEmpty
        }
    }

    Context 'Naming the downloaded archive after the original (new only)' {
        BeforeAll {
            $Folder = Join-Path $TestDrive 'name'
            New-TestArchive "$Folder\source\archive.zip"

            $null = Invoke-ZipPackageCommand $Folder "Install-ChocolateyZipPackage -PackageName 'zippkg' -Url '$Folder\source\archive.zip' -UnzipLocation '$Folder\dest'"
        }

        It 'Keeps the file name of a local archive' {
            "$Folder\temp\zippkg\1.0.0\archive.zip" | Should -Exist
        }

        It 'Names the extraction log after the archive' {
            "$Folder\lib\zippkg\archive.zip.txt" | Should -Exist
        }
    }

    Context 'Installing from the File parameter (old and new)' {
        BeforeAll {
            $Folder = Join-Path $TestDrive 'file'
            New-TestArchive "$Folder\source\archive.zip"

            $result = Invoke-ZipPackageCommand $Folder "Install-ChocolateyZipPackage -PackageName 'zippkg' -File '$Folder\source\archive.zip' -Destination '$Folder\dest'"
        }

        It 'Extracts the archive' {
            "$Folder\dest\tools\app.txt" | Should -Exist -Because ($result.Output -join "`n")
        }
    }

    Context 'Installing a specific folder (old and new)' {
        BeforeAll {
            $Folder = Join-Path $TestDrive 'specific'
            New-TestArchive "$Folder\source\archive.zip"

            $result = Invoke-ZipPackageCommand $Folder "Install-ChocolateyZipPackage -PackageName 'zippkg' -Url '$Folder\source\archive.zip' -UnzipLocation '$Folder\dest' -SpecificFolder 'tools'"
        }

        It 'Extracts the folder' {
            "$Folder\dest\tools\app.txt" | Should -Exist -Because ($result.Output -join "`n")
        }

        It 'Does not extract other files' {
            "$Folder\dest\other\data.txt" | Should -Not -Exist
        }
    }

    Context 'Installing with logging disabled (old and new)' {
        BeforeAll {
            $Folder = Join-Path $TestDrive 'nolog'
            New-TestArchive "$Folder\source\archive.zip"

            $result = Invoke-ZipPackageCommand $Folder "Install-ChocolateyZipPackage -PackageName 'zippkg' -Url '$Folder\source\archive.zip' -UnzipLocation '$Folder\dest' -DisableLogging"
        }

        It 'Extracts the archive' {
            "$Folder\dest\tools\app.txt" | Should -Exist -Because ($result.Output -join "`n")
        }

        It 'Does not log the extracted files' {
            Get-ChildItem -Path "$Folder\lib\zippkg" -Filter '*.txt' -ErrorAction SilentlyContinue | Should -BeNullOrEmpty
        }
    }

    Context 'Installing to a relative unzip location (old and new)' {
        BeforeAll {
            $Folder = Join-Path $TestDrive 'relative'
            New-TestArchive "$Folder\source\archive.zip"
            $null = New-Item -ItemType Directory -Path "$Folder\location", "$Folder\process"

            # The PowerShell location and the process directory differ, so that the test shows which one is used.
            $result = Invoke-ZipPackageCommand $Folder @"
Set-Location -Path '$Folder\location'
[System.Environment]::CurrentDirectory = '$Folder\process'
Install-ChocolateyZipPackage -PackageName 'zippkg' -Url '$Folder\source\archive.zip' -UnzipLocation 'dest'
"@
        }

        It 'Extracts the archive relative to the PowerShell location' {
            "$Folder\location\dest\tools\app.txt" | Should -Exist -Because ($result.Output -join "`n")
        }
    }

    Context 'Installing to a relative unzip location (new only)' {
        BeforeAll {
            $Folder = Join-Path $TestDrive 'relative-process'
            New-TestArchive "$Folder\source\archive.zip"
            $null = New-Item -ItemType Directory -Path "$Folder\location", "$Folder\process"

            $result = Invoke-ZipPackageCommand $Folder @"
Set-Location -Path '$Folder\location'
[System.Environment]::CurrentDirectory = '$Folder\process'
Install-ChocolateyZipPackage -PackageName 'zippkg' -Url '$Folder\source\archive.zip' -UnzipLocation 'dest'
"@
        }

        It 'Does not create the unzip location relative to the process directory' {
            "$Folder\process\dest" | Should -Not -Exist -Because ($result.Output -join "`n")
        }
    }

    Context 'Installing with no options (old and new)' {
        BeforeAll {
            $Folder = Join-Path $TestDrive 'options'
            New-TestArchive "$Folder\source\archive.zip"

            $result = Invoke-ZipPackageCommand $Folder "Install-ChocolateyZipPackage -PackageName 'zippkg' -Url '$Folder\source\archive.zip' -UnzipLocation '$Folder\dest' -Options `$null"
        }

        It 'Extracts the archive' {
            "$Folder\dest\tools\app.txt" | Should -Exist -Because ($result.Output -join "`n")
        }
    }

    Context 'Installing an archive that does not exist (old and new)' {
        BeforeAll {
            $Folder = Join-Path $TestDrive 'missing'

            $result = Invoke-ZipPackageCommand $Folder "Install-ChocolateyZipPackage -PackageName 'zippkg' -Url '$Folder\source\missing.zip' -UnzipLocation '$Folder\dest'"
        }

        It 'Reports that the archive does not exist' {
            $result.Output | Where-Object { $_ -like "*Cannot find path '$Folder\source\missing.zip' because it does not exist.*" } | Should -Not -BeNullOrEmpty -Because ($result.Output -join "`n")
        }

        It 'Does not try to extract anything' {
            $result.Output | Where-Object { $_ -like 'Extracting*' -or $_ -like "*Cannot bind argument to parameter 'Path'*" } | Should -BeNullOrEmpty
            "$Folder\dest" | Should -Not -Exist
        }
    }
}
