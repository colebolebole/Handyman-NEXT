<#
Opens the show power plant in your own game client, in a folder of its own (run\play).
Your normal game, mods and saves are not touched. EAC is off because the mod runs code.
  .\play.ps1            walk around the plant
  .\play.ps1 -Rebuild   start again with a fresh plant and the current mod
  .\play.ps1 -Prepare   build the plant without opening the game
  .\play.ps1 -Photo     take the check photos and quit. -Only 'h\d' takes the matching ones
#>
param([switch]$Rebuild,[switch]$Photo,[string]$Only='',[switch]$Prepare,[string]$Game=(& "$PSScriptRoot\find-game.ps1"))
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
if(Get-Process 7DaysToDie -ErrorAction SilentlyContinue){throw 'Close 7 Days to Die first.'}
$name=if($Photo){'photo'}else{'play'}
$data="$PSScriptRoot\run\$name\data"
if($Rebuild -or !(Test-Path "$data\Mods\HandymanTour\Lab.dll")){
    # The plant belongs to whoever plays on this PC. The id stays on this PC.
    $list=Get-ChildItem "$env:APPDATA\7DaysToDie\Saves" -Recurse -Filter players.xml | Sort-Object LastWriteTime | Select-Object -Last 1
    if(!$list){throw 'Play any world once first, so the game knows who you are.'}
    [xml]$x=Get-Content $list.FullName
    $me=@($x.persistentplayerdata.player)[0]
    $trial="show$(Get-Date -Format yyyyMMddHHmmss)"
    & .\test-mod.ps1 -Trial $trial -Suite Plant -Owner "$($me.platform)_$($me.userid)"
    if(Test-Path $data){Rename-Item "$PSScriptRoot\run\$name" "$name-$(Get-Date -Format yyyyMMddHHmmss)"} # Keeps the old plant.
    $tour=New-Item -ItemType Directory -Force "$data\Mods\HandymanTour"
    Copy-Item Handyman "$data\Mods\Handyman" -Recurse
    Copy-Item "run\$trial\data\Saves" "$data\Saves" -Recurse
    Copy-Item "run\$trial\data\Mods\Z_Lab\site.txt","run\$trial\data\Mods\Z_Lab\owner.txt" $tour
    '<xml><Name value="HandymanTour"/><DisplayName value="Handyman-NEXT Tour"/><Description value="Opens the show plant"/><Author value="Handyman"/><Version value="1.0.0"/></xml>' | Set-Content "$tour\ModInfo.xml"
    . .\build-mod.ps1 -Game $Game -SkipCompile
    # Named Lab because the mod shares its internals with that name only.
    & $compiler /noconfig /nologo /nowarn:1701 /target:library /nostdlib "/r:$refs,$PSScriptRoot\Handyman\Handyman.dll,$managed\UnityEngine.ScreenCaptureModule.dll" "/out:$tour\Lab.dll" tour\Tour.cs
    if($LASTEXITCODE){throw 'Tour build failed'}
}
if($Prepare){'Ready. Run .\play.ps1 to walk in.';return}
# The game remembers the last world and options. Give it a copy of your settings, so your own stay as they are.
$reg='HKCU:\Software\The Fun Pimps\7 Days To Die'
if(!(Test-Path "$data\prefs.cfg")){
    $k=Get-Item $reg;$num=[Globalization.CultureInfo]::InvariantCulture
    $lines=foreach($n in $k.GetValueNames()){
        if($n -like 'Screenmanager*' -or $n -like 'unity.*' -or $n -like 'Discord*' -or $n -notmatch '^(.+)_h\d+$'){continue}
        $key=$Matches[1].Replace('\','\\').Replace('=','\=');$v=$k.GetValue($n)
        if($v -is [byte[]]){"$key=S:"+[Text.Encoding]::UTF8.GetString($v).TrimEnd([char]0).Replace('\','\\').Replace("`r",'\r').Replace("`n",'\n')}
        elseif($v -is [long]){"$key=F:"+([float][BitConverter]::Int64BitsToDouble($v)).ToString('R',$num)}
        else{"$key=I:$v"}
    }
    # Turns Discord off in this copy, so its prompt never appears. No sign-in is copied.
    $lines=@($lines)+'DiscordFirstTimeInfoShown=I:1','DiscordDisabled=I:1'
    [IO.File]::WriteAllLines("$data\prefs.cfg",[string[]]$lines)
}
$extra='-PlayerPrefsFile=true'
if($Photo){Set-Content "$data\Mods\HandymanTour\photo" $Only;$size=if($Only -eq 'site'){1920,1080}else{1600,900};$extra+=" -screen-fullscreen 0 -screen-width $($size[0]) -screen-height $($size[1])"}
$env:SteamAppId='251570';$env:SteamGameId='251570'
$log="$PSScriptRoot\run\$name\client-$(Get-Date -Format HHmmss).log"
# The engine keeps window size in the registry whatever the settings file says. Put yours back after a photo run.
$screen=@{}
if($Photo){$k=Get-Item $reg;foreach($n in $k.GetValueNames()){if($n -like 'Screenmanager*'){$screen[$n]=$k.GetValue($n)}}}
$p=Start-Process "$Game\7DaysToDie.exe" -PassThru -WorkingDirectory $Game -ArgumentList "-logfile `"$log`" -noeac -SkipNewsScreen=true -UserDataFolder=`"$data`" $extra"
"Starting. Log: $log"
if($Photo){
    # The client can hang while quitting. End this one process once its photos are done.
    while(!$p.WaitForExit(2000)){
        if((Test-Path $log) -and (Select-String -Quiet -SimpleMatch '[tour] PASS' $log) -and !$p.WaitForExit(15000)){$p.Kill();$p.WaitForExit()}
    }
    foreach($n in $screen.Keys){Set-ItemProperty $reg -Name $n -Value $screen[$n] -Type DWord}
    'Display settings restored.'
}
