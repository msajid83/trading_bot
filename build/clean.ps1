#Requires -Version 5.1
<#
.SYNOPSIS
    Removes all bin/, obj/, and TestResults/ output from the repository.
#>
$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot

Get-ChildItem -Path $repoRoot -Include bin, obj -Recurse -Directory -Force |
    ForEach-Object {
        Write-Host "Removing $($_.FullName)" -ForegroundColor DarkGray
        Remove-Item $_.FullName -Recurse -Force
    }

$testResults = Join-Path $repoRoot "TestResults"
if (Test-Path $testResults) {
    Write-Host "Removing $testResults" -ForegroundColor DarkGray
    Remove-Item $testResults -Recurse -Force
}

Write-Host "==> Clean complete." -ForegroundColor Green
