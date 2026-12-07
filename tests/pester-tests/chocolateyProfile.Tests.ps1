Import-Module helpers/common-helpers
Import-Module "$env:ChocolateyInstall\helpers\chocolateyProfile.psm1"

Describe "Chocolatey Profile" -Tag Chocolatey, Profile, Environment {
    # Because we're not modifying the install in any way, there is no need to Initialize-ChocolateyTestInstall
    BeforeDiscovery {
        $isLicensed = Test-PackageIsEqualOrHigher "chocolatey.extension" "0.0.0"

        $licenseFile = "$env:ChocolateyInstall\license\chocolatey.license.xml"
        $licenseType = if (Test-Path $licenseFile) { ([xml](Get-Content -Path $licenseFile)).license.type }
        $notBusiness = 'Business', 'BusinessTrial' -notcontains $licenseType
        $licenseFileExists = Test-Path $licenseFile

        $configFile = "$env:ChocolateyInstall\config\chocolatey.config"
        $previewFeaturesEnabled = $false
        if (Test-Path $configFile) {
            $previewFeaturesEnabled = $null -ne (([xml](Get-Content -Path $configFile)).chocolatey.features.feature | Where-Object { $_.name -eq 'allowPreviewFeatures' -and $_.enabled -eq 'true' })
        }

        $ExportNotPresent = $true
        if (Test-ChocolateyVersionEqualOrHigherThan -Version "0.10.16-beta") {
            $ExportNotPresent = $false
        }
    }

    Context "Tab Completion" -Tag TabCompletions {
        BeforeAll {
            Initialize-ChocolateyTestInstall

            # These are needed in order to test the tab completions for some
            # Chocolatey operations
            $null = Invoke-Choco pin add --name="chocolatey"

            $null = Invoke-Choco apikey add --source "https://test.com/api/add/" --api-key "test-api-key"

            $null = Invoke-Choco install upgradepackage --version 1.0.0 --confirm

            New-ChocolateyInstallSnapshot
        }
        It "Should list completions for all Top Level Commands, sorted alphabetically, but not aliases or unpackself" {
            $Command = "choco "
            $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

            $sortedCompletions = $Completions | Sort-Object -Property { $_ -replace '[^a-z](.*$)', '$1--' }
            $differences = Compare-Object -ReferenceObject $sortedCompletions -DifferenceObject $Completions -SyncWindow 0
            $differences | Should -BeNullOrEmpty -Because ($differences | Format-Table | Out-String)

            # These are not provided by tab completion as they are either command aliases or not intended to be used
            # by end-users.
            $missingFromTabCompletion = @(
                'features'
                'find'
                'setapikey'
                'sources'
                'synchronize'
                'templates'
                'unpackself'
            )

            # Fail the test if any choco command listed by `choco --help` isn't either in the missing list or the
            # tab completion.
            $unaccountedForCommands = @(choco --help) -match " \* \w+ -" -replace " \* (?<Command>\w+) -.+", '${Command}' |
                Where-Object { $_ -notin $missingFromTabCompletion } |
                Where-Object { $_ -notin $Completions }

            $unaccountedForCommands | Should -HaveCount 0 -Because "expected all un-excluded commands to be present in tab completion, but the following were missing: $($unaccountedForCommands -join ', ')"
        }

        It "Should correctly complete partial completions" -Skip:$ExportNotPresent {
            $Command = "choco ex"
            [array]$Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

            $Completions[0] | Should -Be "export"
        }

        It "Should list completions for apikey" {
            $Command = "choco apikey "
            $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

            $becauseCompletions = ($Completions -Join ", ")

            $Completions[0] | Should -Be "add" -Because $becauseCompletions
            $Completions[1] | Should -Be "list" -Because $becauseCompletions
            $Completions[2] | Should -Be "remove" -Because $becauseCompletions
            $Completions | Should -Contain "--source=''" -Because $becauseCompletions
            $Completions | Should -Contain "--api-key=''" -Because $becauseCompletions
        }

        It "Should list completions for cache" {
            $Command = "choco cache "
            $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

            $becauseCompletions = ($Completions -Join ", ")

            $Completions[0] | Should -Be "list" -Because $becauseCompletions
            $Completions[1] | Should -Be "remove" -Because $becauseCompletions
            $Completions | Should -Contain "--expired" -Because $becauseCompletions
        }

        It "Should list completions for config" {
            $Command = "choco config "
            $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

            $becauseCompletions = ($Completions -Join ", ")

            $Completions[0] | Should -Be "get" -Because $becauseCompletions
            $Completions[1] | Should -Be "list" -Because $becauseCompletions
            $Completions[2] | Should -Be "set" -Because $becauseCompletions
            $Completions[3] | Should -Be "unset" -Because $becauseCompletions
            $Completions | Should -Contain "--name=''" -Because $becauseCompletions
            $Completions | Should -Contain "--value=''" -Because $becauseCompletions
        }

        It "Should list completions for download (Licensed)" -Skip:(!$isLicensed) {
            $Command = "choco download "
            $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

            $becauseCompletions = ($Completions -Join ", ")

            $Completions | Should -Contain "--allow-empty-checksums" -Because $becauseCompletions
            $Completions | Should -Contain "--allow-empty-checksums-secure" -Because $becauseCompletions
            $Completions | Should -Contain "--cert=''" -Because $becauseCompletions
            $Completions | Should -Contain "--certpassword=''" -Because $becauseCompletions
            $Completions | Should -Contain "--disable-repository-optimizations" -Because $becauseCompletions
            $Completions | Should -Contain "--ignore-checksums" -Because $becauseCompletions
            $Completions | Should -Contain "--ignore-dependencies" -Because $becauseCompletions
            $Completions | Should -Contain "--ignore-dependencies-from-source=''" -Because $becauseCompletions
            $Completions | Should -Contain "--ignore-unfound" -Because $becauseCompletions
            $Completions | Should -Contain "--installed-packages" -Because $becauseCompletions
            $Completions | Should -Contain "--output-directory=''" -Because $becauseCompletions
            $Completions | Should -Contain "--password=''" -Because $becauseCompletions
            $Completions | Should -Contain "--prerelease" -Because $becauseCompletions
            $Completions | Should -Contain "--require-checksums" -Because $becauseCompletions
            $Completions | Should -Contain "--source=''" -Because $becauseCompletions
            $Completions | Should -Contain "--user=''" -Because $becauseCompletions
            $Completions | Should -Contain "--version=''" -Because $becauseCompletions
        }

        It "Should list internalize and virus check completions for download (Business)" -Skip:$notBusiness {
            $Command = "choco download "
            $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

            $becauseCompletions = ($Completions -Join ", ")

            $Completions | Should -Contain "--append-use-original-location" -Because $becauseCompletions
            $Completions | Should -Contain "--download-location=''" -Because $becauseCompletions
            $Completions | Should -Contain "--internalize" -Because $becauseCompletions
            $Completions | Should -Contain "--internalize-all-urls" -Because $becauseCompletions
            $Completions | Should -Contain "--resources-location=''" -Because $becauseCompletions
            $Completions | Should -Contain "--skip-download-cache" -Because $becauseCompletions
            $Completions | Should -Contain "--skip-virus-check" -Because $becauseCompletions
            $Completions | Should -Contain "--use-download-cache" -Because $becauseCompletions
            $Completions | Should -Contain "--virus-check" -Because $becauseCompletions
            $Completions | Should -Contain "--virus-positives-minimum=''" -Because $becauseCompletions
        }

        It "Should not list internalize or virus check completions for download without a Business license" -Skip:(!$licenseFileExists -or !$notBusiness) {
            $Command = "choco download "
            $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

            $becauseCompletions = ($Completions -Join ", ")

            $Completions | Should -Not -Contain "--append-use-original-location" -Because $becauseCompletions
            $Completions | Should -Not -Contain "--download-location=''" -Because $becauseCompletions
            $Completions | Should -Not -Contain "--internalize" -Because $becauseCompletions
            $Completions | Should -Not -Contain "--internalize-all-urls" -Because $becauseCompletions
            $Completions | Should -Not -Contain "--resources-location=''" -Because $becauseCompletions
            $Completions | Should -Not -Contain "--skip-download-cache" -Because $becauseCompletions
            $Completions | Should -Not -Contain "--skip-virus-check" -Because $becauseCompletions
            $Completions | Should -Not -Contain "--use-download-cache" -Because $becauseCompletions
            $Completions | Should -Not -Contain "--virus-check" -Because $becauseCompletions
            $Completions | Should -Not -Contain "--virus-positives-minimum=''" -Because $becauseCompletions
        }

        It "Should list Package Instances completions for <_> (Business)" -Skip:$notBusiness -ForEach @('info', 'install', 'pin', 'uninstall', 'upgrade') {
            $Command = "choco $_ "
            $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

            $Completions | Should -Contain "--instance=''" -Because ($Completions -Join ", ")
        }

        It "Should list --include-instances completion for <_> (Business)" -Skip:$notBusiness -ForEach @('download', 'export', 'list', 'optimize', 'outdated', 'pin', 'upgrade') {
            $Command = "choco $_ "
            $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

            $Completions | Should -Contain "--include-instances" -Because ($Completions -Join ", ")
        }

        It "Should not list Package Instances completions for <_> without a Business license" -Skip:(!$notBusiness) -ForEach @('info', 'install', 'list', 'outdated', 'pin', 'uninstall', 'upgrade') {
            $Command = "choco $_ "
            $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

            $Completions | Should -Not -Contain "--instance=''" -Because ($Completions -Join ", ")
            $Completions | Should -Not -Contain "--include-instances" -Because ($Completions -Join ", ")
        }

        It "Should list --reason completion for <_> (Business)" -Skip:$notBusiness -ForEach @('install', 'pin', 'upgrade') {
            $Command = "choco $_ "
            $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

            $Completions | Should -Contain "--reason=''" -Because ($Completions -Join ", ")
        }

        It "Should not list --reason completion for <_> without a Business license" -Skip:(!$notBusiness) -ForEach @('install', 'pin', 'upgrade') {
            $Command = "choco $_ "
            $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

            $Completions | Should -Not -Contain "--reason=''" -Because ($Completions -Join ", ")
        }

        It "Should list --from-programs-and-features completion for uninstall (Licensed)" -Skip:(!$licenseFileExists) {
            $Command = "choco uninstall "
            $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

            $Completions | Should -Contain "--from-programs-and-features" -Because ($Completions -Join ", ")
        }

        It "Should not list --from-programs-and-features completion for uninstall without a license" -Skip:$licenseFileExists {
            $Command = "choco uninstall "
            $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

            $Completions | Should -Not -Contain "--from-programs-and-features" -Because ($Completions -Join ", ")
        }

        It "Should list --use-self-service completion for <_> (Business)" -Skip:$notBusiness -ForEach @('cache', 'download', 'info', 'install', 'list', 'new', 'optimize', 'outdated', 'pin', 'push', 'search', 'sync', 'uninstall', 'upgrade') {
            $Command = "choco $_ "
            $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

            $Completions | Should -Contain "--use-self-service" -Because ($Completions -Join ", ")
        }

        It "Should not list --use-self-service completion for <_> without a Business license" -Skip:(!$notBusiness) -ForEach @('cache', 'download', 'info', 'install', 'list', 'new', 'optimize', 'outdated', 'pin', 'push', 'search', 'sync', 'uninstall', 'upgrade') {
            $Command = "choco $_ "
            $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

            $Completions | Should -Not -Contain "--use-self-service" -Because ($Completions -Join ", ")
        }

        It "Should list convert as a command when preview features are enabled (Business)" -Skip:($notBusiness -or !$previewFeaturesEnabled) {
            $Command = "choco "
            $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

            $Completions | Should -Contain "convert" -Because ($Completions -Join ", ")
        }

        It "Should not list convert as a command when preview features are disabled" -Skip:$previewFeaturesEnabled {
            $Command = "choco "
            $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

            $Completions | Should -Not -Contain "convert" -Because ($Completions -Join ", ")
        }

        It "Should list completions for export" -Skip:$ExportNotPresent {
            $Command = "choco export "
            $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

            $becauseCompletions = ($Completions -Join ", ")

            $Completions[0] | Should -Be "--include-version" -Because $becauseCompletions
            $Completions[1] | Should -Be "--output-file-path=''" -Because $becauseCompletions
        }

        It "Should list completions for feature" {
            $Command = "choco feature "
            $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

            $becauseCompletions = ($Completions -Join ", ")

            $Completions[0] | Should -Be "disable" -Because $becauseCompletions
            $Completions[1] | Should -Be "enable" -Because $becauseCompletions
            $Completions[2] | Should -Be "get" -Because $becauseCompletions
            $Completions[3] | Should -Be "list" -Because $becauseCompletions
            $Completions | Should -Contain "--name=''" -Because $becauseCompletions
        }

        It "Should list completions for info" {
            $Command = "choco info "
            $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

            $becauseCompletions = ($Completions -Join ", ")

            $Completions | Should -Contain "--cert=''" -Because $becauseCompletions
            $Completions | Should -Contain "--certpassword=''" -Because $becauseCompletions
            $Completions | Should -Contain "--disable-repository-optimizations" -Because $becauseCompletions
            $Completions | Should -Contain "--include-configured-sources" -Because $becauseCompletions
            $Completions | Should -Contain "--local-only" -Because $becauseCompletions
            $Completions | Should -Contain "--password=''" -Because $becauseCompletions
            $Completions | Should -Contain "--prerelease" -Because $becauseCompletions
            $Completions | Should -Contain "--source=''" -Because $becauseCompletions
            $Completions | Should -Contain "--user=''" -Because $becauseCompletions
            $Completions | Should -Contain "--version=''" -Because $becauseCompletions
        }

        It "Should list completions for install" {
            $Command = "choco install "
            $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

            $becauseCompletions = ($Completions -Join ", ")

            $Completions | Should -Contain "--allow-downgrade" -Because $becauseCompletions
            $Completions | Should -Contain "--allow-empty-checksums" -Because $becauseCompletions
            $Completions | Should -Contain "--allow-empty-checksums-secure" -Because $becauseCompletions
            $Completions | Should -Contain "--apply-args-to-dependencies" -Because $becauseCompletions
            $Completions | Should -Contain "--apply-package-parameters-to-dependencies" -Because $becauseCompletions
            $Completions | Should -Contain "--cert=''" -Because $becauseCompletions
            $Completions | Should -Contain "--certpassword=''" -Because $becauseCompletions
            $Completions | Should -Contain "--disable-repository-optimizations" -Because $becauseCompletions
            $Completions | Should -Contain "--download-checksum=''" -Because $becauseCompletions
            $Completions | Should -Contain "--download-checksum-type=''" -Because $becauseCompletions
            $Completions | Should -Contain "--download-checksum-x64=''" -Because $becauseCompletions
            $Completions | Should -Contain "--download-checksum-type-x64=''" -Because $becauseCompletions
            $Completions | Should -Contain "--exit-when-reboot-detected" -Because $becauseCompletions
            $Completions | Should -Contain "--force-dependencies" -Because $becauseCompletions
            $Completions | Should -Contain "--forcex86" -Because $becauseCompletions
            $Completions | Should -Contain "--ignore-checksums" -Because $becauseCompletions
            $Completions | Should -Contain "--ignore-dependencies" -Because $becauseCompletions
            $Completions | Should -Contain "--ignore-detected-reboot" -Because $becauseCompletions
            $Completions | Should -Contain "--ignore-package-exit-codes" -Because $becauseCompletions
            $Completions | Should -Contain "--include-configured-sources" -Because $becauseCompletions
            $Completions | Should -Contain "--install-arguments=''" -Because $becauseCompletions
            $Completions | Should -Contain "--not-silent" -Because $becauseCompletions
            $Completions | Should -Contain "--override-arguments" -Because $becauseCompletions
            $Completions | Should -Contain "--package-parameters=''" -Because $becauseCompletions
            $Completions | Should -Contain "--password=''" -Because $becauseCompletions
            $Completions | Should -Contain "--pin" -Because $becauseCompletions
            $Completions | Should -Contain "--prerelease" -Because $becauseCompletions
            $Completions | Should -Contain "--require-checksums" -Because $becauseCompletions
            $Completions | Should -Contain "--skip-hooks" -Because $becauseCompletions
            $Completions | Should -Contain "--skip-scripts" -Because $becauseCompletions
            $Completions | Should -Contain "--source=''" -Because $becauseCompletions
            $Completions | Should -Contain "--stop-on-first-failure" -Because $becauseCompletions
            $Completions | Should -Contain "--use-package-exit-codes" -Because $becauseCompletions
            $Completions | Should -Contain "--user=''" -Because $becauseCompletions
            $Completions | Should -Contain "--version=''" -Because $becauseCompletions
        }

        It "Should list completions for license" {
            $Command = "choco license "
            $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

            $becauseCompletions = ($Completions -Join ", ")

            $Completions[0] | Should -Be "info" -Because $becauseCompletions
            $Completions | Should -Contain "--accept-license" -Because $becauseCompletions
        }

        It "Should list completions for list" {
            $Command = "choco list "
            $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

            $becauseCompletions = ($Completions -Join ", ")

            $Completions | Should -Contain "--by-id-only" -Because $becauseCompletions
            $Completions | Should -Contain "--by-tag-only" -Because $becauseCompletions
            $Completions | Should -Contain "--detail" -Because $becauseCompletions
            $Completions | Should -Contain "--exact" -Because $becauseCompletions
            $Completions | Should -Contain "--id-only" -Because $becauseCompletions
            $Completions | Should -Contain "--id-starts-with" -Because $becauseCompletions
            $Completions | Should -Contain "--ignore-pinned" -Because $becauseCompletions
            $Completions | Should -Contain "--include-programs" -Because $becauseCompletions
            $Completions | Should -Contain "--page=''" -Because $becauseCompletions
            $Completions | Should -Contain "--page-size=''" -Because $becauseCompletions
            $Completions | Should -Contain "--prerelease" -Because $becauseCompletions
            $Completions | Should -Contain "--source=''" -Because $becauseCompletions
            $Completions | Should -Contain "--version=''" -Because $becauseCompletions
        }

        It "Should list completions for new" {
            $Command = "choco new "
            $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

            $becauseCompletions = ($Completions -Join ", ")

            $Completions | Should -Contain "--automaticpackage" -Because $becauseCompletions
            $Completions | Should -Contain "--maintainer=''" -Because $becauseCompletions
            $Completions | Should -Contain "--name=''" -Because $becauseCompletions
            $Completions | Should -Contain "--output-directory=''" -Because $becauseCompletions
            $Completions | Should -Contain "--template=''" -Because $becauseCompletions
            $Completions | Should -Contain "--use-built-in-template" -Because $becauseCompletions
            $Completions | Should -Contain "--version=''" -Because $becauseCompletions
        }

        It "Should list download checksum and file completions for new (Licensed)" -Skip:(!$licenseFileExists) {
            $Command = "choco new "
            $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

            $becauseCompletions = ($Completions -Join ", ")

            $Completions | Should -Contain "--download-checksum=''" -Because $becauseCompletions
            $Completions | Should -Contain "--download-checksum-x64=''" -Because $becauseCompletions
            $Completions | Should -Contain "--download-checksum-type=''" -Because $becauseCompletions
            $Completions | Should -Contain "--file=''" -Because $becauseCompletions
            $Completions | Should -Contain "--file64=''" -Because $becauseCompletions
            $Completions | Should -Contain "--url=''" -Because $becauseCompletions
            $Completions | Should -Contain "--url64=''" -Because $becauseCompletions
        }

        It "Should not list download checksum or file completions for new without a license" -Skip:$licenseFileExists {
            $Command = "choco new "
            $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

            $becauseCompletions = ($Completions -Join ", ")

            $Completions | Should -Not -Contain "--download-checksum=''" -Because $becauseCompletions
            $Completions | Should -Not -Contain "--download-checksum-x64=''" -Because $becauseCompletions
            $Completions | Should -Not -Contain "--download-checksum-type=''" -Because $becauseCompletions
            $Completions | Should -Not -Contain "--file=''" -Because $becauseCompletions
            $Completions | Should -Not -Contain "--file64=''" -Because $becauseCompletions
            $Completions | Should -Not -Contain "--url=''" -Because $becauseCompletions
            $Completions | Should -Not -Contain "--url64=''" -Because $becauseCompletions
        }

        It "Should list completions for outdated" {
            $Command = "choco outdated "
            $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

            $becauseCompletions = ($Completions -Join ", ")

            $Completions | Should -Contain "--cert=''" -Because $becauseCompletions
            $Completions | Should -Contain "--certpassword=''" -Because $becauseCompletions
            $Completions | Should -Contain "--disable-repository-optimizations" -Because $becauseCompletions
            $Completions | Should -Contain "--ignore-pinned" -Because $becauseCompletions
            $Completions | Should -Contain "--ignore-unfound" -Because $becauseCompletions
            $Completions | Should -Contain "--include-configured-sources" -Because $becauseCompletions
            $Completions | Should -Contain "--password=''" -Because $becauseCompletions
            $Completions | Should -Contain "--prerelease" -Because $becauseCompletions
            $Completions | Should -Contain "--source=''" -Because $becauseCompletions
            $Completions | Should -Contain "--user=''" -Because $becauseCompletions
        }

        It "Should list completions for pack" {
            $Command = "choco pack "
            $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

            $becauseCompletions = ($Completions -Join ", ")

            $Completions | Should -Contain "--output-directory=''" -Because $becauseCompletions
            $Completions | Should -Contain "--version=''" -Because $becauseCompletions
        }

        It "Should list completions for pin" {
            $Command = "choco pin "
            $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

            $becauseCompletions = ($Completions -Join ", ")

            $Completions[0] | Should -Be "add" -Because $becauseCompletions
            $Completions[1] | Should -Be "list" -Because $becauseCompletions
            $Completions[2] | Should -Be "remove" -Because $becauseCompletions
            $Completions | Should -Contain "--name=''" -Because $becauseCompletions
            $Completions | Should -Contain "--version=''" -Because $becauseCompletions
        }

        It "Should list completions for push" {
            $Command = "choco push "
            $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

            $becauseCompletions = ($Completions -Join ", ")

            $Completions | Should -Contain "--api-key=''" -Because $becauseCompletions
            $Completions | Should -Contain "--source=''" -Because $becauseCompletions
        }

        It "Should list completions for push (Business)" -Skip:$notBusiness {
            $Command = "choco push "
            $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

            $becauseCompletions = ($Completions -Join ", ")

            $Completions | Should -Contain "--client-code=''" -Because $becauseCompletions
            $Completions | Should -Contain "--endpoint=''" -Because $becauseCompletions
            $Completions | Should -Contain "--redirect-url=''" -Because $becauseCompletions
            $Completions | Should -Contain "--skip-cleanup" -Because $becauseCompletions
        }

        It "Should list completions for rule" {
            $Command = "choco rule "
            $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

            $becauseCompletions = ($Completions -Join ", ")

            $Completions[0] | Should -Be "get" -Because $becauseCompletions
            $Completions[1] | Should -Be "list" -Because $becauseCompletions
            $Completions | Should -Contain "--name=''" -Because $becauseCompletions
        }

        It "Should list completions for search" {
            $Command = "choco search "
            $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

            $becauseCompletions = ($Completions -Join ", ")

            $Completions | Should -Contain "--all-versions" -Because $becauseCompletions
            $Completions | Should -Contain "--approved-only" -Because $becauseCompletions
            $Completions | Should -Contain "--by-id-only" -Because $becauseCompletions
            $Completions | Should -Contain "--by-tag-only" -Because $becauseCompletions
            $Completions | Should -Contain "--cert=''" -Because $becauseCompletions
            $Completions | Should -Contain "--certpassword=''" -Because $becauseCompletions
            $Completions | Should -Contain "--detail" -Because $becauseCompletions
            $Completions | Should -Contain "--disable-repository-optimizations" -Because $becauseCompletions
            $Completions | Should -Contain "--download-cache-only" -Because $becauseCompletions
            $Completions | Should -Contain "--exact" -Because $becauseCompletions
            $Completions | Should -Contain "--id-only" -Because $becauseCompletions
            $Completions | Should -Contain "--id-starts-with" -Because $becauseCompletions
            $Completions | Should -Contain "--include-configured-sources" -Because $becauseCompletions
            $Completions | Should -Contain "--include-programs" -Because $becauseCompletions
            $Completions | Should -Contain "--not-broken" -Because $becauseCompletions
            $Completions | Should -Contain "--order-by-popularity" -Because $becauseCompletions
            $Completions | Should -Contain "--page=''" -Because $becauseCompletions
            $Completions | Should -Contain "--page-size=''" -Because $becauseCompletions
            $Completions | Should -Contain "--password=''" -Because $becauseCompletions
            $Completions | Should -Contain "--prerelease" -Because $becauseCompletions
            $Completions | Should -Contain "--source=''" -Because $becauseCompletions
            $Completions | Should -Contain "--user=''" -Because $becauseCompletions
            $Completions | Should -Contain "--version=''" -Because $becauseCompletions
        }

        It "Should list completions for source" {
            $Command = "choco source "
            $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

            $becauseCompletions = ($Completions -Join ", ")

            $Completions[0] | Should -Be "add" -Because $becauseCompletions
            $Completions[1] | Should -Be "disable" -Because $becauseCompletions
            $Completions[2] | Should -Be "enable" -Because $becauseCompletions
            $Completions[3] | Should -Be "list" -Because $becauseCompletions
            $Completions[4] | Should -Be "remove" -Because $becauseCompletions
            $Completions | Should -Contain "--admin-only" -Because $becauseCompletions
            $Completions | Should -Contain "--allow-self-service" -Because $becauseCompletions
            $Completions | Should -Contain "--bypass-proxy" -Because $becauseCompletions
            $Completions | Should -Contain "--cert=''" -Because $becauseCompletions
            $Completions | Should -Contain "--certpassword=''" -Because $becauseCompletions
            $Completions | Should -Contain "--name=''" -Because $becauseCompletions
            $Completions | Should -Contain "--password=''" -Because $becauseCompletions
            $Completions | Should -Contain "--priority=''" -Because $becauseCompletions
            $Completions | Should -Contain "--source=''" -Because $becauseCompletions
            $Completions | Should -Contain "--user=''" -Because $becauseCompletions
        }

        It "Should list completions for support" {
            $Command = "choco support "
            $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

            $becauseCompletions = ($Completions -Join ", ")

            $Completions | Should -Contain "--accept-license" -Because $becauseCompletions
        }

        It "Should list completions for template" {
            $Command = "choco template "
            $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

            $becauseCompletions = ($Completions -Join ", ")

            $Completions[0] | Should -Be "info" -Because $becauseCompletions
            $Completions[1] | Should -Be "list" -Because $becauseCompletions
            $Completions | Should -Contain "--name=''" -Because $becauseCompletions
        }

        It "Should list completions for uninstall" {
            $Command = "choco uninstall "
            $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

            $becauseCompletions = ($Completions -Join ", ")

            $Completions | Should -Contain "--all-versions" -Because $becauseCompletions
            $Completions | Should -Contain "--apply-args-to-dependencies" -Because $becauseCompletions
            $Completions | Should -Contain "--apply-package-parameters-to-dependencies" -Because $becauseCompletions
            $Completions | Should -Contain "--exit-when-reboot-detected" -Because $becauseCompletions
            $Completions | Should -Contain "--fail-on-autouninstaller" -Because $becauseCompletions
            $Completions | Should -Contain "--force-dependencies" -Because $becauseCompletions
            $Completions | Should -Contain "--ignore-autouninstaller-failure" -Because $becauseCompletions
            $Completions | Should -Contain "--ignore-detected-reboot" -Because $becauseCompletions
            $Completions | Should -Contain "--ignore-package-exit-codes" -Because $becauseCompletions
            $Completions | Should -Contain "--not-silent" -Because $becauseCompletions
            $Completions | Should -Contain "--override-arguments" -Because $becauseCompletions
            $Completions | Should -Contain "--package-parameters=''" -Because $becauseCompletions
            $Completions | Should -Contain "--skip-autouninstaller" -Because $becauseCompletions
            $Completions | Should -Contain "--skip-hooks" -Because $becauseCompletions
            $Completions | Should -Contain "--skip-scripts" -Because $becauseCompletions
            $Completions | Should -Contain "--source=''" -Because $becauseCompletions
            $Completions | Should -Contain "--stop-on-first-failure" -Because $becauseCompletions
            $Completions | Should -Contain "--uninstall-arguments=''" -Because $becauseCompletions
            $Completions | Should -Contain "--use-autouninstaller" -Because $becauseCompletions
            $Completions | Should -Contain "--use-package-exit-codes" -Because $becauseCompletions
            $Completions | Should -Contain "--version=''" -Because $becauseCompletions
        }

        It "Should list completions for upgrade" {
            $Command = "choco upgrade "
            $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

            $becauseCompletions = ($Completions -Join ", ")

            $Completions | Should -Contain "--allow-downgrade" -Because $becauseCompletions
            $Completions | Should -Contain "--allow-empty-checksums" -Because $becauseCompletions
            $Completions | Should -Contain "--allow-empty-checksums-secure" -Because $becauseCompletions
            $Completions | Should -Contain "--apply-args-to-dependencies" -Because $becauseCompletions
            $Completions | Should -Contain "--apply-package-parameters-to-dependencies" -Because $becauseCompletions
            $Completions | Should -Contain "--cert=''" -Because $becauseCompletions
            $Completions | Should -Contain "--certpassword=''" -Because $becauseCompletions
            $Completions | Should -Contain "--disable-repository-optimizations" -Because $becauseCompletions
            $Completions | Should -Contain "--download-checksum=''" -Because $becauseCompletions
            $Completions | Should -Contain "--download-checksum-x64=''" -Because $becauseCompletions
            $Completions | Should -Contain "--download-checksum-type=''" -Because $becauseCompletions
            $Completions | Should -Contain "--download-checksum-type-x64=''" -Because $becauseCompletions
            $Completions | Should -Contain "--except=''" -Because $becauseCompletions
            $Completions | Should -Contain "--exclude-prerelease" -Because $becauseCompletions
            $Completions | Should -Contain "--exit-when-reboot-detected" -Because $becauseCompletions
            $Completions | Should -Contain "--fail-on-not-installed" -Because $becauseCompletions
            $Completions | Should -Contain "--fail-on-unfound" -Because $becauseCompletions
            $Completions | Should -Contain "--forcex86" -Because $becauseCompletions
            $Completions | Should -Contain "--ignore-checksums" -Because $becauseCompletions
            $Completions | Should -Contain "--ignore-dependencies" -Because $becauseCompletions
            $Completions | Should -Contain "--ignore-detected-reboot" -Because $becauseCompletions
            $Completions | Should -Contain "--ignore-package-exit-codes" -Because $becauseCompletions
            $Completions | Should -Contain "--ignore-pinned" -Because $becauseCompletions
            $Completions | Should -Contain "--ignore-remembered-arguments" -Because $becauseCompletions
            $Completions | Should -Contain "--ignore-unfound" -Because $becauseCompletions
            $Completions | Should -Contain "--include-configured-sources" -Because $becauseCompletions
            $Completions | Should -Contain "--install-arguments=''" -Because $becauseCompletions
            $Completions | Should -Contain "--install-if-not-installed" -Because $becauseCompletions
            $Completions | Should -Contain "--not-silent" -Because $becauseCompletions
            $Completions | Should -Contain "--override-arguments" -Because $becauseCompletions
            $Completions | Should -Contain "--package-parameters=''" -Because $becauseCompletions
            $Completions | Should -Contain "--password=''" -Because $becauseCompletions
            $Completions | Should -Contain "--pin" -Because $becauseCompletions
            $Completions | Should -Contain "--prerelease" -Because $becauseCompletions
            $Completions | Should -Contain "--require-checksums" -Because $becauseCompletions
            $Completions | Should -Contain "--skip-hooks" -Because $becauseCompletions
            $Completions | Should -Contain "--skip-if-not-installed" -Because $becauseCompletions
            $Completions | Should -Contain "--skip-scripts" -Because $becauseCompletions
            $Completions | Should -Contain "--source=''" -Because $becauseCompletions
            $Completions | Should -Contain "--stop-on-first-failure" -Because $becauseCompletions
            $Completions | Should -Contain "--use-package-exit-codes" -Because $becauseCompletions
            $Completions | Should -Contain "--use-remembered-arguments" -Because $becauseCompletions
            $Completions | Should -Contain "--user=''" -Because $becauseCompletions
            $Completions | Should -Contain "--version=''" -Because $becauseCompletions
        }

        # This is marked Internal as all the tests run `choco.exe` to determine the tab expansion and unofficial builds will not provide the tab completion.
        Context "Requires Official Build" -Tag Internal {
            It "Should list completions for apikey remove" {
                $Command = "choco apikey remove --source='"
                $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

                $becauseCompletions = ($Completions -Join ", ")

                $Completions | Should -Contain "--source='https://test.com/api/add/'" -Because $becauseCompletions
            }

            # The exclusion is only meaningful once the same completion has shown it can return the key, otherwise
            # a completion that returns nothing at all would pass the negative check.
            It "Should only list completions for apikey remove that match a partial source" {
                $Command = "choco apikey remove --source='https://test"
                $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

                $becauseCompletions = ($Completions -Join ", ")

                $Completions | Should -Contain "--source='https://test.com/api/add/'" -Because $becauseCompletions

                $Command = "choco apikey remove --source='https://nomatch"
                $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

                $becauseCompletions = ($Completions -Join ", ")

                $Completions | Should -Not -Contain "--source='https://test.com/api/add/'" -Because $becauseCompletions
            }

            It "Should list completions for feature enable" {
                $Command = "choco feature enable --name='"
                $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

                $becauseCompletions = ($Completions -Join ", ")

                $Completions | Should -Contain "--name='allowEmptyChecksums'" -Because $becauseCompletions
                $Completions | Should -Contain "--name='useRememberedArgumentsForUpgrades'" -Because $becauseCompletions

                if ($isLicensed) {
                    $Completions | Should -Contain "--name='adminOnlyExecutionForAllChocolateyCommands'" -Because $becauseCompletions
                }
            }

            It "Should list completions for feature disable" {
                $Command = "choco feature disable --name='"
                $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

                $becauseCompletions = ($Completions -Join ", ")

                $Completions | Should -Contain "--name='allowEmptyChecksums'" -Because $becauseCompletions
                $Completions | Should -Contain "--name='useRememberedArgumentsForUpgrades'" -Because $becauseCompletions

                if ($isLicensed) {
                    $Completions | Should -Contain "--name='adminOnlyExecutionForAllChocolateyCommands'" -Because $becauseCompletions
                }
            }

            It "Should list completions for feature get" {
                $Command = "choco feature get --name='"
                $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

                $becauseCompletions = ($Completions -Join ", ")

                $Completions | Should -Contain "--name='allowEmptyChecksums'" -Because $becauseCompletions
                $Completions | Should -Contain "--name='useRememberedArgumentsForUpgrades'" -Because $becauseCompletions

                if ($isLicensed) {
                    $Completions | Should -Contain "--name='adminOnlyExecutionForAllChocolateyCommands'" -Because $becauseCompletions
                }
            }

            It "Should list completions for config get" {
                $Command = "choco config get --name='"
                $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

                $becauseCompletions = ($Completions -Join ", ")

                $Completions | Should -Contain "--name='cacheLocation'" -Because $becauseCompletions
                $Completions | Should -Contain "--name='webRequestTimeoutSeconds'" -Because $becauseCompletions

                if ($isLicensed) {
                    $Completions | Should -Contain "--name='virusScannerType'" -Because $becauseCompletions
                }
            }

            It "Should list completions for config set" {
                $Command = "choco config set --name='"
                $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

                $becauseCompletions = ($Completions -Join ", ")

                $Completions | Should -Contain "--name='cacheLocation'" -Because $becauseCompletions
                $Completions | Should -Contain "--name='webRequestTimeoutSeconds'" -Because $becauseCompletions

                if ($isLicensed) {
                    $Completions | Should -Contain "--name='virusScannerType'" -Because $becauseCompletions
                }
            }

            It "Should list completions for config unset" {
                $Command = "choco config unset --name='"
                $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

                $becauseCompletions = ($Completions -Join ", ")

                $Completions | Should -Contain "--name='cacheLocation'" -Because $becauseCompletions
                $Completions | Should -Contain "--name='webRequestTimeoutSeconds'" -Because $becauseCompletions

                if ($isLicensed) {
                    $Completions | Should -Contain "--name='virusScannerType'" -Because $becauseCompletions
                }
            }

            It "Should list completions for pin add" {
                $Command = "choco pin add --name='"
                $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

                $becauseCompletions = ($Completions -Join ", ")

                $Completions | Should -Contain "--name='upgradepackage'" -Because $becauseCompletions
            }

            It "Should list completions for pin remove" {
                $Command = "choco pin remove --name='"
                $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

                $becauseCompletions = ($Completions -Join ", ")

                $Completions | Should -Contain "--name='chocolatey'" -Because $becauseCompletions
            }

            It "Should list completions for rule get" {
                $Command = "choco rule get --name='"
                $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

                $becauseCompletions = ($Completions -Join ", ")

                $Completions | Should -Contain "--name='CHCU0001'" -Because $becauseCompletions
            }

            It "Should list completions for source disable" {
                $Command = "choco source disable --name='"
                $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

                $becauseCompletions = ($Completions -Join ", ")

                $Completions | Should -Contain "--name='chocolatey'" -Because $becauseCompletions
            }

            It "Should list completions for source enable" {
                $Command = "choco source enable --name='"
                $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

                $becauseCompletions = ($Completions -Join ", ")

                $Completions | Should -Contain "--name='chocolatey'" -Because $becauseCompletions
            }

            It "Should list completions for source remove" {
                $Command = "choco source remove --name='"
                $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

                $becauseCompletions = ($Completions -Join ", ")

                $Completions | Should -Contain "--name='chocolatey'" -Because $becauseCompletions
            }

            It "Should list versions for <_> isdependency --version=" -ForEach @('install', 'upgrade') {
                $Command = "choco $_ isdependency --version="
                $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

                $becauseCompletions = ($Completions -Join ", ")

                $Completions | Should -Contain "--version='2.1.0'" -Because $becauseCompletions
                $Completions | Should -Contain "--version='2.0.0'" -Because $becauseCompletions
                $Completions | Should -Contain "--version='1.1.0'" -Because $becauseCompletions
                $Completions | Should -Contain "--version='1.0.1'" -Because $becauseCompletions
                $Completions | Should -Contain "--version='1.0.0'" -Because $becauseCompletions
            }

            It "Should list versions for <_> isdependency --version='" -ForEach @('install', 'upgrade') {
                $Command = "choco $_ isdependency --version='"
                $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

                $becauseCompletions = ($Completions -Join ", ")

                $Completions | Should -Contain "--version='2.1.0'" -Because $becauseCompletions
                $Completions | Should -Contain "--version='2.0.0'" -Because $becauseCompletions
                $Completions | Should -Contain "--version='1.1.0'" -Because $becauseCompletions
                $Completions | Should -Contain "--version='1.0.1'" -Because $becauseCompletions
                $Completions | Should -Contain "--version='1.0.0'" -Because $becauseCompletions
            }

            It "Should list versions for <_> isdependency --version=''" -ForEach @('install', 'upgrade') {
                $Command = "choco $_ isdependency --version=''"
                $Completions = (TabExpansion2 -inputScript $Command -cursorColumn ($Command.Length - 1)).CompletionMatches.CompletionText

                $becauseCompletions = ($Completions -Join ", ")

                $Completions | Should -Contain "--version='2.1.0'" -Because $becauseCompletions
                $Completions | Should -Contain "--version='2.0.0'" -Because $becauseCompletions
                $Completions | Should -Contain "--version='1.1.0'" -Because $becauseCompletions
                $Completions | Should -Contain "--version='1.0.1'" -Because $becauseCompletions
                $Completions | Should -Contain "--version='1.0.0'" -Because $becauseCompletions
            }

            It "Should list versions for <_> isdependency --version='' without moving cursor" -ForEach @('install', 'upgrade') {
                $Command = "choco $_ isdependency --version=''"
                $Completions = (TabExpansion2 -inputScript $Command -cursorColumn ($Command.Length)).CompletionMatches.CompletionText

                $becauseCompletions = ($Completions -Join ", ")

                $Completions | Should -Contain "--version='2.1.0'" -Because $becauseCompletions
                $Completions | Should -Contain "--version='2.0.0'" -Because $becauseCompletions
                $Completions | Should -Contain "--version='1.1.0'" -Because $becauseCompletions
                $Completions | Should -Contain "--version='1.0.1'" -Because $becauseCompletions
                $Completions | Should -Contain "--version='1.0.0'" -Because $becauseCompletions
            }

            It "Should list 2.x versions for <_> isdependency --version='2" -ForEach @('install', 'upgrade') {
                $Command = "choco $_ isdependency --version='2"
                $Completions = (TabExpansion2 -inputScript $Command -cursorColumn ($Command.Length)).CompletionMatches.CompletionText

                $becauseCompletions = ($Completions -Join ", ")

                $Completions | Should -Contain "--version='2.1.0'" -Because $becauseCompletions
                $Completions | Should -Contain "--version='2.0.0'" -Because $becauseCompletions
                $Completions | Should -Not -Contain "--version='1.1.0'" -Because $becauseCompletions
                $Completions | Should -Not -Contain "--version='1.0.1'" -Because $becauseCompletions
                $Completions | Should -Not -Contain "--version='1.0.0'" -Because $becauseCompletions
            }

            It "Should list installed package names for upgrade" {
                $Command = "choco upgrade upgradep"
                $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

                $becauseCompletions = ($Completions -Join ", ")

                $Completions | Should -Contain "upgradepackage" -Because $becauseCompletions
                $Completions | Should -Not -Contain "all" -Because $becauseCompletions
            }

            It "Should list all for upgrade" {
                $Command = "choco upgrade al"
                $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

                $becauseCompletions = ($Completions -Join ", ")

                $Completions | Should -Contain "all" -Because $becauseCompletions
                $Completions | Should -Not -Contain "upgradepackage" -Because $becauseCompletions
            }

            It "Should list installed package names for uninstall" {
                $Command = "choco uninstall upgradep"
                $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

                $becauseCompletions = ($Completions -Join ", ")

                $Completions | Should -Contain "upgradepackage" -Because $becauseCompletions
            }

            It "Should list remote package names for install" {
                $Command = "choco install upgradep"
                $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

                $becauseCompletions = ($Completions -Join ", ")

                $Completions | Should -Contain "upgradepackage" -Because $becauseCompletions
            }

            It "Should list packages.config for install" {
                $Command = "choco install pack"
                $Completions = (TabExpansion2 -inputScript $Command -cursorColumn $Command.Length).CompletionMatches.CompletionText

                $becauseCompletions = ($Completions -Join ", ")

                $Completions | Should -Contain "packages.config" -Because $becauseCompletions
            }
        }
    }
}
