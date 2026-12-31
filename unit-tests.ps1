$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$dir=New-Item -ItemType Directory -Force "run\test-$([guid]::NewGuid().ToString('N'))"
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo "/out:$dir\Accounts.exe" tests\AccountsTest.cs tests\NoticeCases.cs tests\PoolCases.cs src\Prepaid.cs src\Staff.cs tests\StaffCases.cs src\UtilityBook.cs src\Notices.cs src\MeterStore.cs src\ServiceAgreement.cs src\PlantUnit.cs src\Statement.cs src\Restoration.cs src\Dispatch.cs src\PlanPreview.cs src\PoolMath.cs src\BreakerBook.cs src\TransferBook.cs tests\TransferCases.cs src\ClimateBook.cs src\DuctRoute.cs src\Seasons.cs tests\DuctCases.cs tests\SeasonCases.cs tests\BreakerCases.cs tests\ClimateCases.cs tests\ClimateEdgeCases.cs tests\DispatchCases.cs tests\PrepaidCases.cs tests\LinkCases.cs
if($LASTEXITCODE){throw 'Test compilation failed'}
& "$dir\Accounts.exe" "$dir\book.xml"
if($LASTEXITCODE){throw 'Tests failed'}
