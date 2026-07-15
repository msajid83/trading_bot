#Requires -Version 5.1
<#
.SYNOPSIS
    Generates a self-signed code-signing certificate for LOCAL DEVELOPMENT AND TESTING ONLY, and
    exports it as a password-protected .pfx for build-installer.ps1's -CertificatePath parameter.
.DESCRIPTION
    A self-signed certificate is not trusted by any other machine's certificate store - Windows
    SmartScreen and most enterprise AppLocker/WDAC policies will still flag or block an installer
    signed only with one. It exists so the signing *step itself* (Set-AuthenticodeSignature,
    timestamping, verifying the resulting signature) can be exercised end-to-end during
    development without needing a paid certificate. A production release must be signed with a
    certificate issued by a trusted public certificate authority (an OV or EV code-signing
    certificate) - swapping -CertificatePath to point at that certificate is the only change
    build-installer.ps1 needs; nothing else in the installer or signing workflow changes.
.PARAMETER OutputPath
    Where to write the exported .pfx. Defaults to build/dev-codesigning.pfx (gitignored - see
    installer/.gitignore's own comment on *.pfx).
.PARAMETER Password
    Password to protect the exported .pfx with. Prompted interactively if not supplied.
#>
param(
    [string]$OutputPath = (Join-Path $PSScriptRoot "dev-codesigning.pfx"),

    [SecureString]$Password
)

$ErrorActionPreference = "Stop"

if (-not $Password) {
    $Password = Read-Host "Password to protect the exported .pfx" -AsSecureString
}

Write-Host "==> Generating a self-signed code-signing certificate (development/test only)" -ForegroundColor Cyan
$cert = New-SelfSignedCertificate `
    -Subject "CN=TradingBot Development, O=TradingBot Project (development-only, not for production)" `
    -Type CodeSigningCert `
    -KeyUsage DigitalSignature `
    -FriendlyName "TradingBot Development Code Signing (NOT FOR PRODUCTION)" `
    -CertStoreLocation "Cert:\CurrentUser\My" `
    -NotAfter (Get-Date).AddYears(2)

Write-Host "==> Exporting to $OutputPath" -ForegroundColor Cyan
Export-PfxCertificate -Cert $cert -FilePath $OutputPath -Password $Password | Out-Null

Write-Host "==> Done. Thumbprint: $($cert.Thumbprint)" -ForegroundColor Green
Write-Host "    This certificate is self-signed and untrusted on every machine but this one's" -ForegroundColor Yellow
Write-Host "    CurrentUser store. Do not distribute an installer signed only with it as a" -ForegroundColor Yellow
Write-Host "    production release." -ForegroundColor Yellow
