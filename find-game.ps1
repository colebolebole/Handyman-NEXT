# Prints the folder of the installed game, whichever Steam library it is in.
$steam=(Get-ItemProperty 'HKCU:\Software\Valve\Steam' -ErrorAction SilentlyContinue).SteamPath
$libraries=@('D:\SteamLibrary')
if($steam){
    $libraries+=$steam
    $list="$steam\steamapps\libraryfolders.vdf"
    if(Test-Path $list){$libraries+=[regex]::Matches((Get-Content $list -Raw),'"path"\s+"([^"]+)"')|ForEach-Object {$_.Groups[1].Value.Replace('\\','\')}}
}
foreach($l in $libraries){
    $game="$l\steamapps\common\7 Days To Die"
    if(Test-Path "$game\7DaysToDie.exe"){return [IO.Path]::GetFullPath($game)}
}
throw 'Could not find 7 Days to Die. Pass its folder with -Game.'
