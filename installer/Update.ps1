param([string]$GamePath,[switch]$NoShortcuts)
& (Join-Path $PSScriptRoot 'Setup.ps1') -GamePath $GamePath -Action Update -NoShortcuts:$NoShortcuts
