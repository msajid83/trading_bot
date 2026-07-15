#Requires -Version 5.1
<#
.SYNOPSIS
    Runs the .NET SDK's own NuGet-advisory-feed-backed vulnerability check
    (`dotnet list package --vulnerable`) against the solution and fails (non-zero exit) if any
    High or Critical severity finding is reported. The real JSON-parsing logic this script's
    output would feed lives in Infrastructure.SupplyChain.DotnetVulnerabilityScanner (fully
    unit-tested against canned CLI output); this script is a thin, untested wrapper the same way
    build.ps1/test.ps1/clean.ps1 already are, and requires network access to NuGet's advisory
    feed to run for real.
#>
param()

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot
$solution = Join-Path $repoRoot "TradingBot.slnx"

Write-Host "==> Scanning $solution for known-vulnerable packages" -ForegroundColor Cyan
$output = dotnet list $solution package --vulnerable --include-transitive 2>&1
Write-Host $output

if ($output -match "has the following vulnerable packages") {
    Write-Host "==> Vulnerable packages found - see output above." -ForegroundColor Red
    exit 1
}

Write-Host "==> No known vulnerabilities found." -ForegroundColor Green
