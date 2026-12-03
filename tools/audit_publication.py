"""Check exact staged files before a public push. Does not print secret values."""
from pathlib import Path
import subprocess,argparse,re
ROOT=Path(__file__).resolve().parents[1]
parser=argparse.ArgumentParser();parser.add_argument('--staged',action='store_true',required=True);parser.parse_args()
paths=subprocess.check_output(['git','diff','--cached','--name-only','-z'],cwd=ROOT).decode('utf-8').split('\0')
issues=[];checked=0
for name in filter(None,paths):
 parts=Path(name).parts
 if set(parts)&{'research','artifacts','dist','.cache','bin','obj','__pycache__'} or Path(name).name in {'Local.Build.props','settings.json','.env'} or name.startswith('tests/ReferenceChecks/'):
  issues.append((name,'excluded private/generated path'));continue
 result=subprocess.run(['git','show',':'+name],cwd=ROOT,capture_output=True)
 if result.returncode:continue  # staged deletion
 data=result.stdout;checked+=1
 if len(data)>8*1024*1024:issues.append((name,'oversized source file'))
 if b'\0' in data:continue
 text=data.decode('utf-8-sig',errors='replace')
 if re.search(r'(?:gh[pousr]_[A-Za-z0-9]{20,}|github_pat_[A-Za-z0-9_]{25,}|sk-(?:proj-)?[A-Za-z0-9_-]{24,})',text):issues.append((name,'credential-like literal'))
 if re.search(r'[A-Za-z]:[\\/]Users[\\/][^\\/\s<]+',text):issues.append((name,'personal user path'))
 if re.search(r'(?:F:[\\/]工具|D:[\\/]SteamLibrary)',text):issues.append((name,'machine-specific development path'))
 if '-----BEGIN PRIVATE KEY-----' in text and not name.endswith('audit_publication.py'):issues.append((name,'private key'))
if issues:
 for name,reason in issues:print(name+': '+reason)
 raise SystemExit('Publication audit failed.')
print(f'Publication audit passed: {checked} staged files; no excluded paths or credential literals.')
