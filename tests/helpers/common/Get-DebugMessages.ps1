function Get-DebugMessages {
    <#
        .SYNOPSIS
        Runs a $Script with debug messages turned on, and returns *only* the
        text of the debug messages it wrote.

        .NOTES
        The preference is set globally while the script runs, and put back
        afterwards. The script block belongs to the caller rather than to this
        module, so a $DebugPreference set in this function's own scope would
        not apply to it.
    #>
    [CmdletBinding()]
    param(
        # The script to run.
        [Parameter(Mandatory)]
        [scriptblock]
        $Script
    )

    $originalPreference = $global:DebugPreference
    try {
        $global:DebugPreference = 'Continue'
        & $Script 5>&1 |
            Where-Object { $_ -is [System.Management.Automation.DebugRecord] } |
            ForEach-Object { $_.Message }
    }
    finally {
        $global:DebugPreference = $originalPreference
    }
}
