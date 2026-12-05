<#
.SYNOPSIS
    Builds and packages the AWSS3PreSigned ODC External Library for upload to the ODC Portal.

.DESCRIPTION
    Runs dotnet publish for linux-x64 (ODC container runtime) and creates a .zip
    with the compiled artifacts at the root (required by ODC Portal validation).

.PARAMETER OutputDir
    Directory for the publish output. Default: ./publish

.PARAMETER ZipPath
    Path of the generated .zip package. Default: ./AWSS3PreSigned.zip

.EXAMPLE
    .\build.ps1
    .\build.ps1 -OutputDir ./out -ZipPath ./release/AWSS3PreSigned.zip
#>
param(
    [string]$OutputDir = "./publish",
    [string]$ZipPath   = "./AWSS3PreSigned.zip"
)

$ErrorActionPreference = "Stop"
$ProjectFile = "src/AWSS3PreSigned.ExternalLogic/AWSS3PreSigned.ExternalLogic.csproj"

Write-Host "==> Cleaning previous output..." -ForegroundColor Cyan
if (Test-Path $OutputDir) { Remove-Item -Recurse -Force $OutputDir }
if (Test-Path $ZipPath)   { Remove-Item -Force $ZipPath }

Write-Host "==> Building and publishing for linux-x64 / net10.0..." -ForegroundColor Cyan
dotnet publish $ProjectFile `
    -c Release `
    -r linux-x64 `
    --self-contained false `
    -f net10.0 `
    -o $OutputDir

if ($LASTEXITCODE -ne 0) {
    Write-Error "dotnet publish failed with exit code $LASTEXITCODE."
    exit 1
}

Write-Host "==> Creating deployment package..." -ForegroundColor Cyan
# Compress contents (not the folder itself) so DLLs are at the root of the zip
Compress-Archive -Path "$OutputDir/*" -DestinationPath $ZipPath -Force

$sizeMB = [math]::Round((Get-Item $ZipPath).Length / 1MB, 2)
Write-Host ""
Write-Host "==> Package ready: $ZipPath ($sizeMB MB)" -ForegroundColor Green
Write-Host ""
Write-Host "Next step: Upload to ODC Portal -> External Logic -> Upload" -ForegroundColor Yellow
Write-Host "           Verify that actions GetObjectPreSignedUrl and PutObjectPreSignedUrl are detected." -ForegroundColor Yellow
