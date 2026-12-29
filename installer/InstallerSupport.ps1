function Get-OrbitGameArchitecture([string]$Root) {
    $path=Join-Path $Root 'Among Us.exe'
    $stream=[IO.File]::OpenRead($path)
    try {
        $reader=[IO.BinaryReader]::new($stream)
        try {
            if($stream.Length -lt 64 -or $reader.ReadUInt16() -ne 0x5A4D){throw 'Among Us.exe is not a valid Windows executable.'}
            $stream.Position=0x3C
            $pe=$reader.ReadUInt32()
            if($pe -lt 64 -or [long]$pe+6 -gt $stream.Length){throw 'Among Us.exe has an invalid Windows header.'}
            $stream.Position=$pe
            if($reader.ReadUInt32() -ne 0x4550){throw 'Among Us.exe is not a valid Windows executable.'}
            $machine=$reader.ReadUInt16()
            if($machine -eq 0x014C){return 'x86'}
            if($machine -eq 0x8664){return 'x64'}
            throw 'Among Us.exe uses an unsupported Windows architecture.'
        } finally {$reader.Dispose()}
    } finally {$stream.Dispose()}
}
function Get-OrbitSteamLibraries([string]$SteamRoot) {
    if(!$SteamRoot){return}
    $SteamRoot
    $vdf=Join-Path $SteamRoot 'steamapps\libraryfolders.vdf'
    if(Test-Path -LiteralPath $vdf){
        $text=[IO.File]::ReadAllText($vdf)
        foreach($match in [regex]::Matches($text,'"path"\s+"((?:\\.|[^"\\])*)"')){
            $match.Groups[1].Value.Replace('\\','\')
        }
    }
}
function Assert-OrbitBundle([string]$Root,$Manifest) {
    $base=[IO.Path]::GetFullPath($Root).TrimEnd('\')+'\'
    if($Manifest.Version -ne '3.47.40' -or !$Manifest.Files){throw 'Missing or invalid Orbit 3.47.40 package manifest.'}
    foreach($entry in $Manifest.Files){
        $path=[IO.Path]::GetFullPath((Join-Path $base $entry.Path))
        if(!$path.StartsWith($base,[StringComparison]::OrdinalIgnoreCase)){throw 'Invalid package path.'}
        if(!(Test-Path -LiteralPath $path -PathType Leaf)){throw ('Missing package file: '+$entry.Path+'. Extract the complete ZIP first.')}
        if((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $entry.SHA256){throw ('Package verification failed: '+$entry.Path+'. Extract a fresh copy of the ZIP.')}
    }
}
function Assert-OrbitGame([string]$Root,[string]$ExpectedHash,$Manifest,[string]$EpicDataRoot=(Join-Path $env:ProgramData 'Epic')) {
    if(!(Test-Path -LiteralPath (Join-Path $Root 'Among Us.exe') -PathType Leaf)){throw 'Select the folder containing Among Us.exe.'}
    foreach($file in @('GameAssembly.dll','UnityPlayer.dll')){
        if(!(Test-Path -LiteralPath (Join-Path $Root $file) -PathType Leaf)){throw ("Among Us is missing $file. Check the selected game folder.")}
    }
    $identity=Join-Path $Root 'Among Us_Data\app.info'
    if(Test-Path -LiteralPath $identity -PathType Leaf){
        $lines=[IO.File]::ReadAllLines($identity)
        if($lines.Length -lt 2 -or $lines[0].Trim().TrimStart([char]0xFEFF) -ne 'Innersloth' -or $lines[1].Trim() -ne 'Among Us'){
            throw 'The selected folder does not identify itself as Among Us.'
        }
    }
    # Deliberately do not gate installation on a game version, Steam build,
    # Unity revision, metadata version or binary hash. Future game updates may
    # still need Orbit API changes, but the installer should not reject them.
}
function Select-OrbitGameFolder {
    Add-Type -AssemblyName System.Windows.Forms
    $picker=[Windows.Forms.OpenFileDialog]::new()
    try {
        $picker.Title='Select Among Us.exe in your game folder'
        $picker.Filter='Among Us executable (Among Us.exe)|Among Us.exe'
        $picker.CheckFileExists=$true
        if($picker.ShowDialog() -ne [Windows.Forms.DialogResult]::OK){throw 'Game selection cancelled. No files were changed.'}
        return [IO.Path]::GetDirectoryName($picker.FileName)
    } finally {$picker.Dispose()}
}
function Resolve-OrbitGameFolder([string]$Path) {
    $resolved=(Resolve-Path -LiteralPath $Path.Trim().Trim('"')).Path
    if(Test-Path -LiteralPath $resolved -PathType Leaf){
        if([IO.Path]::GetFileName($resolved) -ine 'Among Us.exe'){throw 'Select Among Us.exe or its containing folder.'}
        return [IO.Path]::GetDirectoryName($resolved)
    }
    return $resolved
}
function Get-OrbitEpicCompatibilityError([string]$Root,$Manifest) {
    try {
        if(!('OrbitInstaller.EpicPreflight' -as [type])){Add-Type -Path (Join-Path $PSScriptRoot 'EpicPreflight.cs')}
        return [OrbitInstaller.EpicPreflight]::Check($Root,[string]$Manifest.EpicGameVersion,[string]$Manifest.UnityVersion,[int]$Manifest.MetadataVersion,[string[]]$Manifest.RequiredMetadataSymbols)
    }catch{return ('Could not read game compatibility information: '+$_.Exception.Message)}
}
function Assert-OrbitExistingLoader([string]$Root,[string]$Payload) {
    $plugin=Join-Path $Root 'BepInEx\plugins\OrbitMenu\OrbitMenu.dll'
    if(!(Test-Path -LiteralPath $plugin -PathType Leaf)){throw 'A different or incomplete mod loader already exists. This installer will not overwrite it. Use a clean supported game installation.'}
    foreach($relative in @('winhttp.dll','BepInEx\core\BepInEx.Unity.IL2CPP.dll','dotnet\coreclr.dll')){
        $installed=Join-Path $Root $relative;$bundled=Join-Path $Payload $relative
        if(!(Test-Path -LiteralPath $installed -PathType Leaf) -or (Get-FileHash -LiteralPath $installed -Algorithm SHA256).Hash -ne (Get-FileHash -LiteralPath $bundled -Algorithm SHA256).Hash){
            throw 'The existing mod loader differs from this package. No files were changed.'
        }
    }
    $config=Join-Path $Root 'doorstop_config.ini'
    if(!(Test-Path -LiteralPath $config -PathType Leaf)){throw 'The existing loader configuration is missing. No files were changed.'}
}

function Get-OrbitSteamRoots {
    foreach($key in @('HKCU:\Software\Valve\Steam','HKLM:\SOFTWARE\WOW6432Node\Valve\Steam','HKLM:\SOFTWARE\Valve\Steam')){
        if(Test-Path -LiteralPath $key){
            try {$entry=Get-ItemProperty -LiteralPath $key -ErrorAction Stop}
            catch {continue}
            foreach($field in @('SteamPath','InstallPath')){if($entry.$field){$entry.$field}}
        }
    }
    if(${env:ProgramFiles(x86)}){Join-Path ${env:ProgramFiles(x86)} 'Steam'}
}
function Find-OrbitSteamGame([string[]]$SteamRoots,[string]$ExpectedHash,[string]$SavedGamePath) {
    $candidates=[Collections.Generic.List[string]]::new()
    if($SavedGamePath){$candidates.Add($SavedGamePath)}
    $libraries=[Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    foreach($steam in $SteamRoots){
        if(!$steam){continue}
        foreach($library in (Get-OrbitSteamLibraries $steam)){
            $library=[IO.Path]::GetFullPath($library.Replace('/','\')).TrimEnd('\')
            if(!$libraries.Add($library)){continue}
            $appManifest=Join-Path $library 'steamapps\appmanifest_945360.acf'
            if(Test-Path -LiteralPath $appManifest -PathType Leaf){
                $match=[regex]::Match([IO.File]::ReadAllText($appManifest),'"installdir"\s+"([^"\r\n]+)"')
                if($match.Success){
                    $common=[IO.Path]::GetFullPath((Join-Path $library 'steamapps\common')).TrimEnd('\')+'\'
                    $custom=[IO.Path]::GetFullPath((Join-Path $common $match.Groups[1].Value))
                    if($custom.StartsWith($common,[StringComparison]::OrdinalIgnoreCase)){$candidates.Add($custom)}
                }
            }
            $candidates.Add((Join-Path $library 'steamapps\common\Among Us'))
        }
    }
    $seen=[Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    $foundGame=$false
    foreach($candidate in $candidates){
        $candidate=[IO.Path]::GetFullPath($candidate.Replace('/','\')).TrimEnd('\')
        if(!$seen.Add($candidate)){continue}
        if(!(Test-Path -LiteralPath (Join-Path $candidate 'Among Us.exe') -PathType Leaf)){continue}
        $foundGame=$true
        try {Assert-OrbitGame $candidate $ExpectedHash $null;return (Resolve-Path -LiteralPath $candidate).Path}catch {continue}
    }
    if($foundGame){throw 'Among Us was found, but the selected installation is missing required game files or has an invalid identity.'}
    throw 'Among Us was not found in your Steam libraries. Install it through Steam, open Steam once, then run Setup.cmd again.'
}

# Epic Games Launcher v2 keeps a per-user, append-only installation journal.
function Get-OrbitEpicV2([string]$Journal=(Join-Path $env:LOCALAPPDATA 'com.epicgames.eglv2\installations.jsonl')) {
    if(!(Test-Path -LiteralPath $Journal -PathType Leaf)){return}
    $latest=@{}
    foreach($line in Get-Content -LiteralPath $Journal -Encoding UTF8 -ErrorAction SilentlyContinue){
        try {
            $row=ConvertFrom-Json -InputObject $line -ErrorAction Stop
            if(!$row.dir -or $row.launchExecutable -ine 'Among Us.exe'){continue}
            $folder=[IO.Path]::GetFullPath($row.dir).TrimEnd('\')
            $latest[$folder]=$row
        }catch{continue}
    }
    foreach($folder in $latest.Keys){
        $row=$latest[$folder]
        if($row.complete -ne $true -or !(Test-Path -LiteralPath (Join-Path $folder 'Among Us.exe') -PathType Leaf)){continue}
        $id=$row.namespace+':'+$row.itemId+':'+$row.artifactId
        if($id -match '^[a-zA-Z0-9_.-]+:[a-zA-Z0-9_.-]+:[a-zA-Z0-9_.-]+$'){
            [pscustomobject]@{Folder=$folder;Id=$id}
        }
    }
}
function Get-OrbitEpicGames([string]$DataRoot=(Join-Path $env:ProgramData 'Epic')) {
    $candidates=[Collections.Generic.List[string]]::new()
    if($DataRoot -eq (Join-Path $env:ProgramData 'Epic')){
        foreach($game in Get-OrbitEpicV2){$candidates.Add($game.Folder)}
    }
    $installed=Join-Path $DataRoot 'UnrealEngineLauncher\LauncherInstalled.dat'
    if(Test-Path -LiteralPath $installed -PathType Leaf){
        try {foreach($entry in ((Get-Content -LiteralPath $installed -Raw | ConvertFrom-Json).InstallationList)){if($entry.InstallLocation){$candidates.Add([string]$entry.InstallLocation)}}}catch{}
    }
    $manifests=Join-Path $DataRoot 'EpicGamesLauncher\Data\Manifests'
    if(Test-Path -LiteralPath $manifests -PathType Container){
        foreach($file in @(Get-ChildItem -LiteralPath $manifests -Filter '*.item' -File | Sort-Object Name)){
            try {$entry=Get-Content -LiteralPath $file.FullName -Raw | ConvertFrom-Json;if($entry.InstallLocation){$candidates.Add([string]$entry.InstallLocation)}}catch{}
        }
    }
    $seen=[Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    foreach($candidate in $candidates){
        try{$candidate=[IO.Path]::GetFullPath($candidate).TrimEnd('\')}catch{continue}
        if($seen.Add($candidate) -and (Test-Path -LiteralPath (Join-Path $candidate 'Among Us.exe') -PathType Leaf)){$candidate}
    }
}
function Get-OrbitStandaloneGames([string[]]$SearchRoots) {
    if($null -eq $SearchRoots){
        $SearchRoots=@($PSScriptRoot,(Split-Path -Parent $PSScriptRoot),
            (Join-Path ([Environment]::GetFolderPath('UserProfile')) 'Downloads'),
            (Join-Path ([Environment]::GetFolderPath('UserProfile')) 'Games'),
            [Environment]::GetFolderPath('Desktop'),[Environment]::GetFolderPath('MyDocuments'))
        foreach($drive in @(Get-PSDrive -PSProvider FileSystem)){
            $SearchRoots+=Join-Path $drive.Root 'Games'
            foreach($folder in @(Get-ChildItem -LiteralPath $drive.Root -Directory -ErrorAction SilentlyContinue)){
                if($folder.Name -match '(?i)among|games|repack'){$SearchRoots+=$folder.FullName}
            }
        }
    }
    $seen=[Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    $queue=[Collections.Generic.Queue[object]]::new()
    foreach($root in $SearchRoots){
        if($root -and (Test-Path -LiteralPath $root -PathType Container)){$queue.Enqueue(@{Path=$root;Depth=0})}
    }
    $visited=0
    while($queue.Count -gt 0 -and $visited -lt 5000){
        $entry=$queue.Dequeue()
        $path=[IO.Path]::GetFullPath($entry.Path).TrimEnd('\')
        if(!$seen.Add($path)){continue}
        $visited++
        if(Test-Path -LiteralPath (Join-Path $path 'Among Us.exe') -PathType Leaf){$path;continue}
        if($entry.Depth -ge 4){continue}
        foreach($folder in @(Get-ChildItem -LiteralPath $path -Directory -ErrorAction SilentlyContinue | Sort-Object Name)){
            # Do not traverse links/junctions into unrelated folders or cycles.
            if(($folder.Attributes -band [IO.FileAttributes]::ReparsePoint) -eq 0){
                $queue.Enqueue(@{Path=$folder.FullName;Depth=($entry.Depth+1)})
            }
        }
    }
}
function Find-OrbitGame([string[]]$SteamRoots,[string]$ExpectedHash,[string]$SavedGamePath,[string]$EpicDataRoot=(Join-Path $env:ProgramData 'Epic'),$Manifest,[string[]]$StandaloneRoots) {
    if($SavedGamePath -and (Test-Path -LiteralPath (Join-Path $SavedGamePath 'Among Us.exe'))){
        try {Assert-OrbitGame $SavedGamePath $ExpectedHash $Manifest $EpicDataRoot;return [IO.Path]::GetFullPath($SavedGamePath).TrimEnd('\')}catch{}
    }
    try{return Find-OrbitSteamGame $SteamRoots $ExpectedHash $null}catch{$steamError=$_.Exception.Message}
    $epic=@(Get-OrbitEpicGames $EpicDataRoot);$epicErrors=@()
    foreach($candidate in $epic){
        try {Assert-OrbitGame $candidate $ExpectedHash $Manifest $EpicDataRoot;return $candidate}
        catch {$epicErrors+=$_.Exception.Message+' Game folder: '+$candidate}
    }
    $standaloneErrors=@()
    foreach($candidate in @(Get-OrbitStandaloneGames $StandaloneRoots)){
        try {Assert-OrbitGame $candidate $ExpectedHash $Manifest $EpicDataRoot;return $candidate}
        catch {$standaloneErrors+=$_.Exception.Message+' Game folder: '+$candidate}
    }
    if($epicErrors.Count -or $standaloneErrors.Count){throw (($epicErrors+$standaloneErrors) -join [Environment]::NewLine)}
    if($steamError -like '*not found*'){throw 'A supported Among Us installation was not found in Steam, Epic, or common game folders. Select Among Us.exe or specify -GamePath.'}
    throw $steamError
}
function Get-OrbitStore([string]$Root,[string]$EpicDataRoot=(Join-Path $env:ProgramData 'Epic')) {
    $full=[IO.Path]::GetFullPath($Root).TrimEnd('\')
    foreach($candidate in @(Get-OrbitEpicGames $EpicDataRoot)){if([StringComparer]::OrdinalIgnoreCase.Equals($full,$candidate)){return 'Epic'}}
    if(Test-Path -LiteralPath (Join-Path $Root '.egstore') -PathType Container){return 'Epic'}
    # Steam installs have an app manifest in their containing steamapps folder.
    $common=Split-Path -Parent $full
    $steamApps=Split-Path -Parent $common
    $appManifest=Join-Path $steamApps 'appmanifest_945360.acf'
    if((Split-Path -Leaf $common) -ieq 'common' -and (Test-Path -LiteralPath $appManifest -PathType Leaf)){
        $match=[regex]::Match([IO.File]::ReadAllText($appManifest),'"installdir"\s+"([^"\r\n]+)"')
        if($match.Success -and [StringComparer]::OrdinalIgnoreCase.Equals($full,[IO.Path]::GetFullPath((Join-Path $common $match.Groups[1].Value)).TrimEnd('\'))){return 'Steam'}
    }
    return 'Standalone'
}
function Get-OrbitLaunchUri([string]$Root,[string]$Store,[string]$EpicDataRoot=(Join-Path $env:ProgramData 'Epic')) {
    if($Store -eq 'Standalone'){return (Join-Path $Root 'Among Us.exe')}
    if($Store -eq 'Steam'){return 'steam://rungameid/945360'}
    $full=[IO.Path]::GetFullPath($Root).TrimEnd('\')
    if($EpicDataRoot -eq (Join-Path $env:ProgramData 'Epic')){
        foreach($game in Get-OrbitEpicV2){
            if($game.Folder -eq $full){return 'com.epicgames.launcher://apps/'+$game.Id+'?action=launch'}
        }
    }
    $manifestRoot=Join-Path $EpicDataRoot 'EpicGamesLauncher\Data\Manifests'
    if(Test-Path -LiteralPath $manifestRoot){
        foreach($file in @(Get-ChildItem -LiteralPath $manifestRoot -Filter '*.item' -File | Sort-Object Name)){
            try {$entry=Get-Content -LiteralPath $file.FullName -Raw | ConvertFrom-Json
                if($entry.InstallLocation -and $entry.AppName -and [StringComparer]::OrdinalIgnoreCase.Equals($full,[IO.Path]::GetFullPath($entry.InstallLocation).TrimEnd('\'))){
                    $id=[string]$entry.AppName
                    if($entry.CatalogNamespace -and $entry.CatalogItemId){$id=$entry.CatalogNamespace+':'+$entry.CatalogItemId+':'+$id}
                    return 'com.epicgames.launcher://apps/'+[Uri]::EscapeDataString($id)+'?action=launch&silent=true'
                }
            }catch{}
        }
    }
    $installed=Join-Path $EpicDataRoot 'UnrealEngineLauncher\LauncherInstalled.dat'
    if(Test-Path -LiteralPath $installed){
        try {foreach($entry in ((Get-Content -LiteralPath $installed -Raw | ConvertFrom-Json).InstallationList)){
            if($entry.InstallLocation -and $entry.AppName -and [StringComparer]::OrdinalIgnoreCase.Equals($full,[IO.Path]::GetFullPath($entry.InstallLocation).TrimEnd('\'))){return 'com.epicgames.launcher://apps/'+[Uri]::EscapeDataString([string]$entry.AppName)+'?action=launch&silent=true'}
        }}catch{}
    }
    throw 'Epic launch ID was not found. Open Epic Games Launcher once, or launch Among Us from your Epic library after choosing the mode.'
}
function Enable-OrbitInteropUpdates([string]$Root) {
    $path=Join-Path $Root 'BepInEx\config\BepInEx.cfg'
    $text=if(Test-Path -LiteralPath $path){[IO.File]::ReadAllText($path)}else{''}
    $section=[regex]::Match($text,'(?ms)^\[IL2CPP\][^\r\n]*\r?\n.*?(?=^\[|\z)')
    if($section.Success){
        $body=$section.Value
        if($body -match '(?m)^UpdateInteropAssemblies\s*='){$body=[regex]::Replace($body,'(?m)^UpdateInteropAssemblies\s*=.*$','UpdateInteropAssemblies = true')}
        else {$body=$body.TrimEnd()+[Environment]::NewLine+'UpdateInteropAssemblies = true'+[Environment]::NewLine}
        $text=$text.Substring(0,$section.Index)+$body+$text.Substring($section.Index+$section.Length)
    }else{$text=$text.TrimEnd()+[Environment]::NewLine+'[IL2CPP]'+[Environment]::NewLine+'UpdateInteropAssemblies = true'+[Environment]::NewLine}
    [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($path)) | Out-Null
    [IO.File]::WriteAllText($path,$text,[Text.UTF8Encoding]::new($false))
}


function Get-OrbitKey([string]$Root){
 $hash=[Security.Cryptography.SHA256]::Create()
 try {return [BitConverter]::ToString($hash.ComputeHash([Text.Encoding]::UTF8.GetBytes([IO.Path]::GetFullPath($Root).TrimEnd('\').ToUpperInvariant()))).Replace('-','').Substring(0,8)}
 finally {$hash.Dispose()}
}
function Get-OrbitCopies {
 foreach($base in @(Get-OrbitSteamRoots | Sort-Object -Unique)){
   try {Find-OrbitSteamGame @($base) '' ''}catch{}
 }
 Get-OrbitEpicGames
 foreach($base in @($env:USERPROFILE,$env:ProgramFiles,${env:ProgramFiles(x86)},'C:\Games')){
   if($base){foreach($name in @('Epic Games\AmongUs','Epic Games\Among Us','Among Us','AmongUs')){Join-Path $base $name}}
 }
 $records=Join-Path $env:LOCALAPPDATA 'OrbitLauncher\games'
 foreach($record in Get-ChildItem -LiteralPath $records -Filter '*.txt' -ErrorAction SilentlyContinue){
    [IO.File]::ReadAllText($record.FullName).Trim()
 }
}
