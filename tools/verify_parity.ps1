param([switch]$HeadlessOnly,[switch]$IncludeReference,[string]$GameRoot=$env:HUIXING_GAME_ROOT)
$ErrorActionPreference='Stop'
$project=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
Set-Location -LiteralPath $project
$env:PYTHONIOENCODING='utf-8'
$python=if($env:HUIXING_PYTHON){$env:HUIXING_PYTHON}else{(Get-Command python -ErrorAction Stop).Source}
$version=([xml](Get-Content 'src\Assistant\Assistant.csproj' -Raw)).Project.PropertyGroup.Version
if(!$GameRoot -and (Test-Path 'Local.Build.props')){$GameRoot=([xml](Get-Content 'Local.Build.props' -Raw)).Project.PropertyGroup.HuixingGameRoot}
if(!$HeadlessOnly){
 if(!$GameRoot){throw 'Set HUIXING_GAME_ROOT or create Local.Build.props from the example'}
 & $python tools\prepare_vendor.py;if($LASTEXITCODE -ne 0){throw 'Vendor preparation failed'}
 & dotnet build src\Assistant\Assistant.csproj -c Release --nologo -v quiet ("-p:HuixingGameRoot="+$GameRoot)
 if($LASTEXITCODE -ne 0){throw 'Assistant build failed'}
}
& dotnet build src\Launcher\Launcher.csproj -c Release --nologo -v quiet
if($LASTEXITCODE -ne 0){throw 'Launcher build failed'}
$pairs=@(@('CoreChecks','core'),@('OverlayChecks','overlay'),@('GeometryChecks','geometry'),@('RenderChecks','render'))
if($IncludeReference){if(!(Test-Path 'research\reference-static\VectorFillSolver.cs')){throw 'Local reference research is not present'};$pairs+=,@('ReferenceChecks','reference-comparison')}
else{Write-Output 'Reference comparison skipped: optional local research is never redistributed.'}
foreach($pair in $pairs){& dotnet run --project ("tests\"+$pair[0]+'\'+$pair[0]+'.csproj') -c Release --verbosity quiet -- ('artifacts/'+$pair[1]+'-'+$version);if($LASTEXITCODE -ne 0){throw ('Checks failed: '+$pair[0])}}
& dotnet run --project tests\PerformanceChecks\PerformanceChecks.csproj -f net472 -c Release --verbosity quiet -- ("artifacts/performance-$version-net472")
if($LASTEXITCODE -ne 0){throw 'Picker/performance checks failed'}
foreach($script in @('verify_behavior.py','verify_snapshot_validation.py')){& $python (Join-Path $PSScriptRoot $script);if($LASTEXITCODE -ne 0){throw "Checks failed: $script"}}
if(!$HeadlessOnly){
 & dotnet build tests\MetadataChecks\MetadataChecks.csproj -c Release --nologo -v quiet
 if($LASTEXITCODE -ne 0){throw 'Metadata build failed'}
 & tests\MetadataChecks\bin\Release\net472\MetadataChecks.exe 'src\Assistant\Hooks.cs' (Join-Path $GameRoot 'Draw&Guess_Data\Managed') 'src\Assistant\bin\Release\net472\Huixing.ArtistAssistant.dll' (Join-Path $GameRoot 'BepInEx\core')
 if($LASTEXITCODE -ne 0){throw 'Metadata checks failed'}
}
$launcher=Join-Path $project 'src\Launcher\bin\Release\net472\绘星画师助手.exe'
foreach($mode in @('--self-check','--render-preview')){
 $output=if($mode -eq '--self-check'){Join-Path $project "artifacts\launcher-self-check-$version.json"}else{Join-Path $project "artifacts\launcher-$version"}
 $startInfo=[Diagnostics.ProcessStartInfo]::new()
 $startInfo.FileName=$launcher
 $startInfo.Arguments=@($mode,('"'+$output+'"')) -join ' '
 $startInfo.UseShellExecute=$false
 $startInfo.CreateNoWindow=$true
 $startInfo.WindowStyle=[Diagnostics.ProcessWindowStyle]::Hidden
 $p=[Diagnostics.Process]::Start($startInfo)
 try{$p.WaitForExit();if($p.ExitCode -ne 0){throw "Launcher check failed: $mode"}}finally{$p.Dispose()}
}
Write-Output 'Checks passed. No visible windows, game launch, installation or archive creation.'
