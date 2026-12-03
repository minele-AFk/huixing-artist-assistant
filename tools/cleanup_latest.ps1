param([string]$CandidateDirectory,[switch]$PlanOnly)
$ErrorActionPreference='Stop'
$root=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$version=([xml](Get-Content -LiteralPath (Join-Path $root 'src\Assistant\Assistant.csproj') -Raw)).Project.PropertyGroup.Version
$dist=Join-Path $root 'dist';$targets=[Collections.Generic.List[string]]::new()
$keepName="绘星画师助手_"+$version+"_好友即用"
if($CandidateDirectory){
 $CandidateDirectory=[IO.Path]::GetFullPath($CandidateDirectory)
 if(!$CandidateDirectory.StartsWith($root+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)){throw 'Candidate must be inside this project'}
 $candidate=Join-Path $CandidateDirectory $keepName
 $candidateZip=Join-Path $CandidateDirectory ($keepName+'.zip')
 if(!(Test-Path -LiteralPath $candidateZip) -or !(Test-Path -LiteralPath (Join-Path $candidate 'manifest.json'))){throw 'Verified candidate bundle missing'}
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
 if(($item.Name -match '\d+\.\d+\.\d+' -and $item.Name -notmatch [regex]::Escape($version)) -or $item.Name -in @('core-checks','overlay-checks','ui-preview','behavior-host',("share-extracted-"+$version)) -or $item.Name -like 'local-install-before-*'){$targets.Add($item.FullName)}
}}
foreach($name in @('src\Assistant\SkinService.cs','src\Assistant\OnlineSkins.cs','src\Launcher\SelfUpdate.cs','src\Launcher\UpdateService.cs','skins','docs\skin-feed-example.json','docs\update-feed-example.txt')){
 $p=Join-Path $root $name;if(Test-Path -LiteralPath $p){$targets.Add($p)}
}
foreach($section in @('src','tests')){Get-ChildItem -LiteralPath (Join-Path $root $section) -Directory -Recurse -Force | Where-Object Name -in @('bin','obj') | ForEach-Object {$targets.Add($_.FullName)}}
# Verify every absolute target before a recursive recycle operation.
foreach($path in $targets){
 $full=[IO.Path]::GetFullPath($path)
 if(!$full.StartsWith($root+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)){throw "Cleanup path escapes workspace: $full"}
 if((Get-Item -LiteralPath $full -Force).Attributes -band [IO.FileAttributes]::ReparsePoint){throw "Refuse reparse point: $full"}
}
if($PlanOnly){$targets;return}
Add-Type -AssemblyName Microsoft.VisualBasic
$done=@();$failed=@();$bytes=0L
foreach($path in $targets){
 if(!(Test-Path -LiteralPath $path)){continue}
 $item=Get-Item -LiteralPath $path -Force
 try{
  $size=if($item.PSIsContainer){(Get-ChildItem -LiteralPath $path -File -Recurse -Force | Measure-Object Length -Sum).Sum}else{$item.Length}
  if($item.PSIsContainer){[Microsoft.VisualBasic.FileIO.FileSystem]::DeleteDirectory($path,[Microsoft.VisualBasic.FileIO.UIOption]::OnlyErrorDialogs,[Microsoft.VisualBasic.FileIO.RecycleOption]::SendToRecycleBin,[Microsoft.VisualBasic.FileIO.UICancelOption]::ThrowException)}
  else{[Microsoft.VisualBasic.FileIO.FileSystem]::DeleteFile($path,[Microsoft.VisualBasic.FileIO.UIOption]::OnlyErrorDialogs,[Microsoft.VisualBasic.FileIO.RecycleOption]::SendToRecycleBin,[Microsoft.VisualBasic.FileIO.UICancelOption]::ThrowException)}
  $bytes+=$size;$done+=$path.Substring($root.Length+1)
 }catch{$failed+=@{path=$path.Substring($root.Length+1);reason=$_.Exception.Message}}
}
if($CandidateDirectory){
 New-Item -ItemType Directory -Path $dist -Force|Out-Null
 if(!(Test-Path -LiteralPath (Join-Path $dist $keepName))){Copy-Item -LiteralPath $candidate -Destination (Join-Path $dist $keepName) -Recurse}
 if(!(Test-Path -LiteralPath (Join-Path $dist ($keepName+'.zip')))){Copy-Item -LiteralPath $candidateZip -Destination (Join-Path $dist ($keepName+'.zip'))}
 if((Get-FileHash -LiteralPath (Join-Path $dist ($keepName+'.zip'))).Hash -ne (Get-FileHash -LiteralPath $candidateZip).Hash){throw 'Canonical latest ZIP hash mismatch'}
}
$report=@{version=$version;recycled=$done;failed=$failed;bytes_recycled=$bytes;permanent_delete=$false}
$report|ConvertTo-Json -Depth 5|Set-Content -LiteralPath (Join-Path $artifacts "cleanup-$version.json") -Encoding utf8
Write-Output ("Recycled {0} items, {1:N1} MB; failures {2}" -f $done.Count,($bytes/1MB),$failed.Count)
if($failed.Count){throw 'Some files retained because recycling failed; no permanent fallback'}
