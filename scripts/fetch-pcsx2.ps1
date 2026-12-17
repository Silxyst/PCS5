# Fetches the latest official PCSX2 Windows x64 Qt portable build into runtime/pcsx2/
$ErrorActionPreference = "Stop"
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$repoRoot = Split-Path -Parent $PSScriptRoot
$destDir = Join-Path $repoRoot "runtime\pcsx2"
$exeCheck = Join-Path $destDir "pcsx2-qt.exe"

if (Test-Path $exeCheck) {
    Write-Host "PCSX2 already installed at $exeCheck"
    exit 0
}

Write-Host "Querying latest official PCSX2 release from GitHub..."
$headers = @{ "User-Agent" = "PCS5-Updater/1.0" }
$release = Invoke-RestMethod -Uri "https://api.github.com/repos/PCSX2/pcsx2/releases/latest" -Headers $headers
$asset = $release.assets | Where-Object { $_.name -match "windows-x64-Qt\.(7z|zip)$" } | Select-Object -First 1

if (-not $asset) {
    # Fallback to pre-releases/tags if latest has no Qt asset
    $releases = Invoke-RestMethod -Uri "https://api.github.com/repos/PCSX2/pcsx2/releases?per_page=10" -Headers $headers
    foreach ($r in $releases) {
        $asset = $r.assets | Where-Object { $_.name -match "windows-x64-Qt\.(7z|zip)$" } | Select-Object -First 1
        if ($asset) { $release = $r; break }
    }
}

if (-not $asset) {
    throw "Could not find windows-x64-Qt asset in PCSX2 GitHub releases."
}

Write-Host "Found: $($release.tag_name) -> $($asset.name) ($([Math]::Round($asset.size / 1MB, 1)) MB)"
New-Item -ItemType Directory -Force -Path $destDir | Out-Null
$tmpFile = Join-Path $env:TEMP $asset.name

Write-Host "Downloading $($asset.browser_download_url)..."
Invoke-WebRequest -Uri $asset.browser_download_url -OutFile $tmpFile -Headers $headers -UseBasicParsing

Write-Host "Extracting to $destDir..."
if ($asset.name.EndsWith(".zip")) {
    Expand-Archive -Path $tmpFile -DestinationPath $destDir -Force
} else {
    # Windows 10/11 built-in tar.exe (bsdtar) supports .7z extraction natively!
    $7z = Get-Command 7z.exe -ErrorAction SilentlyContinue
    if ($7z) {
        & $7z.Source x $tmpFile "-o$destDir" -y | Out-Null
    } else {
        & tar.exe -xf $tmpFile -C $destDir
        if ($LASTEXITCODE -ne 0) {
            throw "Extraction of .7z failed. Install 7-Zip or ensure Windows tar.exe supports 7z."
        }
    }
}

Remove-Item $tmpFile -Force -ErrorAction SilentlyContinue

# Flatten if extracted inside a single nested folder
if (-not (Test-Path $exeCheck)) {
    $found = Get-ChildItem -Path $destDir -Filter "pcsx2-qt.exe" -Recurse | Select-Object -First 1
    if ($found) {
        $subDir = $found.Directory.FullName
        if ($subDir -ne $destDir) {
            Get-ChildItem -Path $subDir | Move-Item -Destination $destDir -Force
            Remove-Item $subDir -Recurse -Force -ErrorAction SilentlyContinue
        }
    }
}

if (-not (Test-Path $exeCheck)) {
    throw "pcsx2-qt.exe not found after extraction!"
}

# Create portable.ini so PCSX2 keeps all configs inside runtime/pcsx2/
Set-Content -Path (Join-Path $destDir "portable.ini") -Value "" -Encoding ASCII
Write-Host "PCSX2_FETCH_OK: $exeCheck"
