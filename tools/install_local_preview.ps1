param([string]$Game=$env:HUIXING_GAME_ROOT,[string]$PluginSource)
$ErrorActionPreference='Stop'
$projectRoot=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
if(!$Game -and (Test-Path -LiteralPath (Join-Path $projectRoot 'Local.Build.props'))){$Game=([xml](Get-Content -LiteralPath (Join-Path $projectRoot 'Local.Build.props') -Raw)).Project.PropertyGroup.HuixingGameRoot}
if(!$Game){throw 'Set HUIXING_GAME_ROOT or pass -Game'}
if(Get-Process -Name 'Draw&Guess' -ErrorAction SilentlyContinue){throw '游戏仍在运行，未更新。请保存作品并退出。'}
$assembly=Join-Path $Game 'Draw&Guess_Data\Managed\Assembly-CSharp.dll'
if((Get-FileHash -LiteralPath $assembly).Hash -ne '9207F87EE121333BFAAEBB2C2F0B7B957788F93F3359750F994EE8DD52C7D01A'){throw '游戏版本不匹配'}
if(!$Game){throw 'Set HUIXING_GAME_ROOT or pass -Game with the actual game folder'}
$sourceFolder=if($PluginSource){[IO.Path]::GetFullPath($PluginSource)}else{Join-Path $projectRoot 'src\Assistant\bin\Release\net472'}
$targetFolder=Join-Path $Game 'BepInEx\plugins\HuixingArtist'
$names=@('Clipper2Lib.dll','Huixing.Geometry.dll','Huixing.ArtistAssistant.dll')
foreach($name in $names){if(!(Test-Path -LiteralPath (Join-Path $sourceFolder $name))){throw "缺少发行依赖：$name"}}
$expectedVersion=([xml](Get-Content -LiteralPath (Join-Path $projectRoot 'src\Assistant\Assistant.csproj') -Raw)).Project.PropertyGroup.Version
$sourceVersion=[Diagnostics.FileVersionInfo]::GetVersionInfo((Join-Path $sourceFolder 'Huixing.ArtistAssistant.dll')).ProductVersion
if($sourceVersion.Split('+')[0] -ne $expectedVersion){throw '安装源不是当前版本，未更新'}
$adapter=Join-Path $Game 'BepInEx\plugins\Huixing\Huixing.DrawGuess.dll'
$adapterHash=if(Test-Path -LiteralPath $adapter){(Get-FileHash -LiteralPath $adapter).Hash}else{''}
$stamp=Get-Date -Format 'yyyyMMdd-HHmmss-fff'
$backupFolder=Join-Path $env:LOCALAPPDATA ('HuixingArtist\backups\assistant-'+$stamp)
New-Item -ItemType Directory -Path $backupFolder -Force | Out-Null
$items=@()
foreach($name in $names){$targetFile=Join-Path $targetFolder $name;$saved=Join-Path $backupFolder $name;if(Test-Path -LiteralPath $targetFile){Copy-Item -LiteralPath $targetFile -Destination $saved;if((Get-FileHash -LiteralPath $targetFile).Hash -ne (Get-FileHash -LiteralPath $saved).Hash){throw "备份不符：$name"}}}
foreach($name in $names){
 if(Get-Process -Name 'Draw&Guess' -ErrorAction SilentlyContinue){throw '游戏已启动，停止更新，保留备份'}
 $source=Join-Path $sourceFolder $name;$target=Join-Path $targetFolder $name
 Copy-Item -LiteralPath $source -Destination $target -Force
 $hash=(Get-FileHash -LiteralPath $target).Hash
 if($hash -ne (Get-FileHash -LiteralPath $source).Hash){throw "安装哈希不符：$name"}
 $items+=@{file=$target;sha256=$hash;backup=(Join-Path $backupFolder $name)}
}
$target=Join-Path $targetFolder 'Huixing.ArtistAssistant.dll'
$hash=(Get-FileHash -LiteralPath $target).Hash
$backup=Join-Path $backupFolder 'Huixing.ArtistAssistant.dll'
if($adapterHash -and $adapterHash -ne (Get-FileHash -LiteralPath $adapter).Hash){throw '原自动绘画插件哈希发生变化'}
$report=@{utc=(Get-Date).ToUniversalTime().ToString('o');installed=$target;sha256=$hash;backup=$backup;adapter_sha256=$adapterHash;game_started=$false;files=$items}
$report | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $projectRoot 'artifacts\local-install.json') -Encoding utf8
$report | ConvertTo-Json
