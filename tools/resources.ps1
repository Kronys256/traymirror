<#
.SYNOPSIS
    Reports handle, GDI and USER object counts, threads and memory for the running traymirror.

.DESCRIPTION
    A development aid for leak checks, never called by the application. GDI and USER counts come
    from GetGuiResources (GR_GDIOBJECTS = 0, GR_USEROBJECTS = 1).

    For a before and after run: -Save a snapshot, exercise the app (for example 50 forced
    rebuilds), then -Compare against the snapshot. A leak shows as a count that keeps growing
    across runs, not as a difference of a few units.

.PARAMETER ProcessName
    Defaults to traymirror.

.PARAMETER Save
    Write the snapshot to this JSON file as well as printing it.

.PARAMETER Compare
    Print the difference from a snapshot written earlier with -Save.

.EXAMPLE
    ./tools/resources.ps1 -Save $env:TEMP\tm-before.json
    ./tools/resources.ps1 -Compare $env:TEMP\tm-before.json
#>
[CmdletBinding()]
param(
    [string]$ProcessName = 'traymirror',
    [string]$Save,
    [string]$Compare
)

$ErrorActionPreference = 'Stop'

Add-Type -Namespace TrayMirrorTools -Name Gui -MemberDefinition @'
[System.Runtime.InteropServices.DllImport("user32.dll")]
public static extern uint GetGuiResources(System.IntPtr process, uint flags);
'@

$processes = @(Get-Process -Name $ProcessName -ErrorAction SilentlyContinue)
if ($processes.Count -eq 0) {
    Write-Host "No process named $ProcessName is running." -ForegroundColor Red
    exit 1
}

$snapshot = foreach ($process in $processes) {
    [pscustomobject]@{
        Id           = $process.Id
        Handles      = $process.HandleCount
        GdiObjects   = [int][TrayMirrorTools.Gui]::GetGuiResources($process.Handle, 0)
        UserObjects  = [int][TrayMirrorTools.Gui]::GetGuiResources($process.Handle, 1)
        Threads      = $process.Threads.Count
        WorkingSetMB = [Math]::Round($process.WorkingSet64 / 1MB, 1)
        PrivateMB    = [Math]::Round($process.PrivateMemorySize64 / 1MB, 1)
        Taken        = (Get-Date).ToString('o')
    }
}

$snapshot | Format-Table Id, Handles, GdiObjects, UserObjects, Threads, WorkingSetMB, PrivateMB -AutoSize

if ($Save) {
    $snapshot | ConvertTo-Json -AsArray | Set-Content -LiteralPath $Save -Encoding utf8
    Write-Host "Saved to $Save"
}

if ($Compare) {
    $before = @(Get-Content -LiteralPath $Compare -Raw | ConvertFrom-Json)
    $fields = 'Handles', 'GdiObjects', 'UserObjects', 'Threads', 'WorkingSetMB', 'PrivateMB'
    foreach ($now in $snapshot) {
        $then = $before | Where-Object { $_.Id -eq $now.Id } | Select-Object -First 1
        if (-not $then) {
            Write-Host "Process $($now.Id) is not in $Compare (was the app restarted?)." -ForegroundColor Yellow
            continue
        }

        Write-Host "Process $($now.Id), change since $($then.Taken):"
        foreach ($field in $fields) {
            $delta = [Math]::Round($now.$field - $then.$field, 1)
            Write-Host ("  {0,-13} {1,8} -> {2,8}  ({3:+0.#;-0.#;0})" -f $field, $then.$field, $now.$field, $delta)
        }
    }
}

exit 0
