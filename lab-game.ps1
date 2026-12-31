<#
Prints a game folder for the test labs. It is made of links to the installed game, so it takes no space, but its
Mods folder holds only Harmony. The game skips a second mod of the same name, so a copy of Handyman installed for
playing would otherwise be tested in place of the build. Nothing in the real game folder is changed.
#>
param([string]$Game=(& "$PSScriptRoot\find-game.ps1"))
$ErrorActionPreference='Stop'
if(!(Get-ChildItem "$Game\Mods" -Directory -ErrorAction SilentlyContinue|Where-Object Name -ne '0_TFP_Harmony')){return $Game}
$lab="$PSScriptRoot\run\game"
New-Item -ItemType Directory -Force "$lab\Mods"|Out-Null
foreach($d in Get-ChildItem $Game -Directory|Where-Object Name -ne 'Mods'){if(!(Test-Path "$lab\$($d.Name)")){New-Item -ItemType Junction -Path "$lab\$($d.Name)" -Target $d.FullName|Out-Null}}
if(!(Test-Path "$lab\Mods\0_TFP_Harmony")){New-Item -ItemType Junction -Path "$lab\Mods\0_TFP_Harmony" -Target "$Game\Mods\0_TFP_Harmony"|Out-Null}
# Links need the same drive. Copies are small and are refreshed after a game update.
foreach($f in Get-ChildItem $Game -File){$to="$lab\$($f.Name)";if(!(Test-Path $to) -or (Get-Item $to).LastWriteTime -ne $f.LastWriteTime){Copy-Item $f.FullName $to -Force}}
return $lab
