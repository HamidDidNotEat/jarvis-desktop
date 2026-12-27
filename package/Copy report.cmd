@echo off
title Jarvis Desktop
echo.
echo  One moment. This collects what the app did and what went wrong.
start "" /wait "%~dp0JarvisDesktop.exe" --report
echo.
if errorlevel 1 (echo  The report could not be copied. It is in %%LOCALAPPDATA%%\Jarvis Desktop\reports) else (echo  The report is copied. Paste it in the chat with Ctrl+V.)
echo.
pause
