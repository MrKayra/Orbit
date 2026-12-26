param([string]$GamePath)
& (Join-Path $PSScriptRoot 'Setup.ps1') -GamePath $GamePath -Action Uninstall
