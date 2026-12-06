"""Verify exact ZIP members, manifest hashes and required offline entry points."""
from pathlib import Path,PurePosixPath
import argparse,json,zipfile,hashlib,os,stat
parser=argparse.ArgumentParser()
parser.add_argument('archive',type=Path)
parser.add_argument('--directory',type=Path)
args=parser.parse_args();path=args.archive
with zipfile.ZipFile(path) as z:
 assert z.testzip() is None
 names=z.namelist();assert len(names)==len(set(names))
 roots={PurePosixPath(n).parts[0] for n in names};assert len(roots)==1
 prefix=next(iter(roots))+'/'
 assert all(n.startswith(prefix) and '\\' not in n and ':' not in n and not PurePosixPath(n).is_absolute() and '..' not in PurePosixPath(n).parts for n in names)
 manifest=json.loads(z.read(prefix+'manifest.json'));files=manifest['files_sha256']
 assert set(names)=={prefix+n for n in files}|{prefix+'manifest.json'}
 for name,expected in files.items():assert hashlib.sha256(z.read(prefix+name)).hexdigest()==expected,name
 for name in ['绘星画师助手.exe','绘星画师助手.exe.config','功能说明.html','先看我.txt','版本说明.txt','payload/BepInEx/plugins/HuixingArtist/Huixing.ArtistAssistant.dll','payload/BepInEx/plugins/HuixingArtist/Huixing.Geometry.dll','payload/BepInEx/plugins/HuixingArtist/Clipper2Lib.dll']:assert name in files,name
 assert not any(t in name.lower() for name in files for t in ['settings.json','captures/','research/','artifacts/','assembly-csharp','reference-managed','huixing.drawguess.dll'])
 if args.directory:
  directory=args.directory
  assert not directory.is_symlink() and directory.is_dir()
  members=list(directory.rglob('*'))
  assert not any(p.is_symlink() or (getattr(os.lstat(p),'st_file_attributes',0)&stat.FILE_ATTRIBUTE_REPARSE_POINT) for p in members)
  assert {p.relative_to(directory).as_posix() for p in members if p.is_file()}==set(files)|{'manifest.json'}
  assert (directory/'manifest.json').read_bytes()==z.read(prefix+'manifest.json')
  for name,expected in files.items():assert hashlib.sha256((directory/name).read_bytes()).hexdigest()==expected,name
 print(f'Bundle verified: version {manifest["version"]}, {len(names)} exact members, CRC and every SHA256 passed.')
