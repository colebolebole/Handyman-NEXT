param([string]$Game=(& "$PSScriptRoot\find-game.ps1"))
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
& .\build-mod.ps1 -Game $Game
& .\unit-tests.ps1
& .\build-app.ps1 -Test
$files=@('ModInfo.xml','Handyman.dll','Config\blocks.xml','Config\items.xml','Config\recipes.xml','Config\sounds.xml','Config\buffs.xml','Config\Localization.csv')
$files+=Get-ChildItem Handyman\Models\* -Include *.glb,*.jpg,*.png|ForEach-Object {"Models\$($_.Name)"}
$files+=Get-ChildItem Handyman\Sounds\*.wav|ForEach-Object {"Sounds\$($_.Name)"}
$files+=Get-ChildItem Handyman\Config\XUi_InGame\*.xml|ForEach-Object {"Config\XUi_InGame\$($_.Name)"}
$files+=Get-ChildItem Handyman\UIAtlases\UIAtlas\*.png|ForEach-Object {"UIAtlases\UIAtlas\$($_.Name)"}
$files+=Get-ChildItem Handyman\UIAtlases\ItemIconAtlas\*.png|ForEach-Object {"UIAtlases\ItemIconAtlas\$($_.Name)"}
# Every item and block shows an icon of its own.
foreach($m in [regex]::Matches((Get-Content Handyman\Config\blocks.xml,Handyman\Config\items.xml -Raw),'name="CustomIcon" value="(\w+)"')){
    if($files -notcontains "UIAtlases\ItemIconAtlas\$($m.Groups[1].Value).png"){throw "Missing icon $($m.Groups[1].Value)"}
}
foreach($face in 'dials.jpg','climate.jpg','flame.jpg','duct_albedo.jpg','duct_normal.jpg','duct_surface.jpg'){if($files -notcontains "Models\$face"){throw "Missing $face"}}
# A block that hums needs all three parts of its sound.
foreach($m in [regex]::Matches((Get-Content Handyman\Config\blocks.xml -Raw),'name="HmSound" value="(\w+),')){
    foreach($part in 'start','loop','stop'){if($files -notcontains "Sounds\$($m.Groups[1].Value)_$part.wav"){throw "Missing sound $($m.Groups[1].Value)_$part"}}
}
if(@($files -like 'Config\XUi_InGame\*').Count -ne 2 -or @($files -like 'UIAtlases\*').Count -lt 8){throw 'Missing screens or their icons'}
# Every block that names an original model must ship with it.
foreach($m in [regex]::Matches((Get-Content Handyman\Config\blocks.xml -Raw),'value="hm:(\w+)"')){
    foreach($part in '.glb','_albedo.jpg','_normal.jpg','_surface.jpg'){
        if($files -notcontains "Models\$($m.Groups[1].Value)$part"){throw "Missing model file $($m.Groups[1].Value)$part"}
    }
}
$stage=New-Item -ItemType Directory "run\release-$([guid]::NewGuid().ToString('N'))"
New-Item -ItemType Directory -Force "$stage\Handyman\Config\XUi_InGame","$stage\Handyman\Models","$stage\Handyman\Sounds","$stage\Handyman\UIAtlases\UIAtlas","$stage\Handyman\UIAtlases\ItemIconAtlas" | Out-Null
foreach($name in $files){
    $path=Join-Path 'Handyman' $name
    if($name.EndsWith('.xml')){[xml]$doc=Get-Content $path -Raw}
    Copy-Item $path "$stage\Handyman\$name"
}
Copy-Item README.md,LICENSE,NOTICE,'run\app\Handyman-NEXT Manager.exe' $stage.FullName
Copy-Item LICENSE,NOTICE "$stage\Handyman"
[xml]$meta=Get-Content Handyman\ModInfo.xml -Raw
$version=$meta.xml.Version.value
New-Item -ItemType Directory -Force dist | Out-Null
$zip=Join-Path $PSScriptRoot "dist\Handyman-NEXT-$version.zip"
Compress-Archive -Path "$stage\Handyman","$stage\README.md","$stage\LICENSE","$stage\NOTICE","$stage\Handyman-NEXT Manager.exe" -DestinationPath $zip -Force
$test=Join-Path $stage 'extracted'
Expand-Archive -LiteralPath $zip -DestinationPath $test
foreach($name in $files){
    if((Get-FileHash "$test\Handyman\$name").Hash -ne (Get-FileHash "Handyman\$name").Hash){throw "Mismatch $name"}
}
if((Get-FileHash "$test\Handyman-NEXT Manager.exe").Hash -ne (Get-FileHash 'run\app\Handyman-NEXT Manager.exe').Hash){throw 'Mismatch manager'}
Get-FileHash $zip
