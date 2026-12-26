param([string]$GamePath,[string]$LauncherRoot=(Join-Path ([Environment]::GetFolderPath('UserProfile')) 'AppData\Local\OrbitLauncher'),[string]$DesktopPath=[Environment]::GetFolderPath('Desktop'),[string[]]$SearchRoots,[string]$DocumentsRoot=[Environment]::GetFolderPath('MyDocuments'))
$ErrorActionPreference='Stop'
if(!$GamePath){$GamePath=(Get-Content -LiteralPath (Join-Path $PSScriptRoot 'device-install.json') -Raw | ConvertFrom-Json).GamePath}
. (Join-Path $PSScriptRoot 'InstallerSupport.ps1')
$label=(Get-OrbitStore $GamePath)+' '+(Get-OrbitKey $GamePath)
$desktop=$DesktopPath
New-Item -ItemType Directory -Path $LauncherRoot -Force | Out-Null
foreach($file in @('Launch.ps1','InstallerSupport.ps1','EpicPreflight.cs')){Copy-Item -LiteralPath (Join-Path $PSScriptRoot $file) -Destination (Join-Path $LauncherRoot $file) -Force}
$shell=New-Object -ComObject WScript.Shell
$powershell=Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
$launcher=Join-Path $LauncherRoot 'Launch.ps1'
$gameExe=Join-Path $GamePath 'Among Us.exe'
$shortcutStaging=Join-Path $PSScriptRoot 'launcher-state\shortcuts'
New-Item -ItemType Directory -Path $shortcutStaging -Force | Out-Null
foreach($item in @(@{Name='Among Us - Orbit';Mode='Orbit'},@{Name='Among Us - Vanilla';Mode='Vanilla'},@{Name='Among Us - Choose mode';Mode='Choose'})) {
 $shortcutFile=Join-Path $shortcutStaging ($item.Name+' - '+$label+'.lnk')
 $shortcut=$shell.CreateShortcut($shortcutFile)
 $shortcut.TargetPath=$powershell
 $shortcut.Arguments='-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -STA -File "'+$launcher+'" -Mode '+$item.Mode+' -GamePath "'+$GamePath+'"'
 $shortcut.WorkingDirectory=$LauncherRoot
 $shortcut.IconLocation=$gameExe+',0'
 $shortcut.Description='Launch your selected Among Us installation in '+$item.Mode+' mode.'
 $shortcut.Save()
 Copy-Item -LiteralPath $shortcutFile -Destination (Join-Path $desktop ($item.Name+' - '+$label+'.lnk')) -Force
}
