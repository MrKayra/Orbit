@echo off
title Orbit 3.47.40  /  Setup
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -STA -ExecutionPolicy Bypass -File "%~dp0Setup.ps1" %*
set "result=%errorlevel%"
if not "%result%"=="2" pause
exit /b %result%
