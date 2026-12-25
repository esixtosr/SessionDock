@echo off
setlocal
title SessionDock setup
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -ExecutionPolicy Bypass -File "%~dp0Install-Local.ps1"
set "setupResult=%errorlevel%"
if not "%setupResult%"=="0" echo Installation did not complete. See the message above.
pause
exit /b %setupResult%
