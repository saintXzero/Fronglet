@echo off
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0tools\Run-Hd2dWorldPreview.ps1"
if errorlevel 1 pause
