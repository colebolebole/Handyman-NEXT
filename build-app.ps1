# Builds "run\app\Handyman-NEXT Manager.exe" with the compiler that comes with Windows. -Test also runs its checks on made-up game folders.
param([switch]$Test)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$net="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$wpf='PresentationFramework','PresentationCore','WindowsBase'|ForEach-Object {"/r:$net\WPF\$_.dll"}
$zip="/r:$net\System.IO.Compression.dll","/r:$net\System.IO.Compression.FileSystem.dll","/r:$net\System.Xml.Linq.dll","/r:$net\System.Xaml.dll","/r:$net\WPF\UIAutomationTypes.dll"
New-Item -ItemType Directory -Force run\app,run\mgr | Out-Null
& "$net\csc.exe" /nologo /platform:anycpu /target:winexe /win32manifest:app\app.manifest /win32icon:app\app.ico /resource:app\Window.xaml,Window.xaml $wpf $zip '/out:run\app\Handyman-NEXT Manager.exe' app\Core.cs app\App.cs app\Program.cs
if($LASTEXITCODE){throw 'Manager compilation failed'}
if(!$Test){return}
& "$net\csc.exe" /nologo $zip /out:run\mgr\cases.exe tests\ManagerCases.cs app\Core.cs
if($LASTEXITCODE){throw 'Manager checks failed to compile'}
& "$net\csc.exe" /nologo /resource:app\Window.xaml,Window.xaml $wpf $zip /out:run\mgr\window.exe tests\ManagerWindow.cs app\Core.cs app\App.cs
if($LASTEXITCODE){throw 'Manager window checks failed to compile'}
& .\run\mgr\cases.exe "$PWD\Handyman" "$PWD\run\mgr"
if($LASTEXITCODE){throw 'Manager checks failed'}
& .\run\mgr\window.exe "$PWD\Handyman" "$PWD\run\mgr"
if($LASTEXITCODE){throw 'Manager window checks failed'}
