param([string]$Game=(& "$PSScriptRoot\find-game.ps1"),[switch]$SkipCompile)
$ErrorActionPreference='Stop'
$managed=Join-Path $Game '7DaysToDie_Data\Managed'
$compiler="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$refs=('mscorlib','System','System.Core','System.Xml','System.Xml.Linq','Assembly-CSharp','UnityEngine.CoreModule','UnityEngine.PhysicsModule','UnityEngine.AudioModule','UnityEngine.ImageConversionModule','UnityEngine.ParticleSystemModule','InControl','Newtonsoft.Json','MemoryPack','Unity.Addressables','Unity.ResourceManager','netstandard'|ForEach-Object {"$managed\$_.dll"}) -join ','
$refs+=",$Game\Mods\0_TFP_Harmony\0Harmony.dll"
$src=(Get-ChildItem "$PSScriptRoot\src\*.cs").FullName
if($SkipCompile){return}
& $compiler /noconfig /nologo /nowarn:1701 /target:library /nostdlib "/r:$refs" "/out:$PSScriptRoot\Handyman\Handyman.dll" $src
if($LASTEXITCODE){throw 'Handyman compilation failed'}
