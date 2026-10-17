<#
.SYNOPSIS
    The full local gate. Run it before every commit.

.DESCRIPTION
    Restore, Release build, tests, the format check CI runs, then tools/check-prose.ps1. Stops at the
    first failing step and exits with that step's exit code.

    Warnings are already errors through Directory.Build.props, so the build step adds no
    -warnaserror of its own.

.EXAMPLE
    ./tools/verify.ps1
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
Set-Location (git rev-parse --show-toplevel)

$steps = @(
    @{ Name = 'restore'; Run = { dotnet restore } }
    @{ Name = 'build'; Run = { dotnet build -c Release --no-restore } }
    @{ Name = 'test'; Run = { dotnet test -c Release --no-build } }
    @{ Name = 'format'; Run = { dotnet format --verify-no-changes --severity error } }
    @{ Name = 'prose'; Run = { & (Join-Path $PSScriptRoot 'check-prose.ps1') } }
)

foreach ($step in $steps) {
    Write-Host "==> $($step.Name)" -ForegroundColor Cyan
    & $step.Run
    if ($LASTEXITCODE -ne 0) {
        Write-Host "FAILED: $($step.Name) (exit $LASTEXITCODE)" -ForegroundColor Red
        exit $LASTEXITCODE
    }
}

Write-Host 'All checks passed.' -ForegroundColor Green
exit 0
