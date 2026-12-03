"""Run the exact production validation method with inert data structures."""
from pathlib import Path
import subprocess,json
root=Path(__file__).resolve().parents[1]
source=(root/'src/Assistant/SnapshotService.cs').read_text(encoding='utf-8')
validation=source[source.index('        static void Validate('):source.index('        internal void Replay(')]
host=root/'artifacts/snapshot-validation/host';host.mkdir(parents=True,exist_ok=True)
program='''using System;using System.IO;using System.Linq;using System.Collections.Generic;
class Point {public float x,y;}
class LineInformation {public int Layer=1,DrawElementType=0,BrushSize=10;public Point[] Points={new Point(),new Point()};public float AspectRatio=1.777f,ScaleFactorWidth=1;}
class Program {
'''+validation+'''
static int count;static void Reject(Action action){bool rejected=false;try{action();}catch(InvalidDataException){rejected=true;}if(!rejected)throw new Exception("bad snapshot accepted");count++;}
static void Main(){Validate(new List<LineInformation>{new LineInformation()});count++;
Reject(()=>Validate(null));Reject(()=>Validate(new List<LineInformation>{null}));
Reject(()=>Validate(new List<LineInformation>{new LineInformation{Layer=-1}}));
Reject(()=>Validate(new List<LineInformation>{new LineInformation{DrawElementType=3}}));
Reject(()=>Validate(new List<LineInformation>{new LineInformation{BrushSize=0}}));
Reject(()=>Validate(new List<LineInformation>{new LineInformation{AspectRatio=float.NaN}}));
Reject(()=>Validate(new List<LineInformation>{new LineInformation{ScaleFactorWidth=float.PositiveInfinity}}));
Reject(()=>Validate(new List<LineInformation>{new LineInformation{Points=new[]{new Point{x=float.NaN},new Point()}}}));
Reject(()=>Validate(Enumerable.Repeat(new LineInformation(),120001).ToList()));
Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(new{ok=true,checks=count,production_method=true,game_loaded=false,gui_opened=false}));}}
'''
(host/'Program.cs').write_text(program,encoding='utf-8')
(host/'Checks.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><NoWarn>CS0649</NoWarn></PropertyGroup></Project>',encoding='utf-8')
r=subprocess.run(['dotnet','run','--project',str(host/'Checks.csproj'),'-c','Release','--verbosity','quiet'],capture_output=True,text=True,encoding='utf-8',timeout=40,creationflags=subprocess.CREATE_NO_WINDOW)
assert r.returncode==0,(r.stdout,r.stderr)
report=json.loads(next(line for line in r.stdout.splitlines() if line.startswith('{')))
assert report['ok'] and report['checks']==10
(host.parent/'report.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
print(json.dumps(report))
