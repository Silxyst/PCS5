@echo off
title PCS5 — Emulador PlayStation 2 (Núcleo Próprio + Interface PS5)
cd /d "%~dp0"
if exist "PCS5-App\PCS5.exe" (
  start "" "PCS5-App\PCS5.exe"
) else (
  echo PCS5-App\PCS5.exe nao encontrado. Execute dotnet publish em windows-app-shell\PCS5.csproj.
  pause
)
