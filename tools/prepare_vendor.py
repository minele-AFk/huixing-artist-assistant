"""Fetch pinned public framework files; never fetch game/reference assemblies."""
from pathlib import Path
import hashlib,urllib.request,zipfile
ROOT=Path(__file__).resolve().parents[1]
FILES={
 'BepInEx_win_x64_5.4.23.2.zip':('https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.2/BepInEx_win_x64_5.4.23.2.zip','f752ce4e838f4c305b9da1404b6745f2cff23b8bfd494f79f0c84d0a01f59b46'),
 'BepInEx-5.4.23.2-LICENSE.txt':('https://raw.githubusercontent.com/BepInEx/BepInEx/v5.4.23.2/LICENSE','e6e534ef6f4347b6449407ee046a3d09cb0174c6f688c996ad0bed94b74b3933'),
 'BepInEx-5.4.23.2-source.zip':('https://codeload.github.com/BepInEx/BepInEx/zip/refs/tags/v5.4.23.2','6eb1c4cf1b59f45dc5856d6cfe011bd46a0daac7e801fa8a6009c2bbd642ab3d')}
def prepare():
 cache=ROOT/'.cache/vendor';cache.mkdir(parents=True,exist_ok=True)
 for name,(url,expected) in FILES.items():
  p=cache/name
  if not p.exists():
   request=urllib.request.Request(url,headers={'User-Agent':'Huixing-ArtistAssistant-build'})
   with urllib.request.urlopen(request,timeout=90) as response:data=response.read(20*1024*1024+1)
   if len(data)>20*1024*1024 or hashlib.sha256(data).hexdigest()!=expected:raise ValueError('Pinned vendor hash mismatch: '+name)
   temp=p.with_name(name+'.download');temp.write_bytes(data);temp.replace(p)
  if hashlib.sha256(p.read_bytes()).hexdigest()!=expected:raise ValueError('Cached vendor hash mismatch: '+name)
 with zipfile.ZipFile(cache/'BepInEx_win_x64_5.4.23.2.zip') as z:
  assert z.testzip() is None
  for entry in z.infolist():
   if entry.is_dir() or not entry.filename.startswith('BepInEx/core/'):continue
   p=(cache/entry.filename).resolve();assert p.is_relative_to(cache.resolve())
   p.parent.mkdir(parents=True,exist_ok=True);data=z.read(entry)
   if not p.exists() or p.read_bytes()!=data:p.write_bytes(data)
 return cache
if __name__=='__main__':print(prepare())
