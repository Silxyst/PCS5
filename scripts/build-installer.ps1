# language: PowerShell, file: scripts/build-installer.ps1, target: Build Modern PS5-Styled Single-File Installer (dist/PCS5-Setup.exe)
param(
    [switch]$IncludeBios,
    [switch]$FrameworkDependent
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot
$stagingDir = Join-Path $repoRoot "installer\staging"
$installerAppDir = Join-Path $repoRoot "installer-app"
$payloadZip = Join-Path $installerAppDir "pcs5-payload.zip"
$distDir = Join-Path $repoRoot "dist"
$outTempDir = Join-Path $repoRoot "installer\out-setup"

Write-Host "=== 1. Limpando staging ===" -ForegroundColor Cyan
if (Test-Path $stagingDir) { Remove-Item $stagingDir -Recurse -Force }
if (Test-Path $payloadZip) { Remove-Item $payloadZip -Force }
if (Test-Path $outTempDir) { Remove-Item $outTempDir -Recurse -Force }
New-Item -ItemType Directory -Path $stagingDir -Force | Out-Null
New-Item -ItemType Directory -Path $distDir -Force | Out-Null

Write-Host "=== 2. Publicando PCS5.exe (win-x64) ===" -ForegroundColor Cyan
$scFlag = if ($FrameworkDependent) { "false" } else { "true" }
dotnet publish (Join-Path $repoRoot "windows-app-shell\PCS5.csproj") `
    -c Release `
    -r win-x64 `
    --self-contained $scFlag `
    -o $stagingDir `
    -v minimal
if ($LASTEXITCODE -ne 0) { throw "Falha no dotnet publish do PCS5 (exit $LASTEXITCODE)" }

Get-ChildItem -Path $stagingDir -Filter "*.pdb" -Recurse | Remove-Item -Force -ErrorAction SilentlyContinue

Write-Host "=== 3. Copiando interface PS5 (web-ps5-ui/public) ===" -ForegroundColor Cyan
$uiDest = Join-Path $stagingDir "web-ps5-ui\public"
New-Item -ItemType Directory -Path $uiDest -Force | Out-Null
Copy-Item -Path (Join-Path $repoRoot "web-ps5-ui\public\*") -Destination $uiDest -Recurse -Force

Write-Host "=== 4. Copiando motor grafico Vulkan/DX12 (runtime/pcsx2) ===" -ForegroundColor Cyan
$pcsx2Src = Join-Path $repoRoot "runtime\pcsx2"
$pcsx2Dest = Join-Path $stagingDir "runtime\pcsx2"
if (Test-Path $pcsx2Src) {
    New-Item -ItemType Directory -Path $pcsx2Dest -Force | Out-Null
    $excludeDirs = @("inis", "logs", "cache", "sstates", "snaps", "textures", "cheats", "memcards", "bios", "videos", "dumps", "inputprofiles")
    Get-ChildItem -Path $pcsx2Src | ForEach-Object {
        if ($_.PSIsContainer -and ($excludeDirs -contains $_.Name.ToLowerInvariant())) { return }
        Copy-Item -Path $_.FullName -Destination (Join-Path $pcsx2Dest $_.Name) -Recurse -Force
    }
    "" | Set-Content -Path (Join-Path $pcsx2Dest "portable.ini") -Encoding ASCII
}

Write-Host "=== 4a. Copiando motor grafico PlayStation 3 Vulkan (runtime/rpcs3) ===" -ForegroundColor Cyan
$rpcs3Src = Join-Path $repoRoot "runtime\rpcs3"
$rpcs3Dest = Join-Path $stagingDir "runtime\rpcs3"
if (Test-Path $rpcs3Src) {
    New-Item -ItemType Directory -Path $rpcs3Dest -Force | Out-Null
    $rpcs3ExcludeDirs = @("dev_hdd0", "dev_hdd1", "dev_flash", "dev_flash2", "dev_flash3", "dev_usb000", "config", "guiconfigs", "logs", "cache", "savestates", "screenshots", "captures", "patches", "recordings")
    Get-ChildItem -Path $rpcs3Src | ForEach-Object {
        if ($_.PSIsContainer -and ($rpcs3ExcludeDirs -contains $_.Name.ToLowerInvariant())) { return }
        if (-not $_.PSIsContainer -and ($_.Name -match "\.(log|gz)$")) { return }
        Copy-Item -Path $_.FullName -Destination (Join-Path $rpcs3Dest $_.Name) -Recurse -Force
    }
}

if ($IncludeBios) {
    Write-Host "=== 4b. Incluindo data\bios (-IncludeBios) ===" -ForegroundColor Yellow
    $biosSrc = Join-Path $repoRoot "data\bios"
    $biosDest = Join-Path $stagingDir "data\bios"
    if (Test-Path $biosSrc) {
        New-Item -ItemType Directory -Path $biosDest -Force | Out-Null
        Copy-Item -Path (Join-Path $biosSrc "*") -Destination $biosDest -Recurse -Force
    }
}

Write-Host "=== 5. Compactando pacote interno (pcs5-payload.zip) ===" -ForegroundColor Cyan
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::CreateFromDirectory($stagingDir, $payloadZip, [System.IO.Compression.CompressionLevel]::Optimal, $false)
$zipMb = [Math]::Round((Get-Item $payloadZip).Length / 1MB, 1)
Write-Host "Payload compactado: $zipMb MB" -ForegroundColor Gray

Write-Host "=== 6. Compilando instalador moderno PS5 (dist\PCS5-Setup.exe) ===" -ForegroundColor Cyan
try {
    dotnet publish (Join-Path $installerAppDir "PCS5-Setup.csproj") `
        -c Release `
        -r win-x64 `
        --self-contained true `
        -p:PublishSingleFile=true `
        -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:EnableCompressionInSingleFile=true `
        -o $outTempDir `
        -v minimal
    if ($LASTEXITCODE -ne 0) { throw "Falha ao compilar PCS5-Setup.exe (exit $LASTEXITCODE)" }

    $finalExe = Join-Path $distDir "PCS5-Setup.exe"
    Copy-Item -Path (Join-Path $outTempDir "PCS5-Setup.exe") -Destination $finalExe -Force
    $fi = Get-Item $finalExe
    $mb = [Math]::Round($fi.Length / 1MB, 1)
    Write-Host "MODERN_INSTALLER_READY: $($fi.FullName) ($mb MB)" -ForegroundColor Green
}
finally {
    if (Test-Path $payloadZip) { Remove-Item $payloadZip -Force -ErrorAction SilentlyContinue }
    if (Test-Path $outTempDir) { Remove-Item $outTempDir -Recurse -Force -ErrorAction SilentlyContinue }
}
