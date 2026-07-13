#Requires -Version 5.1
<#
.SYNOPSIS
    Generates a minimal, CycloneDX-inspired software bill of materials from
    Directory.Packages.props (this solution's Central Package Management source of truth — see
    ADR 0002) and writes it to docs/security/sbom.json. The real parsing/building logic lives in
    Domain.SupplyChain / Infrastructure.SupplyChain (fully unit-tested); this script is a thin,
    untested wrapper the same way build.ps1/test.ps1/clean.ps1 already are.
.PARAMETER OutputPath
    Where to write the generated SBOM JSON. Defaults to docs/security/sbom.json.
#>
param(
    [string]$OutputPath
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot
$propsPath = Join-Path $repoRoot "Directory.Packages.props"

if (-not $OutputPath) {
    $OutputPath = Join-Path $repoRoot "docs\security\sbom.json"
}

Write-Host "==> Reading $propsPath" -ForegroundColor Cyan
[xml]$props = Get-Content -Path $propsPath -Raw

$components = @($props.Project.ItemGroup.PackageVersion | ForEach-Object {
    [PSCustomObject]@{
        Name    = $_.Include
        Version = $_.Version
    }
}) | Sort-Object -Property Name

$sbom = [PSCustomObject]@{
    BomFormat          = "CycloneDX-lite/1.0"
    ApplicationName     = "TradingBot"
    GeneratedAtUtc      = (Get-Date).ToUniversalTime().ToString("o")
    Components          = $components
}

$outputDirectory = Split-Path -Parent $OutputPath
if (-not (Test-Path $outputDirectory)) {
    New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null
}

$sbom | ConvertTo-Json -Depth 5 | Set-Content -Path $OutputPath -Encoding utf8

Write-Host "==> Wrote $($components.Count) components to $OutputPath" -ForegroundColor Green
