param([switch]$PlanOnly,[switch]$ReuseCandidate)
$ErrorActionPreference='Stop'
$root=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'));Set-Location -LiteralPath $root
$repo='minele-AFk/huixing-artist-assistant'
$version=([xml](Get-Content 'src\Assistant\Assistant.csproj' -Raw)).Project.PropertyGroup.Version
if($version -notmatch '^\d+\.\d+\.\d+$'){throw 'Invalid semantic version'}
$stage=Join-Path $root ("artifacts\publish-"+$version)
$bundle=Join-Path $stage ("绘星画师助手_"+$version+"_好友即用.zip")
$assetName="huixing-artist-assistant-$version-win-x64.zip"
$uploadBundle=Join-Path $stage $assetName
$notes=Join-Path $root ("docs\releases\v"+$version+".md")
if($PlanOnly){[pscustomobject]@{repository=$repo;version=$version;stage=$stage;asset=$bundle;notes=$notes};return}
$python=if($env:HUIXING_PYTHON){$env:HUIXING_PYTHON}else{(Get-Command python -ErrorAction Stop).Source}
$env:PYTHONIOENCODING='utf-8';$env:GIT_TERMINAL_PROMPT='0'
function Run([string]$program,[string[]]$arguments){& $program @arguments;if($LASTEXITCODE -ne 0){throw "$program failed ($LASTEXITCODE)"}}
if(!(Test-Path -LiteralPath $notes)){throw 'Write the version release notes first'}
$remote=(& git remote get-url origin).Trim()
if($remote -notmatch 'github\.com[:/]minele-AFk/huixing-artist-assistant(?:\.git)?$'){throw 'Unexpected origin; stopped before publishing'}
Run 'gh' @('auth','status')
if(!$ReuseCandidate){
 if(Test-Path -LiteralPath $stage){throw 'Candidate already exists; inspect it and use -ReuseCandidate or choose a new version'}
 & "$PSScriptRoot\verify_parity.ps1";if(!$?){throw 'Verification failed'}
 Run $python @('tools/build_user_guide.py','--version',$version)
 Run $python @('tools/package_release.py','--version',$version,'--output-root',$stage)
 Run $python @('tools/package_share.py','--version',$version,'--output-root',$stage,'--zip')
}
if(!(Test-Path -LiteralPath $bundle)){throw 'Candidate archive missing'}
Run $python @('tools/verify_bundle.py',$bundle)
$sha=(Get-FileHash -LiteralPath $bundle).Hash.ToLowerInvariant()
if(Test-Path -LiteralPath $uploadBundle){
 if((Get-FileHash -LiteralPath $uploadBundle).Hash.ToLowerInvariant() -ne $sha){throw 'Existing upload copy differs from candidate'}
}else{Copy-Item -LiteralPath $bundle -Destination $uploadBundle}
$sumFile=Join-Path $stage 'SHA256SUMS.txt'
($sha+'  '+$assetName)|Set-Content -LiteralPath $sumFile -Encoding utf8NoBOM
New-Item -ItemType Directory -Path release -Force|Out-Null
$metadata=[ordered]@{version=$version;tag=("v"+$version);asset=$assetName;sha256=$sha;repository=$repo}|ConvertTo-Json
if(!(Test-Path -LiteralPath release\latest.json) -or (Get-Content -LiteralPath release\latest.json -Raw).TrimEnd() -cne $metadata.TrimEnd()){
 $metadata|Set-Content release\latest.json -Encoding utf8
}
$tag='v'+$version
$existing=& gh release view $tag --repo $repo --json isDraft,url,assets 2>$null
$existingFound=$LASTEXITCODE -eq 0
if($existingFound){
 $state=$existing|ConvertFrom-Json
 if(!$state.isDraft){
  if(!$ReuseCandidate){throw 'Release already published; increase version for new software, or use -ReuseCandidate to resume verification only'}
  $asset=@($state.assets|Where-Object name -eq $assetName)
  if($asset.Count -ne 1 -or $asset[0].digest -ne ('sha256:'+$sha)){throw 'Published bytes differ; never replace a published package'}
  & "$PSScriptRoot\verify_release.ps1" -CandidateDirectory $stage
  if(!$?){throw 'Published verification failed'}
  & "$PSScriptRoot\cleanup_latest.ps1" -CandidateDirectory $stage
  Write-Output 'Existing release verified; no source commit or asset replacement performed.'
  return
 }
}
$allowed=@('.github','.gitignore','.gitattributes','AGENTS.md','Directory.Build.props','Local.Build.props.example','README.md','THIRD_PARTY_NOTICES.md','assets','src','tests','tools','docs','release','使用说明.md','功能说明.html','先看我.txt','版本说明.txt')
Run 'git' (@('add','-A','--')+$allowed)
Run $python @('tools/audit_publication.py','--staged')
& git diff --cached --quiet
if($LASTEXITCODE -eq 1){Run 'git' @('commit','-m',("Release "+$version+" and synchronize distribution"))}
elseif($LASTEXITCODE -ne 0){throw 'Cannot inspect staged changes'}
$branch=(& git branch --show-current).Trim();if(!$branch){throw 'Detached HEAD cannot be published'}
Run 'git' @('push','-u','origin',('HEAD:refs/heads/'+$branch))
$commit=(& git rev-parse HEAD).Trim()
if(!$existingFound){
 Run 'gh' @('release','create',$tag,$uploadBundle,$sumFile,'--repo',$repo,'--draft','--target',$commit,'--title',("绘星画师助手 "+$version),'--notes-file',$notes)
}else{
 foreach($path in @($uploadBundle,$sumFile)){
  $name=[IO.Path]::GetFileName($path)
  $asset=@($state.assets|Where-Object name -eq $name)
  if($asset.Count -eq 0){Run 'gh' @('release','upload',$tag,$path,'--repo',$repo)}
  elseif($asset.Count -ne 1 -or $asset[0].digest -ne ('sha256:'+(Get-FileHash -LiteralPath $path).Hash.ToLowerInvariant())){throw 'Draft asset differs; inspect it rather than silently replacing'}
 }
}
Run 'gh' @('release','edit',$tag,'--repo',$repo,'--draft=false','--latest')
& "$PSScriptRoot\verify_release.ps1" -CandidateDirectory $stage
if(!$?){throw 'Published verification failed'}
@{version=$version;commit=$commit;branch=$branch;release=("https://github.com/"+$repo+"/releases/tag/"+$tag);sha256=$sha;download_verified=$true}|ConvertTo-Json|Set-Content (Join-Path $root ("artifacts\github-publish-"+$version+".json")) -Encoding utf8
& "$PSScriptRoot\cleanup_latest.ps1" -CandidateDirectory $stage
Write-Output ("Published https://github.com/"+$repo+"/releases/tag/"+$tag)
