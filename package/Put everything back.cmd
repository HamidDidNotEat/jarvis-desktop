@echo off
title Jarvis Desktop
echo.
echo  This puts your own Windows back and closes Jarvis Desktop.
echo  It also works when the app itself is broken.
echo.
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0restore.ps1"
echo.
pause
