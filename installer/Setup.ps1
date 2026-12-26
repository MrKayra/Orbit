param([string]$GamePath,[switch]$NoShortcuts,[switch]$NonInteractive,
 [ValidateSet('Install','Update','Repair','Uninstall','Copy','Auto')][string]$Action='Auto',
 [string]$CopyFrom)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'InstallerSupport.ps1')
function Pick($options,$prompt){
 for($i=0;$i -lt $options.Count;$i++){Write-Host ("  [{0}] {1}" -f ($i+1),$options[$i])}
 Write-Host '  [0] Cancel' -ForegroundColor DarkGray
 do {$answer=Read-Host "  $prompt"}until($answer -match '^\d{1,3}$' -and [int]$answer -le $options.Count)
 if([int]$answer -eq 0){exit 2}
 return ([int]$answer-1)
}
function Digest($file){(Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash}
function Backup-File($path,$relative){
 $dest=Join-Path $backup $relative
 [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($dest))
 [IO.File]::Copy($path,$dest)
}
function Put-File($src,$dest,$relative){
 [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($dest))
 $tmp=$dest+'.'+[guid]::NewGuid().ToString('N')+'.tmp'
 try{
  [IO.File]::Copy($src,$tmp)
  if((Digest $tmp) -ne (Digest $src)){throw 'Copy verification failed.'}
  if([IO.File]::Exists($dest)){
   Backup-File $dest $relative
   [IO.File]::Replace($tmp,$dest,[System.Management.Automation.Language.NullString]::Value)
  }else{[IO.File]::Move($tmp,$dest)}
 }finally{if([IO.File]::Exists($tmp)){[IO.File]::Delete($tmp)}}
}
try{
 Write-Host "`n  ORBIT   /   3.47.40`n" -ForegroundColor Cyan
 if(Get-Process -Name 'Among Us' -ErrorAction SilentlyContinue){throw 'Close Among Us first.'}
 Write-Host '  Checking package...' -ForegroundColor DarkGray
 $manifest=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'Package.json') -Raw | ConvertFrom-Json
 Assert-OrbitBundle $PSScriptRoot $manifest
 $plugin='BepInEx\plugins\OrbitMenu\OrbitMenu.dll'
 $settings=@('BepInEx\config\local.orbit.practice.cfg','BepInEx\config\OrbitMenu\profiles.json')
 $copies=@(Get-OrbitCopies | Where-Object {$_ -and (Test-Path -LiteralPath (Join-Path $_ 'Among Us.exe') -PathType Leaf)} | ForEach-Object {[IO.Path]::GetFullPath($_).TrimEnd('\')} | Sort-Object -Unique)
 if(!$GamePath){
  if($NonInteractive){throw 'Specify -GamePath.'}
  $labels=@(foreach($path in $copies){
   $state=if(Test-Path -LiteralPath (Join-Path $path $plugin)){'Installed'}else{'Detected'}
   $arch=try{Get-OrbitGameArchitecture $path}catch{'Unknown'}
   '{0} | {1} | {2}   {3}' -f (Get-OrbitStore $path),$arch,$state,$path
  })
  $index=Pick ($labels+@('Browse for Among Us.exe')) 'Game'
  $GamePath=if($index -eq $copies.Count){Select-OrbitGameFolder}else{$copies[$index]}
 }
 $root=Resolve-OrbitGameFolder $GamePath
 Assert-OrbitGame $root '' $manifest
 $arch=Get-OrbitGameArchitecture $root
 $store=Get-OrbitStore $root
 $key=Get-OrbitKey $root
 $base=Join-Path $env:LOCALAPPDATA 'OrbitLauncher'
 $record=Join-Path $base "games\$key.txt"
 $backup=Join-Path $base ("backups\$key\"+(Get-Date -Format 'yyyyMMdd-HHmmss-fff'))
 $payload=Join-Path $PSScriptRoot $(if($arch -eq 'x86'){'install-x86'}else{'install'})
 $dll=Join-Path $root $plugin
 $installed=Test-Path -LiteralPath $dll

 $known=$installed -or (Test-Path -LiteralPath $record)
 Write-Host "  $store / $arch   $root" -ForegroundColor Cyan
 if($Action -eq 'Auto'){
  if($NonInteractive){$Action=if($installed){'Update'}else{'Install'}}
  else{
   $choices=if($installed){@('Update','Repair','Copy','Uninstall')}elseif($known){@('Install','Repair')}else{@('Install')}
   $names=@{Update='Update plugin and shortcuts';Repair='Repair loader, plugin and shortcuts';Copy='Copy settings and profiles';Uninstall='Uninstall Orbit (keep loader and settings)';Install='Install Orbit'}
   $Action=$choices[(Pick @($choices | ForEach-Object {$names[$_]}) 'Action')]
  }
 }
 if($Action -in @('Update','Copy','Uninstall') -and !$installed){throw 'Orbit is missing. Choose Install or Repair.'}
 if($Action -eq 'Repair' -and !$known){throw 'Unknown loader. Select a clean game copy.'}
 if($Action -eq 'Install' -and $installed){throw 'Already installed. Choose Update or Repair.'}
 if($Action -in @('Install','Copy') -and !$CopyFrom -and !$NonInteractive){
  $sources=@(foreach($other in $copies){
   if($other -ne $root -and ((Test-Path -LiteralPath (Join-Path $other $settings[0])) -or (Test-Path -LiteralPath (Join-Path $other $settings[1])))){$other}
  })
  $opts=@('Keep independent settings')+@(foreach($other in $sources){"Copy once from $(Get-OrbitStore $other) | $other"})+@('Browse for source game')
  $n=Pick $opts 'Settings'
  if($n -eq 0 -and $Action -eq 'Copy'){exit 2}
  if($n -gt 0){$CopyFrom=if($n -gt $sources.Count){Select-OrbitGameFolder}else{$sources[$n-1]}}
 }
 if($Action -eq 'Copy' -and !$CopyFrom){throw 'Specify -CopyFrom.'}
 if($CopyFrom){
  $CopyFrom=Resolve-OrbitGameFolder $CopyFrom
  if($CopyFrom -eq $root){throw 'Select a different source.'}
  $files=@($settings | Where-Object {Test-Path -LiteralPath (Join-Path $CopyFrom $_) -PathType Leaf})
  if(!$files.Count){throw 'No saved Orbit settings found. Run Orbit on the source copy first.'}
 }
 if(!$NonInteractive){
  if($CopyFrom){Write-Host "  Replace matching settings from $CopyFrom (backup first)."}
  if((Read-Host "  $Action on $store now? [y/N]") -ne 'y'){exit 2}
 }
 $probe=Join-Path $root ([guid]::NewGuid().ToString('N')+'.tmp')
 try{[IO.File]::WriteAllText($probe,'');[IO.File]::Delete($probe)}catch{throw 'No write access. Run Setup.cmd as administrator.'}
 if($Action -eq 'Uninstall'){
  Backup-File $dll $plugin
  [IO.File]::Delete($dll)
  $desktop=[Environment]::GetFolderPath('Desktop')
  foreach($mode in 'Orbit','Vanilla','Choose mode'){
   $link=Join-Path $desktop "Among Us - $mode - $store $key.lnk"
   if(!$NoShortcuts -and (Test-Path -LiteralPath $link)){
    $shortcut=(New-Object -ComObject WScript.Shell).CreateShortcut($link)
    if($shortcut.Arguments.Contains($root)){[IO.File]::Delete($link)}
   }
  }
  Write-Host "  Orbit removed. Loader and settings kept. Backup: $backup"
  return
 }
 if($Action -ne 'Copy'){
  if($Action -eq 'Update'){Assert-OrbitExistingLoader $root $payload}
  if($Action -eq 'Install' -and !$known){
   foreach($item in Get-ChildItem -LiteralPath $payload -Force){
    if(Test-Path -LiteralPath (Join-Path $root $item.Name)){throw "Existing $($item.Name) found. Use a clean copy or repair an existing Orbit installation."}
   }
  }
  [void][IO.Directory]::CreateDirectory((Split-Path $record))
  Write-Host "  Applying $Action..."
  if($Action -ne 'Update'){
   $todo=@(foreach($item in Get-ChildItem -LiteralPath $payload -File -Recurse -Force){
    $rel=$item.FullName.Substring($payload.Length+1)
    if($rel -eq $plugin){continue}
    $target=Join-Path $root $rel
    if(Test-Path -LiteralPath $target){
     if($rel -like 'BepInEx\config\*'){continue}
     if($rel -eq 'doorstop_config.ini' -and [IO.File]::ReadAllText($target) -match '(?m)^enabled\s*=\s*(true|false)\s*$'){continue}
     if((Digest $target) -eq (Digest $item.FullName)){continue}
     if($Action -ne 'Repair'){throw 'Loader differs. Choose Repair.'}
    }
    $rel
   })
   [IO.File]::WriteAllText($record,$root)
   foreach($rel in $todo){Put-File (Join-Path $payload $rel) (Join-Path $root $rel) $rel}
  }
  Put-File (Join-Path $payload $plugin) $dll $plugin
  if((Digest $dll) -ne $manifest.PluginSHA256){throw 'Plugin verification failed.'}
  [IO.File]::WriteAllText($record,$root)
  if($store -ne 'Steam'){Enable-OrbitInteropUpdates $root}
  $optOut=[IO.Path]::ChangeExtension($record,'.no-shortcuts')
  if($NoShortcuts){[IO.File]::WriteAllText($optOut,'1')}
  else{
   if([IO.File]::Exists($optOut)){[IO.File]::Delete($optOut)}
   try{& (Join-Path $PSScriptRoot 'Create-Shortcuts.ps1') -GamePath $root | Out-Null}
   catch{Write-Warning "Shortcut creation failed: $_"}
  }
 }
 if($CopyFrom){foreach($rel in $files){Put-File (Join-Path $CopyFrom $rel) (Join-Path $root $rel) $rel}}
 Write-Host "  Done. $store | Orbit 3.47.40 | F1 opens the menu." -ForegroundColor Green
 if(Test-Path -LiteralPath $backup){Write-Host "  Backup: $backup"}
}catch{Write-Host "  $($_.Exception.Message)" -ForegroundColor Yellow;exit 1}
