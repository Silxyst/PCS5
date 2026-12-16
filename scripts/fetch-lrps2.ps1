param(
    [switch]$Force
)

$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
$destDir = Join-Path $repoRoot 'pcs5-core\native\win-x64'
$destDll = Join-Path $destDir 'pcsx2_libretro.dll'
$url = 'https://buildbot.libretro.com/nightly/windows/x86_64/latest/pcsx2_libretro.dll.zip'

if ((Test-Path $destDll) -and -not $Force) {
    $size = (Get-Item $destDll).Length
    Write-Host "pcsx2_libretro.dll already exists ($size bytes): $destDll"
    Write-Host "Use -Force to re-download."
    exit 0
}

New-Item -ItemType Directory -Force -Path $destDir | Out-Null

$tmpZip = Join-Path ([System.IO.Path]::GetTempPath()) ("pcsx2_libretro_" + [System.Guid]::NewGuid().ToString('N') + '.zip')
$tmpExtract = Join-Path ([System.IO.Path]::GetTempPath()) ("pcsx2_libretro_" + [System.Guid]::NewGuid().ToString('N'))

try {
    Write-Host "Downloading $url ..."
    Invoke-WebRequest -Uri $url -OutFile $tmpZip -UseBasicParsing

    New-Item -ItemType Directory -Force -Path $tmpExtract | Out-Null
    Expand-Archive -Path $tmpZip -DestinationPath $tmpExtract -Force

    $dll = Get-ChildItem -Path $tmpExtract -Recurse -Filter 'pcsx2_libretro.dll' | Select-Object -First 1
    if (-not $dll) {
        throw "pcsx2_libretro.dll not found inside downloaded archive."
    }

    Copy-Item -Path $dll.FullName -Destination $destDll -Force
    $size = (Get-Item $destDll).Length
    Write-Host "Downloaded pcsx2_libretro.dll ($size bytes) -> $destDll"
}
finally {
    if (Test-Path $tmpZip) { Remove-Item -Path $tmpZip -Force -ErrorAction SilentlyContinue }
    if (Test-Path $tmpExtract) { Remove-Item -Path $tmpExtract -Recurse -Force -ErrorAction SilentlyContinue }
}
