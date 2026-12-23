@echo off
chcp 65001 >nul
set "SCRIPT=%~dp0scripts\CreateShortcut.ps1"
if not exist "%SCRIPT%" set "SCRIPT=%~dp0CreateShortcut.ps1"
powershell -NoProfile -ExecutionPolicy Bypass -File "%SCRIPT%"
if errorlevel 1 (
  echo.
  echo Failed to create shortcuts.
)
pause
