Describe 'Install-ChocolateyScript helper function tests' -Tags Cmdlets, InstallChocolateyScript {
    BeforeAll {
        Initialize-ChocolateyTestInstall

        $testLocation = Get-ChocolateyTestLocation
        $modulePath = "$testLocation\helpers\chocolateyInstaller.psm1"
        Import-Module $modulePath

        $binPath = Join-Path $env:ChocolateyInstall 'bin'
        $scriptContent = 'param($First, $Second) "Script ran with [$First] [$Second]"'
        $scriptBytes = [System.Text.Encoding]::ASCII.GetBytes($scriptContent)
        $scriptChecksum = (Get-FileHash -InputStream ([System.IO.MemoryStream]::new($scriptBytes)) -Algorithm SHA256).Hash.ToLowerInvariant()

        $server = Start-TestWebServer -Routes @{
            '/ChocolateyPesterDownloadedCommand.ps1' = @{ BodyBytes = $scriptBytes }
        }

        function Get-ExpectedBatchContent {
            param($ScriptPath)

            $escapedPath = $ScriptPath.Replace("'", "''").Replace('%', '%%')
            "@echo off`r`npowershell -NoProfile -ExecutionPolicy unrestricted -Command `"& '$escapedPath'  %*`"`r`n"
        }

        $createdBatchFiles = [System.Collections.Generic.List[string]]::new()
    }

    AfterAll {
        Stop-TestWebServer -Server $server

        foreach ($file in $createdBatchFiles) {
            Remove-Item -LiteralPath $file -Force -ErrorAction SilentlyContinue
        }
    }

    Context 'Command' {
        It 'Is a cmdlet' {
            (Get-Command Install-ChocolateyScript).CommandType | Should -Be 'Cmdlet'
        }

        It 'Reports that it outputs strings' {
            (Get-Command Install-ChocolateyScript).OutputType.Type | Should -Be ([string])
        }

        It 'Requires a script path' {
            { Install-ChocolateyScript -PackageName 'package' -Path '' } | Should -Throw
        }

        It 'Has an alias with its old name' {
            $command = Get-Command Install-ChocolateyPowerShellCommand
            $command.CommandType | Should -Be 'Alias'
            $command.ResolvedCommand.Name | Should -Be 'Install-ChocolateyScript'
        }
    }

    Context 'Installing a script by its old command name' {
        BeforeAll {
            $scriptPath = Join-Path $TestDrive 'ChocolateyPesterOldNameCommand.ps1'
            Set-Content -Path $scriptPath -Value $scriptContent
            $batchPath = Join-Path $binPath 'ChocolateyPesterOldNameCommand.bat'
            $createdBatchFiles.Add($batchPath)

            Install-ChocolateyPowerShellCommand -PackageName 'package' -PsFileFullPath $scriptPath 6> $null
        }

        It 'Creates the batch file' {
            [System.IO.File]::ReadAllText($batchPath) | Should -BeExactly (Get-ExpectedBatchContent $scriptPath)
        }
    }

    Context 'Running with -WhatIf' {
        BeforeAll {
            $scriptPath = Join-Path $TestDrive 'ChocolateyPesterWhatIfCommand.ps1'
            Set-Content -Path $scriptPath -Value $scriptContent
            $batchPath = Join-Path $binPath 'ChocolateyPesterWhatIfCommand.bat'
            $createdBatchFiles.Add($batchPath)

            $preamble = [scriptblock]::Create("Import-Module '$modulePath'")
            $result = Get-WhatIfResult -Preamble $preamble -Command ([scriptblock]::Create(
                "Install-ChocolateyScript -PackageName 'package' -Path '$scriptPath' -WhatIf"
            ))
        }

        It 'Says it would create the batch file' {
            $result.WhatIf | Should -BeExactly "What if: Performing the operation `"Create batch file to run '$scriptPath'`" on target `"$batchPath`"."
        }

        It 'Does not create the batch file' {
            $batchPath | Should -Not -Exist
        }
    }

    Context 'Running with -WhatIf and a URL' {
        BeforeAll {
            $scriptPath = Join-Path $TestDrive 'whatif-download\ChocolateyPesterWhatIfDownloadedCommand.ps1'
            $batchPath = Join-Path $binPath 'ChocolateyPesterWhatIfDownloadedCommand.bat'
            $createdBatchFiles.Add($batchPath)
            $url = "$($server.Url)/ChocolateyPesterDownloadedCommand.ps1"

            $preamble = [scriptblock]::Create("Import-Module '$modulePath'")
            $result = Get-WhatIfResult -Preamble $preamble -Command ([scriptblock]::Create(
                "try { Install-ChocolateyScript -PackageName 'package' -Path '$scriptPath' -Url '$url' -Checksum '$scriptChecksum' -ChecksumType sha256 -WhatIf } catch { 'Error: ' + `$_ }"
            ))
        }

        It 'Says it would download the script and create the batch file' {
            $result.WhatIf | Should -BeExactly @(
                "What if: Performing the operation `"Download script`" on target `"$scriptPath`"."
                "What if: Performing the operation `"Create batch file to run '$scriptPath'`" on target `"$batchPath`"."
            )
        }

        It 'Does not report an error' {
            $result.Output | Where-Object { $_ -like 'Error:*' } | Should -BeNullOrEmpty
        }

        It 'Does not download the script' {
            Split-Path -Path $scriptPath -Parent | Should -Not -Exist
        }

        It 'Does not create the batch file' {
            $batchPath | Should -Not -Exist
        }
    }

    Context 'Installing a script from the package' {
        BeforeAll {
            $scriptPath = Join-Path $TestDrive 'ChocolateyPesterLocalCommand.ps1'
            Set-Content -Path $scriptPath -Value $scriptContent
            $batchPath = Join-Path $binPath 'ChocolateyPesterLocalCommand.bat'
            $createdBatchFiles.Add($batchPath)

            $result = Invoke-TestPowerShell -ModulePath $modulePath -Command @"
Install-ChocolateyScript -PackageName 'package' -Path '$scriptPath' | ForEach-Object { "Returned:`$_" }
"@
        }

        It 'Says that it is adding the batch file' {
            $result.Output | Should -Contain "Adding $batchPath and pointing it to powershell command $scriptPath"
        }

        It 'Returns nothing' {
            $result.Output | Where-Object { $_ -like 'Returned:*' } | Should -BeNullOrEmpty
        }

        It 'Writes the batch file as ASCII with Windows line endings' {
            [System.IO.File]::ReadAllBytes($batchPath) | Should -Be ([System.Text.Encoding]::ASCII.GetBytes((Get-ExpectedBatchContent $scriptPath)))
        }

        It 'Runs the script with the arguments given to the batch file' {
            & $batchPath one two | Should -Be 'Script ran with [one] [two]'
        }
    }

    Context 'Installing a script by its legacy parameter names and positions' {
        BeforeAll {
            $scriptPath = Join-Path $TestDrive 'ChocolateyPesterAliasCommand.ps1'
            Set-Content -Path $scriptPath -Value $scriptContent
            $batchPath = Join-Path $binPath 'ChocolateyPesterAliasCommand.bat'
            $createdBatchFiles.Add($batchPath)
        }

        It 'Accepts the path as <_>' -ForEach @('PsFileFullPath', 'File', 'FileFullPath') {
            Remove-Item -Path $batchPath -ErrorAction SilentlyContinue
            $parameters = @{ PackageName = 'package'; $_ = $scriptPath }

            Install-ChocolateyScript @parameters 6> $null

            $batchPath | Should -Exist
        }

        It 'Accepts the package name and path by position' {
            Remove-Item -Path $batchPath -ErrorAction SilentlyContinue

            Install-ChocolateyScript 'package' $scriptPath 6> $null

            $batchPath | Should -Exist
        }
    }

    Context 'Installing a script by a relative path' {
        BeforeAll {
            $scriptPath = Join-Path $TestDrive 'ChocolateyPesterRelativeCommand.ps1'
            Set-Content -Path $scriptPath -Value $scriptContent
            $batchPath = Join-Path $binPath 'ChocolateyPesterRelativeCommand.bat'
            $createdBatchFiles.Add($batchPath)

            Push-Location $TestDrive
            try {
                Install-ChocolateyScript -PackageName 'package' -Path '.\ChocolateyPesterRelativeCommand.ps1' 6> $null
            }
            finally {
                Pop-Location
            }
        }

        It 'Points the batch file at the full path of the script' {
            [System.IO.File]::ReadAllText($batchPath) | Should -BeExactly (Get-ExpectedBatchContent $scriptPath)
        }
    }

    Context 'Installing a script from a path with characters that need escaping' {
        BeforeAll {
            $scriptFolder = Join-Path $TestDrive "it's 100% & `$HOME"
            New-Item -ItemType Directory -Path $scriptFolder | Out-Null
            $scriptPath = Join-Path $scriptFolder 'ChocolateyPesterEscapedCommand.ps1'
            Set-Content -LiteralPath $scriptPath -Value $scriptContent
            $batchPath = Join-Path $binPath 'ChocolateyPesterEscapedCommand.bat'
            $createdBatchFiles.Add($batchPath)

            Install-ChocolateyScript -PackageName 'package' -Path $scriptPath 6> $null
        }

        It 'Escapes the single quote and percent sign in the batch file' {
            [System.IO.File]::ReadAllText($batchPath) | Should -BeExactly (Get-ExpectedBatchContent $scriptPath)
        }

        It 'Runs the script when called from PowerShell' {
            & $batchPath one two | Should -Be 'Script ran with [one] [two]'
        }

        It 'Runs the script when called from cmd' {
            cmd.exe /c "`"$batchPath`" one two" | Should -Be 'Script ran with [one] [two]'
        }
    }

    Context 'Installing a script from a path with characters that ASCII cannot represent' {
        BeforeAll {
            # A u with diaeresis, and a typographic single quote which PowerShell treats as a quote.
            $scriptFolder = Join-Path $TestDrive "J$([char]0x00FC)rgen$([char]0x2019)s"
            New-Item -ItemType Directory -Path $scriptFolder | Out-Null
            $scriptPath = Join-Path $scriptFolder 'ChocolateyPesterUnicodeCommand.ps1'
            Set-Content -LiteralPath $scriptPath -Value $scriptContent
            $batchPath = Join-Path $binPath 'ChocolateyPesterUnicodeCommand.bat'
            $createdBatchFiles.Add($batchPath)

            Install-ChocolateyScript -PackageName 'package' -Path $scriptPath 6> $null
        }

        It 'Writes each of those characters as a single question mark' {
            [System.IO.File]::ReadAllText($batchPath) | Should -BeExactly (Get-ExpectedBatchContent ($scriptPath -replace '[^\x00-\x7F]', '?'))
        }

        It 'Runs the script when called from PowerShell' {
            & $batchPath one two | Should -Be 'Script ran with [one] [two]'
        }

        It 'Runs the script when called from cmd' {
            cmd.exe /c "`"$batchPath`" one two" | Should -Be 'Script ran with [one] [two]'
        }
    }

    Context 'Installing a script when the batch file cannot be written' {
        BeforeAll {
            $scriptPath = Join-Path $TestDrive 'ChocolateyPesterReadOnlyCommand.ps1'
            Set-Content -Path $scriptPath -Value $scriptContent
            $batchPath = Join-Path $binPath 'ChocolateyPesterReadOnlyCommand.bat'
            $createdBatchFiles.Add($batchPath)

            $existingContent = 'existing batch file'
            Set-Content -Path $batchPath -Value $existingContent
            (Get-Item -Path $batchPath).IsReadOnly = $true

            $caught = $null
            try {
                Install-ChocolateyScript -PackageName 'package' -Path $scriptPath 6> $null
            }
            catch {
                $caught = $_
            }
        }

        AfterAll {
            (Get-Item -Path $batchPath).IsReadOnly = $false
        }

        It 'Throws a terminating error' {
            $caught | Should -Not -BeNullOrEmpty
            $caught.Exception | Should -BeOfType [System.UnauthorizedAccessException]
        }

        It 'Uses the error id for a batch file that was not written' {
            $caught.FullyQualifiedErrorId | Should -Match '^InstallChocolateyScriptCommandError\.BatchFileNotWritten,'
        }

        It 'Reports it as a write error for the script' {
            $caught.CategoryInfo.Category | Should -Be 'WriteError'
            $caught.TargetObject | Should -BeExactly $scriptPath
        }

        It 'Leaves the existing batch file unchanged' {
            Get-Content -Path $batchPath | Should -BeExactly $existingContent
        }
    }

    Context 'Downloading the script' {
        BeforeAll {
            $scriptPath = Join-Path $TestDrive 'download\ChocolateyPesterDownloadedCommand.ps1'
            $batchPath = Join-Path $binPath 'ChocolateyPesterDownloadedCommand.bat'
            $createdBatchFiles.Add($batchPath)
            $url = "$($server.Url)/ChocolateyPesterDownloadedCommand.ps1"

            $result = Install-ChocolateyScript -PackageName 'package' -Path $scriptPath -Url $url -Checksum $scriptChecksum -ChecksumType sha256 6> $null
        }

        It 'Downloads the script to the path given' {
            [System.IO.File]::ReadAllBytes($scriptPath) | Should -Be $scriptBytes
        }

        It 'Returns the path of the downloaded script' {
            $result | Should -BeExactly $scriptPath
        }

        It 'Points the batch file at the downloaded script' {
            [System.IO.File]::ReadAllText($batchPath) | Should -BeExactly (Get-ExpectedBatchContent $scriptPath)
        }

        It 'Downloads the script when only the 64-bit URL is given' {
            $url64ScriptPath = Join-Path $TestDrive 'download64\ChocolateyPesterDownloaded64Command.ps1'
            $url64BatchPath = Join-Path $binPath 'ChocolateyPesterDownloaded64Command.bat'
            $createdBatchFiles.Add($url64BatchPath)

            $url64Result = Install-ChocolateyScript -PackageName 'package' -Path $url64ScriptPath -Url64Bit $url -Checksum64 $scriptChecksum -ChecksumType64 sha256 6> $null

            $url64Result | Should -BeExactly $url64ScriptPath
            [System.IO.File]::ReadAllBytes($url64ScriptPath) | Should -Be $scriptBytes
            $url64BatchPath | Should -Exist
        }

        It 'Does not create the batch file when the checksum does not match' {
            $badScriptPath = Join-Path $TestDrive 'bad\ChocolateyPesterBadChecksumCommand.ps1'
            $badBatchPath = Join-Path $binPath 'ChocolateyPesterBadChecksumCommand.bat'
            $createdBatchFiles.Add($badBatchPath)

            { Install-ChocolateyScript -PackageName 'package' -Path $badScriptPath -Url $url -Checksum ('0' * 64) -ChecksumType sha256 6> $null } | Should -Throw

            $badBatchPath | Should -Not -Exist
        }
    }

    Context 'Installing for a package with an install directory override' {
        BeforeAll {
            $scriptPath = Join-Path $TestDrive 'ChocolateyPesterOverrideCommand.ps1'
            Set-Content -Path $scriptPath -Value $scriptContent
            $batchPath = Join-Path $binPath 'ChocolateyPesterOverrideCommand.bat'
            $createdBatchFiles.Add($batchPath)

            $result = Invoke-TestPowerShell -ModulePath $modulePath -Command @"
`$env:chocolateyPackageName = 'override-package'
`$env:ChocolateyInstallDirectoryPackage = 'override-package'
Install-ChocolateyScript -PackageName 'override-package' -Path '$scriptPath'
"@
        }

        It 'Warns that the override does not apply' {
            $result.Output | Should -Contain 'WARNING: Install Directory override not available for PowerShell command packages.'
        }

        It 'Still creates the batch file' {
            $batchPath | Should -Exist
        }
    }
}
