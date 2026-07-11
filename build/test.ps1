#Requires -Version 5.1
<#
.SYNOPSIS
    Runs the full TradingBot test suite (unit, contract, integration, architecture) with
    coverage collection enabled.
.PARAMETER Configuration
    Build configuration, Debug or Release. Defaults to Release.
#>
param(
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Release"
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot
$solution = Join-Path $repoRoot "TradingBot.slnx"
$resultsDir = Join-Path $repoRoot "TestResults"

Write-Host "==> Testing $solution ($Configuration)" -ForegroundColor Cyan
dotnet test $solution -c $Configuration --no-build `
    --results-directory $resultsDir `
    --collect:"XPlat Code Coverage" `
    --logger "trx"

if ($LASTEXITCODE -ne 0) { throw "dotnet test failed with exit code $LASTEXITCODE" }

Write-Host "==> All tests passed. Results in $resultsDir" -ForegroundColor Green
