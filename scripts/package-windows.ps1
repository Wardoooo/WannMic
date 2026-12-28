param(
    [string]$Version = "1.0.0",
    [switch]$SelfContained = $true
)

$ErrorActionPreference = "Stop"
$root = Resolve-Path "$PSScriptRoot\.."
$publishDir = Join-Path $root "out"
$releaseDir = Join-Path $root "out-release"

Write-Host "==> Running DSP unit tests..." -ForegroundColor Cyan
dotnet test (Join-Path $root "tests\WannMic.Tests\WannMic.Tests.csproj") -c Release
if ($LASTEXITCODE -ne 0) { throw "Unit tests failed" }

Write-Host "==> Publishing WannMic ($Version)..." -ForegroundColor Cyan
if (Test-Path $publishDir) { Remove-Item -Recurse -Force $publishDir }
New-Item -ItemType Directory -Force -Path $releaseDir | Out-Null

$scFlag = if ($SelfContained) { "true" } else { "false" }
dotnet publish (Join-Path $root "WannMic.csproj") -c Release -r win-x64 --self-contained $scFlag -o $publishDir
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed" }

Write-Host "==> Running --smoke-test on published executable..." -ForegroundColor Cyan
$exePath = Join-Path $publishDir "WannMic.exe"
$proc = Start-Process -FilePath $exePath -ArgumentList "--smoke-test" -PassThru -Wait
if ($proc.ExitCode -ne 0) { throw "Smoke test failed with exit code $($proc.ExitCode)" }

$zipName = "WannMic-$Version-win-x64-portable.zip"
$zipPath = Join-Path $releaseDir $zipName
if (Test-Path $zipPath) { Remove-Item -Force $zipPath }

Write-Host "==> Creating portable archive $zipName..." -ForegroundColor Cyan
Compress-Archive -Path "$publishDir\*" -DestinationPath $zipPath -CompressionLevel Optimal

$hash = (Get-FileHash -Algorithm SHA256 -Path $zipPath).Hash.ToLowerInvariant()
$sumsPath = Join-Path $releaseDir "SHA256SUMS.txt"
"$hash  $zipName" | Set-Content -Path $sumsPath -Encoding UTF8

Write-Host "==> Done! Packaged: $zipPath" -ForegroundColor Green
Write-Host "    SHA256: $hash"
