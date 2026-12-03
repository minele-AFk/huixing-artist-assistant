using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Huixing.Artist;
using UnityEngine;
using Old=Huixing.Baseline.StrokeGeometry;
class Program
{
 static readonly List<string> checks=new List<string>();
 static void Check(bool ok,string label){if(!ok)throw new Exception(label);checks.Add(label);}
 static Color Red=new Color(1,0,0),Blue=new Color(0,0,1);
 static Sample[] Square(double half)=>new[]{new Sample(-half,-half),new Sample(half,-half),new Sample(half,half),new Sample(-half,half)};
 static Vector2[] V(Sample[] p)=>p.Select(s=>new Vector2((float)s.X,(float)s.Y)).ToArray();
 static bool Equal(Color a,Color b)=>a.r==b.r&&a.g==b.g&&a.b==b.b&&a.a==b.a;
 static void Main(string[] args)
 {
  string output=Path.GetFullPath(args[0]);Directory.CreateDirectory(output);Picker();Equivalence();
  var results=new List<object>();var stroke=Enumerable.Range(0,10000).Select(i=>new Sample(i*.001,Math.Sin(i*.01),.2+.8*(i%100)/100d)).ToArray();
  results.Add(new{name="pressure_10000",baseline=Measure(()=>Old.Outline(stroke,.1,1.3,.1,true,true,true)),current=Measure(()=>StrokeGeometry.Outline(stroke,.1,1.3,.1,true,true,true))});
  var duplicate=Enumerable.Range(0,10000).Select(i=>new Sample(0,0)).ToArray();
  results.Add(new{name="gaps_10000_identical",baseline=Measure(()=>Old.CloseGaps(duplicate,.05),3),current=Measure(()=>StrokeGeometry.CloseGaps(duplicate,.05),7)});
  var sparse=Enumerable.Range(0,10000).Select(i=>new Sample((i/2)*.1+(i%2)*.03,0)).ToArray();
  results.Add(new{name="gaps_10000_sparse",baseline=Measure(()=>Old.CloseGaps(sparse,.05)),current=Measure(()=>StrokeGeometry.CloseGaps(sparse,.05))});
  var paths=Enumerable.Range(0,10000).Select(i=>new ColorPath{Id=i,Points=new[]{new Sample(i%100,i/100),new Sample(i%100+.4,i/100+.2)},Radius=.15,Order=i%10,Sequence=i}).ToArray();
  var build=Measure(()=>new ColorHitIndex(paths));var index=new ColorHitIndex(paths);int picked=-1;var rng=new Random(87);
  var queries=Enumerable.Range(0,2000).Select(i=>new Sample(rng.NextDouble()*100,rng.NextDouble()*100)).ToArray();
  Func<int,bool> visible=i=>i%7!=0;foreach(var q in queries)Check(index.TryPick(q.X,q.Y,visible,out int hit)==Linear(paths,q,visible,out int expected)&&hit==expected,"indexed and linear pick agree "+checks.Count);
  results.Add(new{name="picker_10000_build",current=build});
  results.Add(new{name="picker_2000_queries_10000_paths",baseline=Measure(()=>{foreach(var q in queries)Linear(paths,q,visible,out picked);}),current=Measure(()=>{foreach(var q in queries)index.TryPick(q.X,q.Y,visible,out picked);})});
  // Query latency distribution includes actual hits and blank points, no rebuild.
  var latencies=new double[queries.Length];for(int i=0;i<queries.Length;i++){long start=Stopwatch.GetTimestamp();index.TryPick(queries[i].X,queries[i].Y,visible,out picked);latencies[i]=(Stopwatch.GetTimestamp()-start)*1000000d/Stopwatch.Frequency;}Array.Sort(latencies);
  var report=new{ok=true,runtime=Environment.Version.ToString(),checks=checks.Count,passed=checks,benchmarks=results,picker_query_us=new{p50=latencies[latencies.Length/2],p95=latencies[latencies.Length*95/100]},comparison="0.1.5 own geometry baseline and equal-rule linear picker; not execution of reference plugin",gui_opened=false,game_loaded=false,os_input=false};
  File.WriteAllText(Path.Combine(output,"report.json"),Newtonsoft.Json.JsonConvert.SerializeObject(report,Newtonsoft.Json.Formatting.Indented));Console.WriteLine(checks.Count+" geometry/production-picker checks passed; no engine, game, GUI or input.\n"+Newtonsoft.Json.JsonConvert.SerializeObject(new{runtime=report.runtime,results,report.picker_query_us},Newtonsoft.Json.Formatting.Indented));
 }
 static void Picker()
 {
  var picker=new CanvasColorPicker();var m=new DrawModule(new Color(.2f,.3f,.4f));var edge=new EdgeCollider2D{enabled=false,points=new[]{new Vector2(0,0),new Vector2(2,0)},edgeRadius=.2f};var line=new DrawableLine(edge){RGBColor=Red};m.LineParent.Elements.Add(line);
  bool Pick(double x,double y,Color expected,bool fresh=true,bool white=true)=>picker.Pick(m,0,new Vector2((float)x,(float)y),fresh,white,out var c)&&Equal(c,expected);
  Check(Pick(1,.1,Red),"disabled hover collider still picks visible line color");
  Check(Pick(1,.25,Color.white),"outside stored hover radius returns blank");
  picker.MapScreen=p=>new Vector2(p.x*2,p.y*2);Check(Pick(.5,.05,Red),"canvas-only zoom maps picker input into source geometry");Check(Pick(.5,.15,Color.white),"canvas mapping applies once without inflating hit width");picker.MapScreen=null;
  Check(Pick(5,5,new Color(.2f,.3f,.4f),true,false),"blank setting selects actual canvas background");
  edge.offset=new Vector2(4,2);edge.transform.position=new Vector3(10,20);edge.transform.localToWorldMatrix=new Matrix4x4{m01=-2,m10=3};
  Check(Pick(6,35,Red),"collider offset rotation and nonuniform scaling map correctly");Check(Pick(6.6,35,Color.white),"nonuniform scaling does not inflate narrow hit axis");
  Camera.main.scale=2;Camera.main.offsetX=2;Camera.main.offsetY=1;
  Check(Pick(2,17,Red),"mouse screen coordinates account for camera zoom and pan exactly once");Camera.main=new Camera();
  var disc=new DrawableDisc(new CircleCollider2D{enabled=false,radius=1}){RGBColor=Blue};m.LineParent.Elements.Add(disc);
  Check(Pick(.2,.2,Blue),"disabled circle collider picks a dot");
  var shape=new DrawableShape(new PolygonCollider2D{enabled=false,paths=new[]{V(Square(3)),V(Square(1))}}){RGBColor=Red};shape.Renderer.SortingOrder=5;m.LineParent.Elements.Add(shape);
  Check(Pick(2,0,Red),"polygon outer ring picks fill");Check(Pick(.2,.2,Blue),"polygon hole exposes lower dot");Check(Pick(1,0,Red),"polygon hole boundary remains pickable");
  shape.Renderer.enabled=false;Check(Pick(2,0,Color.white,false),"disabled renderer excluded without rebuilding");shape.Renderer.enabled=true;
  shape.IsMarkedAsDeleted=true;Check(Pick(2,0,Color.white,false),"deleted drawable excluded without rebuilding");shape.IsMarkedAsDeleted=false;
  shape.gameObject.activeInHierarchy=false;Check(Pick(2,0,Color.white,false),"hidden layer excluded without rebuilding");shape.gameObject.activeInHierarchy=true;
  shape.LineDropperable=null;Check(Pick(2,0,Color.white,false),"non-dropper target excluded");shape.LineDropperable=new object();
  disc.Renderer.SortingLayerID=10;Check(Pick(.9,0,Blue),"sorting layer has priority over order");
  var top=new DrawableDisc(new CircleCollider2D{radius=2}){RGBColor=Red};top.Renderer.SortingLayerID=10;top.Renderer.SortingOrder=1;m.LineParent.Elements.Add(top);
  Check(Pick(0,0,Red),"renderer order resolves overlapping drawables");top.Renderer.SortingOrder=0;disc.transform.position=new Vector3(0,0,-1);
  Check(Pick(0,0,Blue),"smaller Z depth wins same layer and order");disc.transform.position=new Vector3(0,0,0);
  Check(Pick(0,0,Red),"later source drawable wins final visual tie");top.RGBColor=Blue;Check(Pick(0,0,Blue,false),"cached geometry reads current drawable color");
  var added=new DrawableDisc(new CircleCollider2D{radius=2}){RGBColor=Red};added.Renderer.SortingLayerID=30;m.LineParent.Elements.Add(added);Time.realtimeSinceStartup=1;
  Check(Pick(0,0,Red,false),"held pick periodically sees newly arriving drawables");
  m.DrawSurface.Contains=false;Check(!picker.Pick(m,0,new Vector2(0,0),true,true,out _),"outside drawable surface does not change current color");m.DrawSurface.Contains=true;
  UnityEngine.EventSystems.EventSystem.current.Blocked=true;Check(!picker.Pick(m,0,new Vector2(0,0),true,true,out _),"native UI over canvas prevents mouse/G from sampling behind it");UnityEngine.EventSystems.EventSystem.current.Blocked=false;
  UnityEngine.EventSystems.EventSystem.current.Tool=true;Check(!picker.Pick(m,0,new Vector2(0,0),true,true,out _),"drawing-tool UI is not treated as blank canvas");UnityEngine.EventSystems.EventSystem.current.Tool=false;
  var root=new RectTransform();root.Elements.Add(disc);var layered=new LayerDrawModule(new[]{root});
  Check(picker.Pick(layered,1,new Vector2(0,0),true,true,out var c)&&Equal(c,Blue),"layered module enumerates native layer roots");
  var lobby=new LobbyDrawModule();lobby.Shared.Add(line);lobby.Shared.Add(disc);Check(picker.Pick(lobby,2,new Vector2(0,0),true,true,out c)&&Equal(c,Blue),"tea canvas includes shared collaborator targets");
  picker.Reset();Check(picker.Pick(layered,1,new Vector2(0,0),false,true,out c)&&Equal(c,Blue),"focus/module cache reset rebuilds on next pick");
 }
 static void Equivalence()
 {
  var r=new Random(8016);
  for(int test=0;test<160;test++)
  {
   var points=new List<Sample>();for(int i=0;i<2+test*3;i++){var p=new Sample(r.NextDouble()*5,r.NextDouble()*5,r.NextDouble());points.Add(p);if(test%2==0&&i%7==0)points.Add(p);}
   bool start=(test&1)==0,end=(test&2)==0,sharp=(test&4)==0;double radius=.1+test*.01,gamma=.2+test*.01;
   var old=Old.Outline(points,radius,gamma,.1,start,end,sharp);var now=StrokeGeometry.Outline(points,radius,gamma,.1,start,end,sharp);
   Check(old.Count==now.Count&&old.Zip(now,(a,b)=>a.X==b.X&&a.Y==b.Y).All(v=>v),"pressure outline exactly preserves baseline points "+test);
   var endpoints=new List<Sample>();for(int i=0;i<test*2;i++)endpoints.Add(i%5==0?new Sample(0,0):new Sample(Math.Round(r.NextDouble()*2,2),Math.Round(r.NextDouble()*2,2)));
   var aG=Old.CloseGaps(endpoints,.2);var bG=StrokeGeometry.CloseGaps(endpoints,.2);
   Check(aG.Select(p=>p.Item1+","+p.Item2).SequenceEqual(bG.Select(p=>p.Item1+","+p.Item2)),"gap greedy pairing and tie order preserve baseline "+test);
  }
  var duplicate=Enumerable.Range(0,2000).Select(i=>new Sample(0,0)).ToList();duplicate.Add(new Sample(.02,0));duplicate.Add(new Sample(0,0));
  Check(Old.CloseGaps(duplicate,.05).Select(p=>p.ToString()).SequenceEqual(StrokeGeometry.CloseGaps(duplicate,.05).Select(p=>p.ToString())),"thousands of exact duplicates preserve closest unmatched endpoint");
 }
 static bool Linear(ColorPath[] paths,Sample q,Func<int,bool> visible,out int id)
 {ColorPath best=null;foreach(var p in paths)if(ColorPath.Above(p,best)&&visible(p.Id)&&p.Contains(q.X,q.Y))best=p;id=best?.Id??-1;return best!=null;}
 static readonly Func<long> Allocated=MakeAllocator();
 static Func<long> MakeAllocator(){var method=typeof(GC).GetMethod("GetAllocatedBytesForCurrentThread");return method==null?(Func<long>)(()=>-1):(Func<long>)Delegate.CreateDelegate(typeof(Func<long>),method);}
 static object Measure(Action work,int count=7)
 {work();var times=new List<double>();var bytes=new List<long>();for(int i=0;i<count;i++){long before=Allocated();var timer=Stopwatch.StartNew();work();timer.Stop();long after=Allocated();times.Add(timer.Elapsed.TotalMilliseconds);if(before>=0)bytes.Add(after-before);}times.Sort();bytes.Sort();return new{median_ms=times[count/2],min_ms=times[0],allocated_bytes=bytes.Count>0?(long?)bytes[bytes.Count/2]:null,iterations=count};}
}
