#Requires -Version 5.1
<#
.SYNOPSIS
    Restores, builds and (optionally) publishes the TradingBot solution.
.PARAMETER Configuration
    Build configuration, Debug or Release. Defaults to Release.
.PARAMETER SkipTests
    Skip running the test suite after the build.
#>
param(
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Release",

    [switch]$SkipTests
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot
$solution = Join-Path $repoRoot "TradingBot.slnx"

Write-Host "==> Restoring $solution" -ForegroundColor Cyan
dotnet restore $solution
if ($LASTEXITCODE -ne 0) { throw "dotnet restore failed with exit code $LASTEXITCODE" }

Write-Host "==> Building $solution ($Configuration)" -ForegroundColor Cyan
dotnet build $solution -c $Configuration --no-restore
if ($LASTEXITCODE -ne 0) { throw "dotnet build failed with exit code $LASTEXITCODE" }

if (-not $SkipTests) {
    & (Join-Path $PSScriptRoot "test.ps1") -Configuration $Configuration
}

Write-Host "==> Build complete." -ForegroundColor Green
