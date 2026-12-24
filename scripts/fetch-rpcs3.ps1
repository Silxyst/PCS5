# language: PowerShell, file: scripts/fetch-rpcs3.ps1, target: Fetch official RPCS3 Windows x64 portable build into runtime/rpcs3/
$ErrorActionPreference = "Stop"
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$repoRoot = Split-Path -Parent $PSScriptRoot
$destDir = Join-Path $repoRoot "runtime\rpcs3"
$exeCheck = Join-Path $destDir "rpcs3.exe"

if (Test-Path $exeCheck) {
    Write-Host "RPCS3 already installed at $exeCheck"
    exit 0
}

Write-Host "Querying latest official RPCS3 Windows release from GitHub..."
$headers = @{ "User-Agent" = "PCS5-Builder/2.0" }
$release = Invoke-RestMethod -Uri "https://api.github.com/repos/RPCS3/rpcs3-binaries-win/releases/latest" -Headers $headers
$asset = $release.assets | Where-Object { $_.name -match "_win64_msvc\.7z$" } | Select-Object -First 1

if (-not $asset) {
    $asset = $release.assets | Where-Object { $_.name -match "\.7z$" -and $_.name -notmatch "\.sha256$" } | Select-Object -First 1
}

if (-not $asset) {
    throw "Could not find Windows x64 .7z asset in RPCS3/rpcs3-binaries-win releases."
}

Write-Host "Found: $($release.tag_name) -> $($asset.name) ($([Math]::Round($asset.size / 1MB, 1)) MB)"
New-Item -ItemType Directory -Force -Path $destDir | Out-Null
$tmpFile = Join-Path $env:TEMP $asset.name

Write-Host "Downloading $($asset.browser_download_url)..."
Invoke-WebRequest -Uri $asset.browser_download_url -OutFile $tmpFile -Headers $headers -UseBasicParsing

Write-Host "Extracting to $destDir..."
$7z = Get-Command 7z.exe -ErrorAction SilentlyContinue
if ($7z) {
    & $7z.Source x $tmpFile "-o$destDir" -y | Out-Null
} else {
    & tar.exe -xf $tmpFile -C $destDir
    if ($LASTEXITCODE -ne 0) {
        throw "Extraction of .7z failed via tar.exe (exit $LASTEXITCODE)."
    }
}

Remove-Item $tmpFile -Force -ErrorAction SilentlyContinue

# Flatten if extracted inside a single nested folder
if (-not (Test-Path $exeCheck)) {
    $found = Get-ChildItem -Path $destDir -Filter "rpcs3.exe" -Recurse | Select-Object -First 1
    if ($found) {
        $subDir = $found.Directory.FullName
        if ($subDir -ne $destDir) {
            Get-ChildItem -Path $subDir | Move-Item -Destination $destDir -Force
            Remove-Item $subDir -Recurse -Force -ErrorAction SilentlyContinue
        }
    }
}

if (-not (Test-Path $exeCheck)) {
    throw "rpcs3.exe not found after extraction!"
}

Write-Host "RPCS3_FETCH_OK: $exeCheck"
