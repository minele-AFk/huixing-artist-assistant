"""Assemble the independent preview. Does not install, launch or create ZIPs."""
from pathlib import Path
import hashlib,json,shutil,zipfile,subprocess,argparse,re,xml.etree.ElementTree as ET
ROOT=Path(__file__).resolve().parents[1]
parser=argparse.ArgumentParser();parser.add_argument('--version',default=ET.parse(ROOT/'src/Assistant/Assistant.csproj').findtext('.//Version'));parser.add_argument('--output-root',type=Path,default=ROOT/'dist');args=parser.parse_args();version=args.version
assert re.fullmatch(r'\d+\.\d+\.\d+',version)
for name in ['Assistant','Launcher']:
 assert ET.parse(ROOT/f'src/{name}/{name}.csproj').findtext('.//Version')==version
DIST=args.output_root/f'绘星画师助手_{version}_开发预览'
if DIST.exists():raise SystemExit('Preserve existing release; choose a new version or recycle the verified generated output first.')
DIST.mkdir(parents=True)
launcher=ROOT/'src/Launcher/bin/Release/net472/绘星画师助手.exe'
plugin=ROOT/'src/Assistant/bin/Release/net472/Huixing.ArtistAssistant.dll'
shutil.copy2(launcher,DIST/launcher.name)
config=launcher.with_suffix('.exe.config')
if config.exists():shutil.copy2(config,DIST/config.name)
from prepare_vendor import prepare
vendor=prepare()
loader=vendor/'BepInEx_win_x64_5.4.23.2.zip'
assert hashlib.sha256(loader.read_bytes()).hexdigest()=='f752ce4e838f4c305b9da1404b6745f2cff23b8bfd494f79f0c84d0a01f59b46'
payload=DIST/'payload';payload.mkdir()
with zipfile.ZipFile(loader) as z:
 assert z.testzip() is None
 for item in z.infolist():
  if item.is_dir():continue
  target=(payload/item.filename).resolve();assert target.is_relative_to(payload.resolve())
  target.parent.mkdir(parents=True,exist_ok=True);target.write_bytes(z.read(item))
target=payload/'BepInEx/plugins/HuixingArtist/Huixing.ArtistAssistant.dll';target.parent.mkdir(parents=True);shutil.copy2(plugin,target)
for dependency in ['Huixing.Geometry.dll','Clipper2Lib.dll']:
 shutil.copy2(plugin.parent/dependency,target.parent/dependency)
shutil.copy2(ROOT/'使用说明.md',DIST/'使用说明.md')
for name in ['功能说明.html','先看我.txt','版本说明.txt']:
 shutil.copy2(ROOT/name,DIST/name)
shutil.copytree(ROOT/'docs',DIST/'docs',ignore=shutil.ignore_patterns('skin-feed-example.json','update-feed-example.txt'))
licenses=DIST/'licenses';licenses.mkdir()
shutil.copy2(ROOT/'assets/README.md',licenses/'插画来源.md')
shutil.copy2(Path.home()/'.nuget/packages/clipper2/2.0.0/License.txt',licenses/'Clipper2-2.0.0-LICENSE.txt')
(licenses/'Clipper2-source.txt').write_text('Clipper2 2.0.0 by Angus Johnson. Boost Software License 1.0.\nhttps://github.com/AngusJohnson/Clipper2\nhttps://www.nuget.org/packages/Clipper2/2.0.0\n',encoding='utf-8')
for name in ['BepInEx-5.4.23.2-LICENSE.txt','BepInEx-5.4.23.2-source.zip']:
 shutil.copy2(vendor/name,licenses/name)
(licenses/'来源.txt').write_text('BepInEx 5.4.23.2 Windows x64 原始发行文件，未修改。\nhttps://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.2\n此确切版本MIT许可；保留随包各组件权利与来源。\n绘星画师助手为原创实现。游戏程序集仅作开发引用，不随包分发。\n',encoding='utf-8')
files={p.relative_to(DIST).as_posix():hashlib.sha256(p.read_bytes()).hexdigest() for p in DIST.rglob('*') if p.is_file()}
assert not any('Assembly-CSharp' in n or 'UnityEngine' in n or n.endswith('咕咕插件.exe') for n in files)
assert not any('Huixing.DrawGuess.dll' in n for n in files)
(DIST/'manifest.json').write_text(json.dumps({'version':version,'stage':'development-preview','game_build':'26790399-beta','files_sha256':files,'plugin_guid':'local.huixing.artist','gui_live_verified':f'{version} pending user game test; historical tests are not current acceptance','ui_validation':{'launcher':'native offscreen rendering','overlay':'inert production uGUI layout/event host','visible_window_opened_this_release':False},'all_reference_features_accepted':False},ensure_ascii=False,indent=2),encoding='utf-8')
report={'ok':True,'scope':'package operation only; local installation is recorded separately','directory':str(DIST),'files':len(files)+1,'bytes':sum(p.stat().st_size for p in DIST.rglob('*') if p.is_file()),'archive_created':False,'local_installation_performed':False,'game_launched':False,'game_assemblies_redistributed':False,'assistant_sha256':hashlib.sha256(target.read_bytes()).hexdigest(),'launcher_sha256':hashlib.sha256(launcher.read_bytes()).hexdigest()}
artifact=ROOT/'artifacts';artifact.mkdir(exist_ok=True)
(artifact/f'release-{version}.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps(report,ensure_ascii=False,indent=2))
