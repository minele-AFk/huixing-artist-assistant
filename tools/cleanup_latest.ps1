param([string]$CandidateDirectory,[switch]$PlanOnly)
$ErrorActionPreference='Stop'
$root=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$version=([xml](Get-Content -LiteralPath (Join-Path $root 'src\Assistant\Assistant.csproj') -Raw)).Project.PropertyGroup.Version
$dist=Join-Path $root 'dist';$targets=[Collections.Generic.List[string]]::new()
$keepName="绘星画师助手_"+$version+"_好友即用"
$python=if($env:HUIXING_PYTHON){$env:HUIXING_PYTHON}else{(Get-Command python -ErrorAction Stop).Source}
$env:PYTHONIOENCODING='utf-8'
function VerifyBundle([string]$archive,[string]$directory){
 & $python -B (Join-Path $PSScriptRoot 'verify_bundle.py') $archive --directory $directory
 if($LASTEXITCODE -ne 0){throw 'Bundle validation failed; cleanup stopped'}
}
function CheckPath([string]$path){
 $full=[IO.Path]::GetFullPath($path)
 if(!$full.StartsWith($root+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)){throw "Cleanup path escapes workspace: $full"}
 $ancestor=$full
 while($ancestor.Length -ge $root.Length){
  if((Get-Item -LiteralPath $ancestor -Force).Attributes -band [IO.FileAttributes]::ReparsePoint){throw "Refuse reparse point: $ancestor"}
  if($ancestor -eq $root){break};$ancestor=[IO.Path]::GetDirectoryName($ancestor)
 }
 if((Get-Item -LiteralPath $full -Force).PSIsContainer){
  $links=@(Get-ChildItem -LiteralPath $full -Recurse -Force | Where-Object { $_.Attributes -band [IO.FileAttributes]::ReparsePoint })
  if($links.Count){throw "Refuse cleanup tree containing reparse points: $full"}
 }
}
if($CandidateDirectory){
 $CandidateDirectory=[IO.Path]::GetFullPath($CandidateDirectory)
 if($CandidateDirectory -ne (Join-Path $root ("artifacts\publish-"+$version))){throw 'Candidate must be this version publication stage'}
 CheckPath $CandidateDirectory
 $candidate=Join-Path $CandidateDirectory $keepName
 $candidateZip=Join-Path $CandidateDirectory ($keepName+'.zip')
 if(!(Test-Path -LiteralPath $candidateZip) -or !(Test-Path -LiteralPath (Join-Path $candidate 'manifest.json'))){throw 'Verified candidate bundle missing'}
 if(!$PlanOnly){
  VerifyBundle $candidateZip $candidate
  $proof=Get-Content -LiteralPath (Join-Path $root ("artifacts\github-download-"+$version+".json")) -Raw|ConvertFrom-Json
  if(!$proof.download_verified -or !$proof.checksum_verified -or $proof.version -ne $version -or $proof.sha256 -ne (Get-FileHash -LiteralPath $candidateZip).Hash.ToLowerInvariant()){throw 'Published download proof missing or candidate changed'}
 }
}elseif(!$PlanOnly){
 VerifyBundle (Join-Path $dist ($keepName+'.zip')) (Join-Path $dist $keepName)
}
if(Test-Path -LiteralPath $dist){foreach($item in Get-ChildItem -LiteralPath $dist -Force){
 $keep=$item.Name -in @($keepName,($keepName+'.zip'))
 if($CandidateDirectory -and $keep){
  if($item.PSIsContainer){$keep=(Get-FileHash -LiteralPath (Join-Path $item.FullName 'manifest.json')).Hash -eq (Get-FileHash -LiteralPath (Join-Path $candidate 'manifest.json')).Hash}
  else{$keep=(Get-FileHash -LiteralPath $item.FullName).Hash -eq (Get-FileHash -LiteralPath $candidateZip).Hash}
 }
 if(!$keep){$targets.Add($item.FullName)}
}}
$artifacts=Join-Path $root 'artifacts'
if(Test-Path -LiteralPath $artifacts){foreach($item in Get-ChildItem -LiteralPath $artifacts -Force){
 if(($item.Name -match '\d+\.\d+\.\d+' -and $item.Name -notmatch ('(?<!\d)'+[regex]::Escape($version)+'(?!\d)')) -or $item.Name -in @('core-checks','overlay-checks','ui-preview','behavior-host','github-publish-command.log','github-publish-retry.log',("share-extracted-"+$version)) -or $item.Name -like 'local-install-before-*'){$targets.Add($item.FullName)}
}}
foreach($fixtureRoot in @((Join-Path $artifacts ("core-"+$version)),(Join-Path $artifacts ("behavior-"+$version)))){
 if(Test-Path -LiteralPath $fixtureRoot){foreach($item in Get-ChildItem -LiteralPath $fixtureRoot -Directory -Force){
  if($item.Name -match '^(?:fixture-)?[a-f0-9]{32}$'){$targets.Add($item.FullName)}
 }}
}
foreach($name in @('src\Assistant\SkinService.cs','src\Assistant\OnlineSkins.cs','src\Launcher\SelfUpdate.cs','src\Launcher\UpdateService.cs','skins','docs\skin-feed-example.json','docs\update-feed-example.txt')){
 $p=Join-Path $root $name;if(Test-Path -LiteralPath $p){$targets.Add($p)}
}
foreach($section in @('src','tests')){Get-ChildItem -LiteralPath (Join-Path $root $section) -Directory -Recurse -Force | Where-Object Name -in @('bin','obj') | ForEach-Object {$targets.Add($_.FullName)}}
# Verify every absolute target before a recursive recycle operation.
foreach($path in $targets){
 CheckPath $path
}
if($PlanOnly){$targets;if($CandidateDirectory){$CandidateDirectory};return}
Add-Type -AssemblyName Microsoft.VisualBasic
$state=@{done=@();failed=@();bytes=0L}
function Recycle([string]$path){
 if(!(Test-Path -LiteralPath $path)){return}
 CheckPath $path
 $item=Get-Item -LiteralPath $path -Force
 try{
  $size=if($item.PSIsContainer){(Get-ChildItem -LiteralPath $path -File -Recurse -Force | Measure-Object Length -Sum).Sum}else{$item.Length}
  if($item.PSIsContainer){[Microsoft.VisualBasic.FileIO.FileSystem]::DeleteDirectory($path,[Microsoft.VisualBasic.FileIO.UIOption]::OnlyErrorDialogs,[Microsoft.VisualBasic.FileIO.RecycleOption]::SendToRecycleBin,[Microsoft.VisualBasic.FileIO.UICancelOption]::ThrowException)}
  else{[Microsoft.VisualBasic.FileIO.FileSystem]::DeleteFile($path,[Microsoft.VisualBasic.FileIO.UIOption]::OnlyErrorDialogs,[Microsoft.VisualBasic.FileIO.RecycleOption]::SendToRecycleBin,[Microsoft.VisualBasic.FileIO.UICancelOption]::ThrowException)}
  $state.bytes+=$size;$state.done+=$path.Substring($root.Length+1)
 }catch{$state.failed+=@{path=$path.Substring($root.Length+1);reason=$_.Exception.Message}}
}
foreach($path in $targets){Recycle $path}
if($CandidateDirectory){
 New-Item -ItemType Directory -Path $dist -Force|Out-Null
 if(!(Test-Path -LiteralPath (Join-Path $dist $keepName))){Copy-Item -LiteralPath $candidate -Destination (Join-Path $dist $keepName) -Recurse}
 if(!(Test-Path -LiteralPath (Join-Path $dist ($keepName+'.zip')))){Copy-Item -LiteralPath $candidateZip -Destination (Join-Path $dist ($keepName+'.zip'))}
 if((Get-FileHash -LiteralPath (Join-Path $dist ($keepName+'.zip'))).Hash -ne (Get-FileHash -LiteralPath $candidateZip).Hash){throw 'Canonical latest ZIP hash mismatch'}
 VerifyBundle (Join-Path $dist ($keepName+'.zip')) (Join-Path $dist $keepName)
 if(!$state.failed.Count){Recycle $CandidateDirectory}
}
$report=@{version=$version;recycled=$state.done;failed=$state.failed;bytes_recycled=$state.bytes;permanent_delete=$false}
$report|ConvertTo-Json -Depth 5|Set-Content -LiteralPath (Join-Path $artifacts "cleanup-$version.json") -Encoding utf8
Write-Output ("Recycled {0} items, {1:N1} MB; failures {2}" -f $state.done.Count,($state.bytes/1MB),$state.failed.Count)
if($state.failed.Count){throw 'Some files retained because recycling failed; no permanent fallback'}
