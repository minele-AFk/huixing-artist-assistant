"""Create a clean friend bundle; ZIP is produced only with explicit --zip."""
from pathlib import Path
import argparse,hashlib,json,shutil,zipfile
root=Path(__file__).resolve().parents[1]
parser=argparse.ArgumentParser();parser.add_argument('--version',required=True);parser.add_argument('--zip',action='store_true');parser.add_argument('--output-root',type=Path,default=root/'dist');args=parser.parse_args()
version=args.version;source=args.output_root/f'绘星画师助手_{version}_开发预览';target=args.output_root/f'绘星画师助手_{version}_好友即用'
if target.exists():raise SystemExit('Preserve existing share output; choose a new version.')
original=json.loads((source/'manifest.json').read_text(encoding='utf-8'));assert original['version']==version
for name,h in original['files_sha256'].items():assert hashlib.sha256((source/name).read_bytes()).hexdigest()==h,name
target.mkdir()
for name in ['绘星画师助手.exe','绘星画师助手.exe.config','先看我.txt','功能说明.html','版本说明.txt']:
 shutil.copy2(source/name,target/name)
for name in ['payload','licenses']:shutil.copytree(source/name,target/name)
files={p.relative_to(target).as_posix():hashlib.sha256(p.read_bytes()).hexdigest() for p in target.rglob('*') if p.is_file()}
assert not any(t in name.lower() for name in files for t in ['settings.json','captures/','artifacts/','research/','assembly-csharp','unityengine','huixing.drawguess.dll','reference-managed'])
manifest={'version':version,'stage':'friend-preview','game_build':'26790399-beta','plugin_guid':'local.huixing.artist','files_sha256':files,'personal_data_included':False,'game_or_reference_assemblies_included':False,'game_live_verified_this_release':False}
(target/'manifest.json').write_text(json.dumps(manifest,ensure_ascii=False,indent=2),encoding='utf-8')
archive=None
if args.zip:
 archive=target.parent/(target.name+'.zip')
 if archive.exists():raise SystemExit('Preserve existing archive.')
 with zipfile.ZipFile(archive,'x',zipfile.ZIP_DEFLATED,compresslevel=9) as z:
  for p in sorted(target.rglob('*')):
   if p.is_file():z.write(p,arcname=(Path(target.name)/p.relative_to(target)).as_posix())
 with zipfile.ZipFile(archive) as z:
  assert z.testzip() is None
  expected={f'{target.name}/{p.relative_to(target).as_posix()}' for p in target.rglob('*') if p.is_file()}
  assert set(z.namelist())==expected
report={'ok':True,'version':version,'directory':str(target),'files':len(files)+1,'archive':str(archive) if archive else None,'archive_created':args.zip,'archive_bytes':archive.stat().st_size if archive else 0,'archive_sha256':hashlib.sha256(archive.read_bytes()).hexdigest() if archive else None,'personal_data_included':False,'game_launched':False}
(root/f'artifacts/share-release-{version}.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps(report,ensure_ascii=False,indent=2))
