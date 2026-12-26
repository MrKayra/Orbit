param(
 [ValidateSet('Choose','Orbit','Vanilla')][string]$Mode='Choose',
 [string]$GamePath
)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'InstallerSupport.ps1')
if(!$GamePath){$GamePath=Select-OrbitGameFolder}
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
if(!('OrbitWindow' -as [type])){
 Add-Type -TypeDefinition 'using System; using System.Runtime.InteropServices; public static class OrbitWindow { [DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr window, int command); [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr window); }'
}
function Show-OrbitGameWindow {
 $deadline=(Get-Date).AddSeconds(30)
 while((Get-Date) -lt $deadline){
  foreach($process in @(Get-Process -Name 'Among Us' -ErrorAction SilentlyContinue)){
   try {
    $process.Refresh()
    $window=$process.MainWindowHandle
    if($window -ne [IntPtr]::Zero){
     [OrbitWindow]::ShowWindowAsync($window,9) | Out-Null
     [OrbitWindow]::SetForegroundWindow($window) | Out-Null
     return
    }
   } catch {}
  }
  Start-Sleep -Milliseconds 250
 }
}
function Start-OrbitChoice([string]$Choice) {
 $gameRoot=(Resolve-Path -LiteralPath $GamePath).Path
 if(!(Test-Path -LiteralPath (Join-Path $gameRoot 'Among Us.exe'))){throw 'Among Us was not found.'}
 if(Get-Process -Name 'Among Us' -ErrorAction SilentlyContinue){throw 'Close the running game before switching between Orbit and vanilla.'}

 $configPath=Join-Path $gameRoot 'doorstop_config.ini'
 if(!(Test-Path -LiteralPath $configPath)){throw 'The Orbit loader configuration is missing. Install Orbit first.'}
 $config=[IO.File]::ReadAllText($configPath)
 $loaderEnableMatches=[regex]::Matches($config,'(?m)^enabled\s*=\s*(true|false)\s*$')
 if($loaderEnableMatches.Count -ne 1){throw 'The loader configuration has an unexpected format. No changes were made.'}
 $stateDir=Join-Path $PSScriptRoot 'launcher-state'
 New-Item -ItemType Directory -Path $stateDir -Force | Out-Null
 $backup=Join-Path $stateDir 'doorstop_config.before-launcher.ini'
 if(!(Test-Path -LiteralPath $backup)){Copy-Item -LiteralPath $configPath -Destination $backup}
 $desired=if($Choice -eq 'Orbit'){'true'}else{'false'}
 $replacement=[regex]::Replace($config,'(?m)^(enabled\s*=\s*)(true|false)(\s*)$',('${1}'+$desired+'${3}'))
 # Preserve the original encoding's UTF-8 BOM and all unrelated configuration.
 $configBytes=[IO.File]::ReadAllBytes($configPath)
 $hasBom=$configBytes.Length -ge 3 -and $configBytes[0] -eq 239 -and $configBytes[1] -eq 187 -and $configBytes[2] -eq 191
 if($replacement -ne $config){[IO.File]::WriteAllText($configPath,$replacement,[Text.UTF8Encoding]::new($hasBom))}
 # The first enable/disable toggle is recoverable from the backup; modes remain
 # selected until the next launcher choice.
 $store=Get-OrbitStore $gameRoot
 try {$launchUri=Get-OrbitLaunchUri $gameRoot $store}
 catch {
    if($store -ne 'Epic'){throw}
    $answer=[Windows.Forms.MessageBox]::Show("$Choice mode saved. Epic launch information is missing. Try opening Among Us.exe directly? Epic sign-in may require starting from your library instead.","Orbit - Epic Games","YesNo","Information")
    if($answer -eq 'Yes'){
      Start-Process -FilePath (Join-Path $gameRoot 'Among Us.exe') -WorkingDirectory $gameRoot
    }
    return
 }
 if($store -eq 'Standalone'){
     Start-Process -FilePath $launchUri -WorkingDirectory $gameRoot -WindowStyle Normal
 }else{Start-Process -FilePath $launchUri -WindowStyle Normal}
 Show-OrbitGameWindow
}
if($Mode -ne 'Choose') {
 try {Start-OrbitChoice $Mode} catch {[Windows.Forms.MessageBox]::Show($_.Exception.Message,'Among Us launcher','OK','Warning') | Out-Null}
 exit
}
[Windows.Forms.Application]::EnableVisualStyles()
$form=[Windows.Forms.Form]::new()
$form.Text='Orbit | '+(Get-OrbitStore $GamePath)+' | '+$GamePath
$form.ClientSize=[Drawing.Size]::new(540,290)
$form.StartPosition='CenterScreen'
$form.FormBorderStyle='FixedDialog'
$form.MaximizeBox=$false
$form.BackColor=[Drawing.Color]::FromArgb(16,21,30)
$form.ForeColor=[Drawing.Color]::FromArgb(232,237,246)
$form.Font=[Drawing.Font]::new('Segoe UI',10)
$heading=[Windows.Forms.Label]::new()
$heading.Text='Choose how to play'
$heading.Font=[Drawing.Font]::new('Segoe UI',22,[Drawing.FontStyle]::Bold)
$heading.Location=[Drawing.Point]::new(28,24)
$heading.Size=[Drawing.Size]::new(484,45)
$form.Controls.Add($heading)
$description=[Windows.Forms.Label]::new()
$description.Text='Launch your selected game installation with Orbit or vanilla. Close the game before switching.'
$description.Location=[Drawing.Point]::new(31,82)
$description.Size=[Drawing.Size]::new(475,48)
$description.ForeColor=[Drawing.Color]::FromArgb(162,175,193)
$form.Controls.Add($description)
foreach($choice in @('Orbit','Vanilla')) {
 $button=[Windows.Forms.Button]::new()
 $button.Text=if($choice -eq 'Orbit'){'Play with Orbit'}else{'Play vanilla'}
 $button.Tag=$choice
 $button.Location=[Drawing.Point]::new($(if($choice -eq 'Orbit'){30}else{279}),143)
 $button.Size=[Drawing.Size]::new(231,66)
 $button.FlatStyle='Flat'
 $button.FlatAppearance.BorderSize=0
 $button.BackColor=if($choice -eq 'Orbit'){[Drawing.Color]::FromArgb(37,101,106)}else{[Drawing.Color]::FromArgb(43,54,72)}
 $button.ForeColor=$form.ForeColor
 $button.Font=[Drawing.Font]::new('Segoe UI',12,[Drawing.FontStyle]::Bold)
 $button.Add_Click({
  try {Start-OrbitChoice ([string]$this.Tag);$form.Close()}
  catch {[Windows.Forms.MessageBox]::Show($_.Exception.Message,'Among Us launcher','OK','Warning') | Out-Null}
 })
 $form.Controls.Add($button)
}
$note=[Windows.Forms.Label]::new()
$note.Text='Vanilla disables BepInEx. Your Orbit settings stay saved.'
$note.Location=[Drawing.Point]::new(31,233)
$note.Size=[Drawing.Size]::new(478,32)
$note.ForeColor=$description.ForeColor
$form.Controls.Add($note)
[void]$form.ShowDialog()
$form.Dispose()
