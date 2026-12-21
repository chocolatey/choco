Describe 'Install-ChocolateyShortcut helper function tests' -Tags InstallChocolateyShortcut, Cmdlets {
    BeforeAll {
        Initialize-ChocolateyTestInstall

        $testLocation = Get-ChocolateyTestLocation
        Import-Module "$testLocation\helpers\chocolateyInstaller.psm1"

        $Target = "$env:windir\System32\notepad.exe"
        $Icon = "$env:windir\System32\shell32.dll"

        function Get-Shortcut($Path) {
            (New-Object -ComObject WScript.Shell).CreateShortcut($Path)
        }
    }

    AfterAll {
        Remove-Module "chocolateyInstaller" -Force
    }

    Context 'Running with -WhatIf (new only)' -Tags WhatIf {
        BeforeAll {
            $Preamble = [scriptblock]::Create("Import-Module '$testLocation\helpers\chocolateyInstaller.psm1' -Global")
            $Folder = Join-Path $TestDrive 'whatif'
        }

        It 'Asks to create the shortcut' {
            $Command = [scriptblock]::Create("Install-ChocolateyShortcut -ShortcutFilePath '$Folder\menu\tool.lnk' -TargetPath '$Target' -WorkingDirectory '$Folder\work' -WhatIf")

            $results = Get-WhatIfResult -Preamble $Preamble -Command $Command
            $results.WhatIf | Should -HaveCount 1 -Because $results.Output
            $results.WhatIf[0] | Should -BeExactly "What if: Performing the operation ""Create shortcut"" on target ""$Folder\menu\tool.lnk""." -Because $results.Output
        }

        It 'Does not create the shortcut or its folders' {
            $Folder | Should -Not -Exist
        }
    }

    Context 'Creating a shortcut with every option (old and new)' {
        BeforeAll {
            $Folder = Join-Path $TestDrive 'create'
            $ShortcutPath = "$Folder\menu\tool.lnk"

            $Output = Install-ChocolateyShortcut -ShortcutFilePath $ShortcutPath -TargetPath $Target -WorkingDirectory "$Folder\work" -Arguments '--start "x"' -IconLocation $Icon -Description 'Pester' -WindowStyle 7 3>&1
            $Shortcut = Get-Shortcut $ShortcutPath
        }

        It 'Does not warn' {
            $Output | Should -BeNullOrEmpty
        }

        It 'Creates the shortcut' {
            $ShortcutPath | Should -Exist
        }

        It 'Sets the target' {
            $Shortcut.TargetPath | Should -Be $Target
        }

        It 'Sets the arguments' {
            $Shortcut.Arguments | Should -BeExactly '--start "x"'
        }

        It 'Sets the working directory' {
            $Shortcut.WorkingDirectory | Should -Be "$Folder\work"
        }

        It 'Creates the working directory' {
            "$Folder\work" | Should -Exist
        }

        It 'Sets the icon' {
            $Shortcut.IconLocation | Should -Be "$Icon,0"
        }

        It 'Sets the description' {
            $Shortcut.Description | Should -BeExactly 'Pester'
        }

        It 'Sets the window style' {
            $Shortcut.WindowStyle | Should -Be 7
        }
    }

    Context 'Updating an existing shortcut (old and new)' {
        BeforeAll {
            $ShortcutPath = Join-Path $TestDrive 'update\tool.lnk'
            Install-ChocolateyShortcut -ShortcutFilePath $ShortcutPath -TargetPath $Target -Arguments 'first' -IconLocation $Icon -Description 'First' -WindowStyle 3

            Install-ChocolateyShortcut -ShortcutFilePath $ShortcutPath -TargetPath $Target
            $Shortcut = Get-Shortcut $ShortcutPath
        }

        It 'Keeps the icon, description, and window style that were not given again' {
            $Shortcut.IconLocation | Should -Be "$Icon,0"
            $Shortcut.Description | Should -BeExactly 'First'
            $Shortcut.WindowStyle | Should -Be 3
        }

        It 'Clears the arguments' {
            $Shortcut.Arguments | Should -BeNullOrEmpty
        }
    }

    Context 'Running as administrator (old and new)' {
        BeforeAll {
            $ShortcutPath = Join-Path $TestDrive 'admin\tool.lnk'
            Install-ChocolateyShortcut -ShortcutFilePath $ShortcutPath -TargetPath $Target -RunAsAdmin
        }

        It 'Sets the run as administrator flag' {
            [System.IO.File]::ReadAllBytes($ShortcutPath)[21] -band 0x20 | Should -Be 0x20
        }

        It 'Leaves a shortcut that still opens the target' {
            (Get-Shortcut $ShortcutPath).TargetPath | Should -Be $Target
        }
    }

    Context 'Running as administrator with other link flags (new only)' {
        BeforeAll {
            # An icon with an index gives the shortcut other flags in the same byte as the run as administrator flag.
            $Folder = Join-Path $TestDrive 'admin-flags'
            Install-ChocolateyShortcut -ShortcutFilePath "$Folder\plain.lnk" -TargetPath $Target -IconLocation "$Icon,3"
            Install-ChocolateyShortcut -ShortcutFilePath "$Folder\admin.lnk" -TargetPath $Target -IconLocation "$Icon,3" -RunAsAdmin
        }

        It 'Sets only the run as administrator flag' {
            $plainFlags = [System.IO.File]::ReadAllBytes("$Folder\plain.lnk")[21]

            [System.IO.File]::ReadAllBytes("$Folder\admin.lnk")[21] | Should -Be ($plainFlags -bor 0x20)
        }
    }

    Context 'Relative paths (new only)' {
        BeforeAll {
            $location = Join-Path $TestDrive 'location'
            $processDirectory = Join-Path $TestDrive 'process'
            $null = New-Item -ItemType Directory -Path $location, $processDirectory
            Set-Content -Path "$location\target.exe" -Value ''
            $previousDirectory = [System.Environment]::CurrentDirectory

            Push-Location $location
            [System.Environment]::CurrentDirectory = $processDirectory
            try {
                $Output = Install-ChocolateyShortcut -ShortcutFilePath 'menu\tool.lnk' -TargetPath 'target.exe' -WorkingDirectory 'work' 3>&1
            }
            finally {
                [System.Environment]::CurrentDirectory = $previousDirectory
                Pop-Location
            }
        }

        It 'Checks the target relative to the PowerShell location' {
            $Output | Should -BeNullOrEmpty
        }

        It 'Creates the shortcut relative to the PowerShell location' {
            "$location\menu\tool.lnk" | Should -Exist
            "$processDirectory\menu" | Should -Not -Exist
        }

        It 'Creates the working directory relative to the PowerShell location' {
            "$location\work" | Should -Exist
            "$processDirectory\work" | Should -Not -Exist
        }

        It 'Stores the working directory as given' {
            $shortcut = Get-Shortcut "$location\menu\tool.lnk"
            $shortcut.WorkingDirectory | Should -BeExactly 'work'
        }
    }

    Context 'Warnings (old and new)' {
        It 'Warns when the target does not exist' {
            $Output = Install-ChocolateyShortcut -ShortcutFilePath (Join-Path $TestDrive 'warn\target.lnk') -TargetPath 'C:\chocolatey-pester\missing.exe' 3>&1

            $Output | Should -HaveCount 1
            $Output | Should -BeExactly "'C:\chocolatey-pester\missing.exe' does not exist. If it is not created the shortcut will not be valid."
        }

        It 'Does not warn when the target is a web address' {
            $Output = Install-ChocolateyShortcut -ShortcutFilePath (Join-Path $TestDrive 'warn\web.lnk') -TargetPath 'https://example.com/' 3>&1

            $Output | Should -BeNullOrEmpty
        }

        It 'Warns when the icon does not exist' {
            $Output = Install-ChocolateyShortcut -ShortcutFilePath (Join-Path $TestDrive 'warn\icon.lnk') -TargetPath $Target -IconLocation 'C:\chocolatey-pester\missing.ico' 3>&1

            $Output | Should -HaveCount 1
            $Output | Should -BeExactly "'C:\chocolatey-pester\missing.ico' does not exist. A default icon will be used."
        }

        It 'Warns instead of failing when the shortcut cannot be saved' {
            $Output = Install-ChocolateyShortcut -ShortcutFilePath (Join-Path $TestDrive 'warn\tool.txt') -TargetPath $Target 3>&1 2>&1

            $Output | Should -HaveCount 1
            $Output | Should -BeExactly 'Unable to create shortcut. Error captured was The shortcut pathname must end with .lnk or .url..'
        }

        It 'Warns instead of creating a .url shortcut' {
            $Output = Install-ChocolateyShortcut -ShortcutFilePath (Join-Path $TestDrive 'warn\site.url') -TargetPath 'https://example.com/' 3>&1 2>&1

            $Output | Should -HaveCount 1
            $Output | Should -BeLike 'Unable to create shortcut. *'
            Join-Path $TestDrive 'warn\site.url' | Should -Not -Exist
        }
    }

    Context 'Icon indexes and environment variables (new only)' {
        It 'Does not warn when the icon has an index' {
            $Output = Install-ChocolateyShortcut -ShortcutFilePath (Join-Path $TestDrive 'expand\index.lnk') -TargetPath $Target -IconLocation "$Icon,3" 3>&1

            $Output | Should -BeNullOrEmpty
        }

        It 'Does not warn when the target and icon contain environment variables' {
            $Output = Install-ChocolateyShortcut -ShortcutFilePath (Join-Path $TestDrive 'expand\variables.lnk') -TargetPath '%windir%\System32\notepad.exe' -IconLocation '%SystemRoot%\System32\shell32.dll,-16769' 3>&1

            $Output | Should -BeNullOrEmpty
        }
    }

    Context 'Working directory with a variable name in parentheses (new only)' {
        BeforeAll {
            # The legacy function created folders relative to the process directory, so point both locations here.
            $location = Join-Path $TestDrive 'variable-working-directory'
            $null = New-Item -ItemType Directory -Path $location
            $previousDirectory = [System.Environment]::CurrentDirectory

            Push-Location $location
            [System.Environment]::CurrentDirectory = $location
            try {
                Install-ChocolateyShortcut -ShortcutFilePath "$location\tool.lnk" -TargetPath $Target -WorkingDirectory '%ProgramFiles(x86)%\chocolatey-pester'
            }
            finally {
                [System.Environment]::CurrentDirectory = $previousDirectory
                Pop-Location
            }
        }

        It 'Creates the shortcut' {
            "$location\tool.lnk" | Should -Exist
        }

        It 'Does not create a folder named after the variable' {
            "$location\%ProgramFiles(x86)%" | Should -Not -Exist
        }
    }

    Context 'URL shortcuts (new only)' {
        It 'Says that .url files are not supported' {
            $shortcut = Join-Path $TestDrive 'url\site.url'

            $Output = Install-ChocolateyShortcut -ShortcutFilePath $shortcut -TargetPath 'https://example.com/' 3>&1 2>&1

            $Output | Should -HaveCount 1
            $Output | Should -BeExactly "Unable to create shortcut. '$shortcut' is a .url file, which is not supported. Use a .lnk file instead."
        }
    }

    Context 'When a folder cannot be created (new only)' {
        It 'Writes a CannotCreateShortcut error' {
            $blocked = Join-Path $TestDrive 'blocked'
            Set-Content -Path $blocked -Value ''

            $Output = Install-ChocolateyShortcut -ShortcutFilePath (Join-Path $TestDrive 'blocked-shortcut\tool.lnk') -TargetPath $Target -WorkingDirectory "$blocked\work" -ErrorAction SilentlyContinue -ErrorVariable commandErrors

            $Output | Should -BeNullOrEmpty
            $commandErrors | Should -HaveCount 1
            $commandErrors[0].FullyQualifiedErrorId | Should -BeExactly 'InstallChocolateyShortcutCommandError.CannotCreateShortcut,Chocolatey.PowerShell.Commands.InstallChocolateyShortcutCommand'
        }
    }
}
