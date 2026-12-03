using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using Huixing.Kernel;
using Clipper2Lib;
class Program
{
 static List<string> passed=new List<string>();static void Check(bool p,string label){if(!p)throw new Exception(label);passed.Add(label);}
 static InkPath Line(double ax,double ay,double bx,double by,double r=.01)=>new InkPath(new[]{new V2(ax,ay),new V2(bx,by)},r);
 static InkPath Ring(double a,double b,double c,double d)=>new InkPath(new[]{new V2(a,b),new V2(c,b),new V2(c,d),new V2(a,d)},.00001,true,true);
 static void Main(string[] args)
 {
  string output=args[0];Directory.CreateDirectory(output);var no=CancellationToken.None;var fill=new FillMap();var square=Ring(2,2,8,8);var inner=Ring(4,4,6,6);var source=new[]{square,inner};
  var region=fill.Solve(source,new V2(3,3),0,0,10,10,0,1,no);Check(region!=null&&region.Rings.Length==2&&region.Contains(new V2(3,3))&&!region.Contains(new V2(5,5)),"nested contours preserve unpainted island hole");
  Check(Math.Abs(region.Area-32)<.005,"vector region area avoids raster simplification loss");
  fill.Solve(source,new V2(3,4),0,0,10,10,0,1,no);Check(fill.CacheHit&&fill.RetainedBytes<=FillMap.CacheBudget,"same geometry and settings reuse bounded four-megabyte cache");
  fill.Solve(source,new V2(3,3),0,0,10,10,.01,1,no);Check(!fill.CacheHit,"gap setting invalidates geometry cache");fill.Solve(source,new V2(3,3),0,0,10,10,.01,2,no);Check(!fill.CacheHit,"content revision invalidates geometry cache");
  var middle=fill.Solve(source,new V2(5,5),0,0,10,10,0,3,no);Check(middle!=null&&middle.Contains(new V2(5,5))&&middle.Area<4.001,"island interior is independently fillable");
  var cross=new[]{Line(0,5,10,5),Line(5,0,5,10)};var quarter=fill.Solve(cross,new V2(2,2),0,0,10,10,0,4,no);Check(quarter!=null&&quarter.Area>24&&quarter.Area<25&&!quarter.Contains(new V2(8,2)),"crossing segments split canvas into disconnected faces");
  var gap=new[]{Line(2,2,8,2),Line(8,2,8,8),Line(8,8,2,8),Line(2,8,2,2.1)};
  var open=fill.Solve(gap,new V2(4,4),0,0,10,10,0,5,no);var shut=fill.Solve(gap,new V2(4,4),0,0,10,10,.11,5,no);
  Check(open.Area>60&&shut.Area<37,"endpoint-to-segment gap repair closes only within configured tolerance");
  Check(fill.Solve(gap,new V2(4,4),0,0,10,10,.04,5,no).Area>60,"intentional gap larger than tolerance remains open");
  var onLine=fill.Solve(new[]{Line(0,5,10,5,.2)},new V2(3,5),0,0,10,10,0,6,no);Check(onLine==null,"seed inside actual brush footprint cannot leak through line");
  var dot=fill.Solve(new[]{new InkPath(new[]{new V2(5,5)},1)},new V2(2,2),0,0,10,10,0,7,no);Check(dot.Rings.Length==2&&Math.Abs(dot.Area-(100-Math.PI))<.01,"disc boundary uses brush geometry and preserves hole");
  var variable=Line(2,2,8,2,.1);variable.Radii[1]=.5;var outline=VectorGeometry.Outline(variable,.0001,true,true,true,no);double area=Math.Abs(Clipper.Area(outline))/Math.Pow(VectorGeometry.Scale,2);Check(area>3.6&&area<4.5,"variable pressure produces tapered swept footprint with round caps");
  var loop=new InkPath(new[]{new V2(2,2),new V2(8,2),new V2(8,8),new V2(2,8)},.2,true);var loopOutline=VectorGeometry.Outline(loop,.0001,true,true,true,no);var parts=VectorGeometry.Partition(loopOutline,no);
  Check(parts.Count>1&&parts.All(p=>p.Length>=3),"closed pressure loop partitions holes into native simple polygons");
  var rebuilt=Clipper.Union(new Paths64(parts.Select(VectorGeometry.Encode)),FillRule.NonZero);var xor=Clipper.Xor(loopOutline,rebuilt,FillRule.NonZero);Check(Math.Abs(Clipper.Area(xor))<1,"partition preserves exactly the original covered area");
  for(int i=0;i<40;i++)
  {double x=1+i*.1;var figure=new InkPath(new[]{new V2(1,1),new V2(8,8),new V2(1,8),new V2(8,1),new V2(x,2)},.12);var polygons=VectorGeometry.Outline(figure,.001,true,true,i%2==0,no);var simple=VectorGeometry.Partition(polygons,no);Check(Math.Abs(Clipper.Area(Clipper.Xor(polygons,new Paths64(simple.Select(VectorGeometry.Encode)),FillRule.NonZero)))<1,"self-crossing pressure topology and partition coverage "+i);}
  var ellipse=new InkPath(new[]{new V2(0,0)},1){A=2,D=.5,X=3,Y=4};var ellipseOutline=VectorGeometry.Outline(ellipse,.0001,true,true,true,no);Check(Math.Abs(Math.Abs(Clipper.Area(ellipseOutline))/Math.Pow(VectorGeometry.Scale,2)-Math.PI)<.005,"nonuniform transform keeps ellipse footprint instead of inflating both axes");
  var view=new CanvasViewport();var anchor=new V2(.3,.7);var before=view.Map(anchor);view.Scale(2,anchor);Check((view.Map(anchor)-before).Length<1e-12,"canvas zoom preserves source position under pointer");view.Pan(new V2(100,-100));Check(view.Left==0&&view.Bottom==.5,"panning clamps content view to source bounds");view.Scale(100,new V2(.5,.5));Check(view.Zoom==8,"canvas maximum zoom remains bounded");view.Reset();Check(view.Zoom==1&&view.Left==0&&view.Bottom==0,"reset only changes viewport data and requires no main-camera edits");
  var tileBoundary=new InkPath(Array.Empty<V2>(),0,true,true){GroupBoundary=new[]{new[]{new V2(2,2),new V2(5,2),new V2(5,8),new V2(2,8)},new[]{new V2(5,2),new V2(8,2),new V2(8,8),new V2(5,8)}}};var tileRegion=fill.Solve(new[]{tileBoundary},new V2(3,3),0,0,10,10,0,99,no);Check(tileRegion.Contains(new V2(7,3))&&Math.Abs(tileRegion.Area-36)<.01,"generated partition internal edges never become false fill boundaries");
  var tap=new InkPath(new[]{new V2(1,1),new V2(1,1)},.1);var tapArea=VectorGeometry.Outline(tap,.00001,false,false,false,no);Check(tapArea.Count==1&&Math.Abs(Math.Abs(Clipper.Area(tapArea))/Math.Pow(VectorGeometry.Scale,2)-Math.PI*.01)<.0001,"stationary pressure tap keeps a disk even when line-end rounding is disabled");
  var cancelled=new CancellationTokenSource();cancelled.Cancel();bool rejected=false;try{VectorGeometry.Outline(loop,.001,true,true,true,cancelled.Token);}catch(OperationCanceledException){rejected=true;}Check(rejected,"cancellation stops heavy stroke work before publication");
  var rng=new Random(80);var noisy=Enumerable.Range(0,100).Select(i=>new V2(i*.01,Math.Sin(i*.08)+(rng.NextDouble()-.5)*.1)).ToArray();var smooth=StrokeFilter.Apply(noisy,.8,10);
  double Noise(V2[] p)=>Enumerable.Range(1,p.Length-2).Sum(i=>Math.Pow(p[i-1].Y-2*p[i].Y+p[i+1].Y,2));Console.WriteLine("jitter ratio="+(Noise(smooth)/Noise(noisy))+" moved="+smooth.Zip(noisy,(a,b)=>(a-b).Length).Count(x=>x>1e-8));Check(Noise(smooth)<Noise(noisy)*.8,"local window lowers high-frequency jitter");Check(smooth[0].X==noisy[0].X&&smooth.Last().Y==noisy.Last().Y,"filter preserves exact first and released last point");
  var corner=Enumerable.Range(0,20).Select(i=>new V2(i*.02,0)).Concat(Enumerable.Range(1,20).Select(i=>new V2(.38,i*.02))).ToArray();var filtered=StrokeFilter.Apply(corner,1,10);Check(filtered[19].X==.38&&filtered[19].Y==0,"deliberate ninety-degree corner remains pinned");
  var clock=Stopwatch.StartNew();var longStroke=new InkPath(Enumerable.Range(0,2000).Select(i=>new V2(i*.005,Math.Sin(i*.01))).ToArray(),.05);var longResult=VectorGeometry.Outline(longStroke,.001,true,true,true,no);double strokeMs=clock.Elapsed.TotalMilliseconds;
  var longParts=VectorGeometry.Partition(longResult,no);Check(longParts.All(p=>p.Length<=256),"large geometry partitions bound each native mesh to 256 vertices");
  File.WriteAllText(System.IO.Path.Combine(output,"preview-data.json"),System.Text.Json.JsonSerializer.Serialize(new{rings=region.Rings,loop=loop.Points,parts},new System.Text.Json.JsonSerializerOptions{IncludeFields=true}));
  string Path(V2[] p)=>string.Join(" ",p.Select(v=>$"{20+v.X*260:0.###},{200-v.Y*90:0.###}"));
  File.WriteAllText(System.IO.Path.Combine(output,"smoothing.svg"),$"<svg xmlns='http://www.w3.org/2000/svg' width='500' height='350' viewBox='0 0 500 350'><rect width='500' height='350' fill='white'/><polyline points='{Path(noisy)}' fill='none' stroke='#ef8888' stroke-width='1'/><polyline points='{Path(smooth)}' fill='none' stroke='#526dc6' stroke-width='2'/><text x='20' y='320'>raw input / filtered input (same fixture)</text></svg>");
  File.WriteAllText(System.IO.Path.Combine(output,"report.json"),System.Text.Json.JsonSerializer.Serialize(new{ok=true,checks=passed.Count,passed,long_stroke_ms=strokeMs,long_stroke_points=2000,loop_native_polygons=parts.Count,game_loaded=false,gui_opened=false,reference_executed=false},new System.Text.Json.JsonSerializerOptions{WriteIndented=true}));Console.WriteLine(passed.Count+" kernel checks passed; 2000-point topology "+strokeMs.ToString("0.0")+"ms; loop parts "+parts.Count);
 }
}
