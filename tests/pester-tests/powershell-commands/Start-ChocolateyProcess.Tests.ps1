Describe 'Start-ChocolateyProcess helper function tests' -Tags Cmdlets, StartChocolateyProcess {
    BeforeDiscovery {
        # Set during discovery, as the -Skip values of the contexts are read then.
        $isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
    }

    BeforeAll {
        Initialize-ChocolateyTestInstall

        $testLocation = Get-ChocolateyTestLocation
        $modulePath = "$testLocation\helpers\chocolateyInstaller.psm1"
        Import-Module $modulePath

        $cmd = "$env:SystemRoot\System32\cmd.exe"

        # Most tests turn the elevation check off, so they run the same whether or not the tests are elevated.
        $noElevationCheck = @{ Elevated = $false }
    }

    Context 'Command' {
        It 'Is a cmdlet' {
            (Get-Command Start-ChocolateyProcess).CommandType | Should -Be 'Cmdlet'
        }

        It 'Reports that it outputs an integer' {
            (Get-Command Start-ChocolateyProcess).OutputType.Type | Should -Be ([int])
        }

        It 'Has the alias <_>' -ForEach @('Start-ChocolateyProcessAsAdmin', 'Invoke-ChocolateyProcess') {
            $command = Get-Command $_
            $command.CommandType | Should -Be 'Alias'
            $command.ResolvedCommand.Name | Should -Be 'Start-ChocolateyProcess'
        }
    }

    Context 'Running a process as an administrator' -Skip:(-not $isAdmin) {
        BeforeAll {
            $result = Start-ChocolateyProcess -Statements '/c exit 0' -ExeToRun $cmd 3>&1
        }

        It 'Runs the process' {
            $result | Where-Object { $_ -is [int] } | Should -Be 0
        }

        It 'Writes no warnings' {
            $result | Where-Object { $_ -is [System.Management.Automation.WarningRecord] } | Should -BeNullOrEmpty
        }
    }

    Context 'Running a process without administrative rights' -Skip:$isAdmin {
        BeforeAll {
            $markerPath = Join-Path $TestDrive 'not-elevated.txt'

            $caught = $null
            try {
                Start-ChocolateyProcess -Statements "/c echo ran> `"$markerPath`"" -ExeToRun $cmd
            }
            catch {
                $caught = $_
            }
        }

        It 'Throws a terminating error' {
            $caught | Should -Not -BeNullOrEmpty
            $caught.Exception | Should -BeOfType [System.UnauthorizedAccessException]
        }

        It 'Uses the error id for a process that is not elevated' {
            $caught.FullyQualifiedErrorId | Should -Match '^StartChocolateyProcessCommandError\.NotElevated,'
        }

        It 'Does not run the process' {
            $markerPath | Should -Not -Exist
        }
    }

    Context 'Turning off the elevation check with -Elevated:$false' {
        BeforeAll {
            $result = Invoke-TestPowerShell -ModulePath $modulePath -Command @"
Start-ChocolateyProcess -Statements '/c exit 0' -ExeToRun '$cmd' -Elevated:`$false | ForEach-Object { "Returned:`$_" }
"@
        }

        It 'Warns that -Elevated is obsolete' {
            $result.Output | Should -Contain "WARNING: Parameter 'Elevated' is obsolete. To check elevation, use Assert-ChocolateyElevation. The -Elevated parameter will be removed in Chocolatey CLI v3.0."
        }

        It 'Runs the process' {
            $result.Output | Should -Contain 'Returned:0'
        }
    }

    Context 'Keeping the elevation check with -Elevated without administrative rights' -Skip:$isAdmin {
        BeforeAll {
            $caught = $null
            try {
                Start-ChocolateyProcess -Statements '/c exit 0' -ExeToRun $cmd -Elevated 3> $null
            }
            catch {
                $caught = $_
            }
        }

        It 'Throws the error for a process that is not elevated' {
            $caught.FullyQualifiedErrorId | Should -Match '^StartChocolateyProcessCommandError\.NotElevated,'
        }
    }

    Context 'Calling it by an alias' {
        BeforeAll {
            $oldNameResult = Invoke-TestPowerShell -ModulePath $modulePath -Command @"
Start-ChocolateyProcessAsAdmin -Statements '/c exit 0' -ExeToRun '$cmd' -Elevated:`$false | ForEach-Object { "Returned:`$_" }
"@
            $invokeResult = Invoke-TestPowerShell -ModulePath $modulePath -Command @"
Invoke-ChocolateyProcess -Statements '/c exit 0' -ExeToRun '$cmd' -Elevated:`$false | ForEach-Object { "Returned:`$_" }
"@
        }

        It 'Warns that Start-ChocolateyProcessAsAdmin is deprecated and how to check for administrative rights' {
            $oldNameResult.Output | Should -Contain "WARNING: The 'Start-ChocolateyProcessAsAdmin' alias is deprecated and will be removed in a future version. Use 'Start-ChocolateyProcess' to ensure compatibility with future versions of Chocolatey. To check for administrative rights, use 'Assert-ChocolateyElevation' instead of 'Start-ChocolateyProcess'."
        }

        It 'Runs the process by its old name' {
            $oldNameResult.Output | Should -Contain 'Returned:0'
        }

        It 'Does not warn that Invoke-ChocolateyProcess is deprecated' {
            $invokeResult.Output | Where-Object { $_ -like '*alias is deprecated*' } | Should -BeNullOrEmpty
            $invokeResult.Output | Should -Contain 'Returned:0'
        }
    }

    Context 'Checking the exit code' {
        It 'Returns <Expected> for exit code <ExitCode> with valid exit codes <Valid>' -ForEach @(
            @{ ExitCode = 0; Valid = @(0); Expected = 0 }
            @{ ExitCode = 3010; Valid = @(0, 3010); Expected = 3010 }
            @{ ExitCode = 1641; Valid = @(0, 1641); Expected = 1641 }
            @{ ExitCode = 21; Valid = @('0', '21'); Expected = 0 }
        ) {
            Start-ChocolateyProcess -Statements "/c exit $ExitCode" -ExeToRun $cmd -ValidExitCodes $Valid @noElevationCheck 3> $null |
                Should -Be $Expected
        }

        It 'Warns when a valid exit code is not a Chocolatey success code' {
            $warnings = Start-ChocolateyProcess -Statements '/c exit 21' -ExeToRun $cmd -ValidExitCodes 0, 21 @noElevationCheck 3>&1 |
                Where-Object { $_ -is [System.Management.Automation.WarningRecord] } |
                ForEach-Object { $_.Message }

            $warnings | Should -Contain "Exit code '21' was considered valid by script, but not as a Chocolatey success code. Returning '0'."
        }
    }

    Context 'Running a process that fails with a known exit code' {
        BeforeAll {
            $result = Invoke-TestPowerShell -ModulePath $modulePath -Command @"
`$env:chocolateyPackageName = 'example'
try {
    Start-ChocolateyProcess -Statements '/c exit 1603' -ExeToRun '$cmd' -Elevated:`$false
}
catch {
    "ErrorId:`$(`$_.FullyQualifiedErrorId)"
    "Message:`$(`$_.Exception.Message)"
}
finally {
    "ExitCodeVariable:`$env:ChocolateyExitCode"
}
"@
            $msiMessage = "Generic MSI Error. This is a local environment error, not an issue with a package or the MSI itself - it could mean a pending reboot is necessary prior to install or something else (like the same version is already installed). Please see MSI log if available. If not, try again adding '--install-arguments=`"'/l*v c:\example_msi_install.log'`"'. Then search the MSI Log for `"Return Value 3`" and look above that for the error."
        }

        It 'Warns with the explanation of the exit code' {
            $result.Output | Should -Contain "WARNING: $msiMessage"
        }

        It 'Throws with the command, the exit code and its explanation' {
            $result.Output | Should -Contain "Message:Running [`"$cmd`" /c exit 1603] was not successful. Exit code was '1603'. Exit code indicates the following: $msiMessage."
        }

        It 'Uses the error id for an exit code that is not valid' {
            ($result.Output -join "`n") | Should -Match 'ErrorId:StartChocolateyProcessCommandError\.ExitCodeNotValid,'
        }

        It 'Sets the Chocolatey exit code' {
            $result.Output | Should -Contain 'ExitCodeVariable:1603'
        }
    }

    Context 'Running a process that fails with an unknown exit code' {
        BeforeAll {
            $result = Invoke-TestPowerShell -ModulePath $modulePath -Command @"
try {
    Start-ChocolateyProcess -Statements '/c exit 1' -ExeToRun '$cmd' -Elevated:`$false
}
catch {
    "Message:`$(`$_.Exception.Message)"
}
"@
        }

        It 'Points to the log' {
            $result.Output | Should -Contain "Message:Running [`"$cmd`" /c exit 1] was not successful. Exit code was '1'. See log for possible error messages."
        }
    }

    Context 'Reporting the output of the process' {
        BeforeAll {
            $result = Invoke-TestPowerShell -ModulePath $modulePath -Command @"
`$ErrorActionPreference = 'Stop'
Start-ChocolateyProcess -Statements '/c "echo standard output&& echo standard error 1>&2"' -ExeToRun '$cmd' -Elevated:`$false -Verbose | ForEach-Object { "Returned:`$_" }
"@
        }

        It 'Writes standard output to the verbose stream' {
            $result.Output | Should -Contain 'standard output'
        }

        It 'Writes standard error to the host' {
            $result.Output | Where-Object { $_ -like 'standard error*' } | Should -Not -BeNullOrEmpty
        }

        It 'Does not fail because of standard error' {
            $result.Output | Should -Contain 'Returned:0'
        }
    }

    Context 'Choosing the working directory' {
        BeforeAll {
            $currentFolder = New-Item -Path (Join-Path $TestDrive 'current') -ItemType Directory
            $explicitFolder = New-Item -Path (Join-Path $TestDrive 'explicit') -ItemType Directory

            Push-Location $currentFolder.FullName
            try {
                $defaultOutput = Start-ChocolateyProcess -Statements '/c cd' -ExeToRun $cmd @noElevationCheck -Verbose 4>&1 3> $null
                $explicitOutput = Start-ChocolateyProcess -Statements '/c cd' -ExeToRun $cmd -WorkingDirectory $explicitFolder.FullName @noElevationCheck -Verbose 4>&1 3> $null
            }
            finally {
                Pop-Location
            }

            function Get-VerboseMessages {
                param($Output)

                $Output | Where-Object { $_ -is [System.Management.Automation.VerboseRecord] } | ForEach-Object { $_.Message }
            }
        }

        It 'Uses the current location by default' {
            Get-VerboseMessages $defaultOutput | Should -Contain $currentFolder.FullName
        }

        It 'Uses the working directory given' {
            Get-VerboseMessages $explicitOutput | Should -Contain $explicitFolder.FullName
        }
    }

    Context 'Running PowerShell statements' {
        BeforeAll {
            $markerPath = Join-Path $TestDrive 'powershell-statements.txt'

            $result = Start-ChocolateyProcess -Statements "Set-Content -Path '$markerPath' -Value 'ran'" -NoSleep @noElevationCheck 3> $null
        }

        It 'Runs the statements with PowerShell' {
            Get-Content -Path $markerPath | Should -Be 'ran'
        }

        It 'Returns the exit code' {
            $result | Should -Be 0
        }
    }

    Context 'Running an executable that is not given by its full path' {
        BeforeAll {
            $warnings = Start-ChocolateyProcess -Statements '/c exit 0' -ExeToRun 'cmd.exe' @noElevationCheck 3>&1 |
                Where-Object { $_ -is [System.Management.Automation.WarningRecord] } |
                ForEach-Object { $_.Message }
        }

        It 'Warns that it may not be able to find it' {
            $warnings | Should -Contain "May not be able to find 'cmd.exe'. Please use full path for executables."
        }
    }

    Context 'Running a file that was downloaded as text' {
        BeforeAll {
            $fakeExe = Join-Path $TestDrive 'downloaded.exe'
            Set-Content -Path $fakeExe -Value 'not an executable'
            Set-Content -Path "$fakeExe.istext" -Value 'downloaded.exe is of content type text/html'

            $result = Invoke-TestPowerShell -ModulePath $modulePath -Command @"
try {
    Start-ChocolateyProcess -Statements '' -ExeToRun '$fakeExe' -Elevated:`$false
}
catch {
    "ErrorId:`$(`$_.FullyQualifiedErrorId)"
    "Message:`$(`$_.Exception.Message)"
}
finally {
    "ExitCodeVariable:`$env:ChocolateyExitCode"
}
"@
        }

        It 'Throws that the file is a text file' {
            $result.Output | Should -Contain "Message:The file was a text file but is attempting to be run as an executable - '$fakeExe'"
        }

        It 'Uses the error id for a text file' {
            ($result.Output -join "`n") | Should -Match 'ErrorId:StartChocolateyProcessCommandError\.FileIsText,'
        }

        It 'Sets the Chocolatey exit code to 4' {
            $result.Output | Should -Contain 'ExitCodeVariable:4'
        }
    }

    Context 'Passing sensitive statements' {
        BeforeAll {
            $result = Invoke-TestPowerShell -ModulePath $modulePath -DebugOutput -Command @"
Start-ChocolateyProcess -Statements '/c echo' -ExeToRun '$cmd' -SensitiveStatements 'TopSecretValue' -Elevated:`$false -Verbose
"@
        }

        It 'Says that sensitive arguments were added' {
            $result.Output | Should -Contain 'Sensitive arguments have been passed. Adding to arguments.'
        }

        It 'Passes them to the process' {
            $result.Output | Should -Contain 'TopSecretValue'
        }

        It 'Does not write them to the debug log' {
            $result.Output | Where-Object { $_ -like 'DEBUG:*TopSecretValue*' } | Should -BeNullOrEmpty
        }
    }

    Context 'Passing the statements and executable by position' {
        BeforeAll {
            $result = Start-ChocolateyProcess '/c exit 3010' $cmd -ValidExitCodes 0, 3010 @noElevationCheck 3> $null
        }

        It 'Runs the process' {
            $result | Should -Be 3010
        }
    }
}
