@echo off
setlocal
cd /d "%~dp0"
if exist "artifacts\CriticalNodes-win-x64\CriticalNodes.WinForms.exe" (
  start "" "artifacts\CriticalNodes-win-x64\CriticalNodes.WinForms.exe"
  exit /b
)
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0build.ps1" -SkipTests
if errorlevel 1 (
  pause
  exit /b 1
)
start "" "%~dp0src\CriticalNodes.WinForms\bin\Release\net10.0-windows\CriticalNodes.WinForms.exe"
