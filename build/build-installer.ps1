#Requires -Version 5.1
<#
.SYNOPSIS
    Publishes TradingBot.Service and TradingBot.Desktop self-contained, then builds the signed
    Windows installer (installer/TradingBot.Installer).
.PARAMETER Version
    The product version to stamp on both the installer and the published binaries, e.g. 1.0.0.0.
    Must be a valid four-part MSI version (Major.Minor.Build.Revision, each 0-65535).
.PARAMETER Configuration
    Build configuration for the publish step, Debug or Release. Defaults to Release.
.PARAMETER CertificatePath
    Path to a code-signing certificate (.pfx) to sign the resulting MSI with. If omitted, the MSI
    is left unsigned - see New-DevCodeSigningCertificate.ps1 to generate a local development
    certificate, and this script's own output for the production-signing reminder.
.PARAMETER CertificatePassword
    Password for -CertificatePath, as a SecureString. Prompted interactively if a certificate path
    is supplied but no password.
#>
param(
    [Parameter(Mandatory = $true)]
    [ValidatePattern('^\d+\.\d+\.\d+\.\d+$')]
    [string]$Version,

    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Release",

    [string]$CertificatePath,

    [SecureString]$CertificatePassword
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot
$installerDir = Join-Path $repoRoot "installer\TradingBot.Installer"
$servicePublishDir = Join-Path $installerDir "publish\service"
$desktopPublishDir = Join-Path $installerDir "publish\desktop"

Write-Host "==> Publishing TradingBot.Service $Version ($Configuration, win-x64, self-contained)" -ForegroundColor Cyan
if (Test-Path $servicePublishDir) { Remove-Item $servicePublishDir -Recurse -Force }
dotnet publish (Join-Path $repoRoot "src\TradingBot.Service\TradingBot.Service.csproj") `
    -c $Configuration -r win-x64 --self-contained -o $servicePublishDir `
    -p:Version=$Version -p:AssemblyVersion=$Version -p:FileVersion=$Version
if ($LASTEXITCODE -ne 0) { throw "dotnet publish (Service) failed with exit code $LASTEXITCODE" }

Write-Host "==> Publishing TradingBot.Desktop $Version ($Configuration, win-x64, self-contained)" -ForegroundColor Cyan
if (Test-Path $desktopPublishDir) { Remove-Item $desktopPublishDir -Recurse -Force }
dotnet publish (Join-Path $repoRoot "src\TradingBot.Desktop\TradingBot.Desktop.csproj") `
    -c $Configuration -r win-x64 --self-contained -o $desktopPublishDir `
    -p:Version=$Version -p:AssemblyVersion=$Version -p:FileVersion=$Version
if ($LASTEXITCODE -ne 0) { throw "dotnet publish (Desktop) failed with exit code $LASTEXITCODE" }

Write-Host "==> Building installer $Version" -ForegroundColor Cyan
dotnet build (Join-Path $installerDir "TradingBot.Installer.wixproj") -c $Configuration -p:ProductVersion=$Version
if ($LASTEXITCODE -ne 0) { throw "dotnet build (installer) failed with exit code $LASTEXITCODE" }

$msiPath = Join-Path $installerDir "bin\x64\$Configuration\TradingBot.Installer.msi"

if ($CertificatePath) {
    if (-not (Test-Path $CertificatePath)) { throw "Certificate not found: $CertificatePath" }
    if (-not $CertificatePassword) { $CertificatePassword = Read-Host "Certificate password" -AsSecureString }

    Write-Host "==> Signing $msiPath" -ForegroundColor Cyan
    # Get-PfxCertificate's -Password parameter is not available in Windows PowerShell 5.1 (only
    # PowerShell 6+); loading the X509Certificate2 directly works identically on both.
    $cert = New-Object System.Security.Cryptography.X509Certificates.X509Certificate2($CertificatePath, $CertificatePassword)
    $signResult = Set-AuthenticodeSignature -FilePath $msiPath -Certificate $cert -TimestampServer "http://timestamp.digicert.com"

    # A self-signed development certificate (see New-DevCodeSigningCertificate.ps1) always reports
    # Status "UnknownError" here — the signature is genuinely applied, but its root is untrusted
    # by definition, which is a properly-behaving signature check correctly failing, not a script
    # bug. Only NotSigned (nothing was applied at all) is a real failure worth stopping the build
    # for; every other non-Valid status is reported so the caller can judge for themselves whether
    # a production (CA-issued) certificate would validate differently.
    if ($signResult.Status -eq "NotSigned") { throw "Signing failed: $($signResult.StatusMessage)" }
    if ($signResult.Status -ne "Valid") {
        Write-Host "==> Signed, but the signature did not validate as trusted: $($signResult.StatusMessage)" -ForegroundColor Yellow
        Write-Host "    Expected for a self-signed development certificate; a CA-issued production" -ForegroundColor Yellow
        Write-Host "    certificate should report Status 'Valid' here instead." -ForegroundColor Yellow
    }
    else {
        Write-Host "==> Signed and verified: $($cert.Subject)" -ForegroundColor Green
    }
}
else {
    Write-Host "==> WARNING: installer left unsigned (no -CertificatePath supplied)." -ForegroundColor Yellow
    Write-Host "    A production release must be signed with a certificate from a trusted CA, not a" -ForegroundColor Yellow
    Write-Host "    self-signed one - see build/New-DevCodeSigningCertificate.ps1's own doc comment." -ForegroundColor Yellow
}

Write-Host "==> Installer build complete: $msiPath" -ForegroundColor Green
