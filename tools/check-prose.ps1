<#
.SYNOPSIS
    Runs the CI prose gate locally, then the wider house-rule checks that CI does not run.

.DESCRIPTION
    Two sections, kept apart on purpose so nobody mistakes one for the other.

    1. CI gate. Exactly what the `prose` job in .github/workflows/ci.yml runs: U+2014 (em dash) in
       '*.md' and 'docs/**'. A hit here fails the script, because it would fail CI.

    2. House policy beyond CI. U+2014 in every other file, and U+2013 (en dash) in prose. The house
       rule bans the em dash everywhere, but CI only checks Markdown and docs, and it does not check
       the en dash at all. These hits are reported as warnings and fail the script only with -Strict.

    Untracked files that are not ignored are searched as well, so a new file is checked before its
    first commit. CI only ever sees tracked files.

.PARAMETER Strict
    Also fail on the section 2 findings.

.EXAMPLE
    ./tools/check-prose.ps1
#>
[CmdletBinding()]
param(
    [switch]$Strict
)

$ErrorActionPreference = 'Stop'
Set-Location (git rev-parse --show-toplevel)

function Find-Character {
    param(
        [Parameter(Mandatory)][string]$Pattern,
        [Parameter(Mandatory)][string[]]$Paths
    )

    # git grep exit codes: 0 means matches, 1 means none, anything above 1 is a real failure.
    $output = & git grep --untracked -n -I -P $Pattern -- @Paths 2>&1
    $code = $LASTEXITCODE
    if ($code -gt 1) {
        throw "git grep exited $($code): $output"
    }

    if ($code -eq 1) {
        return @()
    }

    return @($output)
}

$ciHits = Find-Character -Pattern '\x{2014}' -Paths @('*.md', 'docs/**')
$otherEmHits = Find-Character -Pattern '\x{2014}' -Paths @('.', ':(exclude)*.md', ':(exclude)docs/**')
$enHits = Find-Character -Pattern '\x{2013}' -Paths @('*.md', 'docs/**')

Write-Host '1. CI gate: U+2014 in *.md and docs/**'
if ($ciHits.Count -eq 0) {
    Write-Host '   none'
}
else {
    $ciHits | ForEach-Object { Write-Host "   $_" -ForegroundColor Red }
}

Write-Host '2. House policy, not checked by CI'
Write-Host '   U+2014 in other files:'
if ($otherEmHits.Count -eq 0) {
    Write-Host '     none'
}
else {
    $otherEmHits | ForEach-Object { Write-Host "     $_" -ForegroundColor Yellow }
}

Write-Host '   U+2013 in prose:'
if ($enHits.Count -eq 0) {
    Write-Host '     none'
}
else {
    $enHits | ForEach-Object { Write-Host "     $_" -ForegroundColor Yellow }
}

if ($ciHits.Count -gt 0) {
    Write-Host 'FAILED: the CI prose gate would reject these files.' -ForegroundColor Red
    exit 1
}

if ($Strict -and ($otherEmHits.Count + $enHits.Count) -gt 0) {
    Write-Host 'FAILED: house policy findings with -Strict.' -ForegroundColor Red
    exit 1
}

exit 0
