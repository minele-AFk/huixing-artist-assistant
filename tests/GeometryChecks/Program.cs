using System;
using System.IO;
using System.Numerics;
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
 // Geometry coverage alone cannot detect a renderer abandoning a nearly
 // collinear polygon. Exercise ear clipping with float coordinates and the
 // same angular tolerances as the drawing surface, without loading Unity.
 static bool CanTriangulate(V2[] ring)
 {
  var points=ring.Select(p=>new Vector2((float)p.X,(float)p.Y)).ToList();
  float side=Region.SignedArea(ring)>0 ? 1 : -1;
  static float Turn(Vector2 a,Vector2 b,Vector2 c)
  {
   var v=Vector2.Normalize(b-a);var w=Vector2.Normalize(c-a);
   return v.X*w.Y-v.Y*w.X;
  }
  var convex=new bool[points.Count];
  while(points.Count>3)
  {
   int n=points.Count;
   for(int i=0;i<n;i++)
    convex[i]=side*Turn(points[i],points[(i+1)%n],points[(i+n-1)%n])>.001f;
   int ear=-1;
   for(int i=0;i<n;i++)
   {
    if(!convex[i])continue;
    int next=(i+1)%n,prev=(i+n-1)%n;
    var a=points[next];var b=points[i];var c=points[prev];
    bool clear=true;
    for(int j=0;j<n;j++)
    {
     if(convex[j]||j==next||j==prev||j==i)continue;
     var p=points[j];bool sign=Turn(a,b,p)<0;
     if(sign==(Turn(b,c,p)<0)&&sign==(Turn(c,a,p)<side*.0001f)){clear=false;break;}
    }
    if(clear){ear=i;break;}
   }
   if(ear<0)return false;
   points.RemoveAt(ear);
  }
  return points.Count==3;
 }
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
  var capFixture=new InkPath(new[]{new V2(2,2),new V2(8,2)},.2);var roundCaps=VectorGeometry.Outline(capFixture,.0001,true,true,false,no);var flatCaps=VectorGeometry.Outline(capFixture,.0001,false,false,false,no);var startOnly=VectorGeometry.Outline(capFixture,.0001,true,false,false,no);var endOnly=VectorGeometry.Outline(capFixture,.0001,false,true,false,no);
  double capArea(Paths64 p)=>Math.Abs(Clipper.Area(p))/Math.Pow(VectorGeometry.Scale,2);
  Check(capArea(roundCaps)>capArea(flatCaps)+.1&&capArea(startOnly)>capArea(flatCaps)+.02&&capArea(endOnly)>capArea(flatCaps)+.02,"mouse start and end cap settings independently change final ink");
  var cornerFixture=new InkPath(new[]{new V2(2,2),new V2(5,2),new V2(5,5)},.2);var roundedCorner=VectorGeometry.Outline(cornerFixture,.0001,false,false,true,no);var sharpCorner=VectorGeometry.Outline(cornerFixture,.0001,false,false,false,no);
  Check(Math.Abs(capArea(sharpCorner)-capArea(roundedCorner))>.005&&Math.Abs(Clipper.Area(Clipper.Xor(sharpCorner,roundedCorner,FillRule.NonZero)))>1,"mouse preserve-corner setting changes a join from rounded to mitered");
  var loop=new InkPath(new[]{new V2(2,2),new V2(8,2),new V2(8,8),new V2(2,8)},.2,true);var loopOutline=VectorGeometry.Outline(loop,.0001,true,true,true,no);var parts=VectorGeometry.Partition(loopOutline,no);
  Check(parts.Count>1&&parts.All(p=>p.Length>=3),"closed pressure loop partitions holes into native simple polygons");
  var rebuilt=Clipper.Union(new Paths64(parts.Select(VectorGeometry.Encode)),FillRule.NonZero);var xor=Clipper.Xor(loopOutline,rebuilt,FillRule.NonZero);Check(Math.Abs(Clipper.Area(xor))<1,"partition preserves exactly the original covered area");
  for(int i=0;i<40;i++)
  {double x=1+i*.1;var figure=new InkPath(new[]{new V2(1,1),new V2(8,8),new V2(1,8),new V2(8,1),new V2(x,2)},.12);var polygons=VectorGeometry.Outline(figure,.001,true,true,i%2==0,no);var simple=VectorGeometry.Partition(polygons,no);Check(Math.Abs(Clipper.Area(Clipper.Xor(polygons,new Paths64(simple.Select(VectorGeometry.Encode)),FillRule.NonZero)))<1,"self-crossing pressure topology and partition coverage "+i);}
  var ellipse=new InkPath(new[]{new V2(0,0)},1){A=2,D=.5,X=3,Y=4};var ellipseOutline=VectorGeometry.Outline(ellipse,.0001,true,true,true,no);Check(Math.Abs(Math.Abs(Clipper.Area(ellipseOutline))/Math.Pow(VectorGeometry.Scale,2)-Math.PI)<.005,"nonuniform transform keeps ellipse footprint instead of inflating both axes");
  var view=new CanvasViewport();var anchor=new V2(.3,.7);var before=view.Map(anchor);view.Scale(2,anchor);Check((view.Map(anchor)-before).Length<1e-12,"canvas zoom preserves source position under pointer");view.Pan(new V2(100,-100));Check(view.Left==0&&view.Bottom==.5,"panning clamps content view to source bounds");view.Scale(100,new V2(.5,.5));Check(view.Zoom==8,"canvas maximum zoom remains bounded");view.Reset();Check(view.Zoom==1&&view.Left==0&&view.Bottom==0,"reset only changes viewport data and requires no main-camera edits");
  var tileBoundary=new InkPath(Array.Empty<V2>(),0,true,true){GroupBoundary=new[]{new[]{new V2(2,2),new V2(5,2),new V2(5,8),new V2(2,8)},new[]{new V2(5,2),new V2(8,2),new V2(8,8),new V2(5,8)}}};var tileRegion=fill.Solve(new[]{tileBoundary},new V2(3,3),0,0,10,10,0,99,no);Check(tileRegion.Contains(new V2(7,3))&&Math.Abs(tileRegion.Area-36)<.01,"generated partition internal edges never become false fill boundaries");
  var closedTile=fill.Solve(new[]{tileBoundary},new V2(3,3),0,0,10,10,.19,100,no);
  Check(closedTile!=null&&closedTile.Contains(new V2(7,3))&&!closedTile.Contains(new V2(1,1)),"subpixel gap closing retains thin grouped boundaries without introducing internal seams");
  var closedIslands=fill.Solve(source,new V2(3,3),0,0,10,10,.195,101,no);
  Check(closedIslands!=null&&closedIslands.Rings.Length==2&&!closedIslands.Contains(new V2(5,5)),"faster closed-contour offsets preserve an enclosed island");
  var narrow=fill.Solve(new[]{Ring(2,2,2.04,8)},new V2(2.02,4),0,0,10,10,.195,102,no);
  Check(narrow!=null&&narrow.Contains(new V2(2.02,4))&&narrow.Area<.25&&fill.EffectiveGap<.05,"large gap tolerance cannot silently erase a narrow hair compartment");
  var thinWall=fill.Solve(new[]{Line(0,5,10,5,.2)},new V2(3,5),0,0,10,10,.2,103,no);
  Check(thinWall==null&&fill.SeedBlocked,"automatic gap reduction never carves a hole through actual ink");
  var denseRegion=DenseFillMap.Solve(source,new V2(3,3),0,0,10,10,0,no,out var denseGap,out var denseBlocked);
  Check(denseRegion!=null&&denseRegion.Contains(new V2(3,3))&&!denseRegion.Contains(new V2(5,5))&&Math.Abs(denseRegion.Area-32)<.1,"bounded dense scan conversion preserves a closed region and inner island within one pixel");
  var denseNarrow=DenseFillMap.Solve(new[]{Ring(2,2,2.04,8)},new V2(2.02,4),0,0,10,10,.195,no,out denseGap,out denseBlocked);
  Check(denseNarrow!=null&&denseNarrow.Contains(new V2(2.02,4))&&denseGap<.05&&!denseBlocked,"dense gap closing recovers a narrow white hair cell instead of silently erasing it");
  var denseInk=DenseFillMap.Solve(new[]{Line(0,5,10,5,.2)},new V2(3,5),0,0,10,10,.2,no,out denseGap,out denseBlocked);
  Check(denseInk==null&&denseBlocked,"dense fallback rejects actual ink rather than filling through a visible line");
  var denseOutside=DenseFillMap.Solve(new[]{square},new V2(1,1),0,0,10,10,0,no,out denseGap,out denseBlocked);
  Check(denseOutside.Contains(new V2(.1,.1))&&!denseOutside.Contains(new V2(5,5)),"dense background flood respects canvas edges and the enclosed line art");
  var pointy=new InkPath(new[]{new V2(4.7,4.7),new V2(5.1,4.7),new V2(5.5,5.55),new V2(4.7,5.0)},.00001,true,true);
  var seedTip=new V2(4.9,4.9);var tip=new V2(5.47,5.51);
  var vectorTip=fill.Solve(new[]{pointy},seedTip,0,0,10,10,.1968316,104,no);
  var denseTip=DenseFillMap.Solve(new[]{pointy},seedTip,0,0,10,10,.1968316,no,out _,out _);
  Check(vectorTip.Contains(tip)&&denseTip.Contains(tip),"large closure tolerance keeps a connected acute tip in vector and dense cells");
  var gapDense=DenseFillMap.Solve(gap,new V2(4,4),0,0,10,10,.11,no,out _,out _);
  Check(gapDense.Contains(new V2(2.03,2.03))&&!gapDense.Contains(new V2(1,1)),"restoring tips cannot breach a repaired opening into the background");
  var fillOpaque=VectorGeometry.FillParts(region,0,0,10,10,true,no);
  var painted=new Region{Rings=Clipper.Union(new Paths64(fillOpaque.Select(VectorGeometry.Encode)),FillRule.NonZero).Select(VectorGeometry.Decode).ToArray()};
  Check(painted.Contains(new V2(1.999,3))&&!painted.Contains(new V2(5,5))&&fillOpaque.All(r=>r.Length<=256),"opaque fill shares an edge strip with ink but preserves islands");
  Check(Math.Abs(VectorGeometry.FillParts(region,0,0,10,10,false,no).Sum(r=>Math.Abs(Region.SignedArea(r)))-region.Area)<.00001,"transparent fill has no double-painted seams");
  Check(VectorGeometry.FillParts(denseOutside,0,0,10,10,true,no).SelectMany(r=>r).All(v=>v.X>=0&&v.X<=10&&v.Y>=0&&v.Y<=10),"edge overscan stops at canvas limits");
  var openWithGroup=fill.Solve(new[]{tileBoundary,Line(0,1,10,1)},new V2(3,3),0,0,10,10,.05,105,no);
  Check(openWithGroup!=null&&openWithGroup.Contains(new V2(7,3)),"mixed grouped pressure meshes and free strokes can be filled together");
  foreach(bool round in new[]{true,false})
  {
    // Long shallow diagonals with width changes and closely spaced points.
    var center=Enumerable.Range(0,480).Select(i=>new V2(2+i*.022,1+i*.012+.003*Math.Sin(i*.32))).ToArray();
    var stroke=new InkPath(center,0){Radii=Enumerable.Range(0,480).Select(i=>.004+.031*Math.Pow(Math.Sin(i*.045),2)).ToArray()};
    var tiles=VectorGeometry.StrokeParts(stroke,16,true,true,round,no);
    var rendered=new Region{Rings=Clipper.Union(new Paths64(tiles.Select(p=>VectorGeometry.Encode(p.Select(q=>new V2((float)q.X,(float)q.Y))))),FillRule.NonZero).Select(VectorGeometry.Decode).ToArray()};
    Check(tiles.All(p=>p.Length>=3&&p.Length<=256)&&tiles.Count>1,"bounded variable-width diagonal meshes, round="+round);
    Check(Enumerable.Range(1,center.Length-1).All(i=>Enumerable.Range(0,9).All(j=>rendered.Contains(center[i-1]+(center[i]-center[i-1])*(j/8d)))),"continuous ink through every diagonal joint after float conversion, round="+round);
  }
  for(int phase=0;phase<12;phase++)
  {
    var samples=Enumerable.Range(0,480).Select(t=>new V2(.81+t*.028,1.9+t*.012+.008*Math.Sin(.12*t+phase)+.095*Math.Sin(.008*t+phase))).ToArray();
    var ink=new InkPath(samples,0){Radii=Enumerable.Range(0,samples.Length).Select(j=>.002+.033*(1+Math.Sin(j*.019+phase))*.5).ToArray()};
    Check(VectorGeometry.StrokeParts(ink,16,true,true,true,no).All(CanTriangulate),"thin pressure stroke renders without stalled ears, phase "+phase);
  }
  var tap=new InkPath(new[]{new V2(1,1),new V2(1,1)},.1);var tapArea=VectorGeometry.Outline(tap,.00001,false,false,false,no);Check(tapArea.Count==1&&Math.Abs(Math.Abs(Clipper.Area(tapArea))/Math.Pow(VectorGeometry.Scale,2)-Math.PI*.01)<.0001,"stationary pressure tap keeps a disk even when line-end rounding is disabled");
  var cancelled=new CancellationTokenSource();cancelled.Cancel();bool rejected=false;try{VectorGeometry.Outline(loop,.001,true,true,true,cancelled.Token);}catch(OperationCanceledException){rejected=true;}Check(rejected,"cancellation stops heavy stroke work before publication");
  var rng=new Random(80);var noisy=Enumerable.Range(0,100).Select(i=>new V2(i*.01,Math.Sin(i*.08)+(rng.NextDouble()-.5)*.1)).ToArray();var smooth=StrokeFilter.Apply(noisy,.8,10);
  double Noise(V2[] p)=>p.Sum(q=>Math.Pow((q.Y-Math.Sin(q.X*8))/Math.Sqrt(1+Math.Pow(8*Math.Cos(q.X*8),2)),2));Console.WriteLine("normal jitter ratio="+(Noise(smooth)/Noise(noisy))+" moved="+smooth.Zip(noisy,(a,b)=>(a-b).Length).Count(x=>x>1e-8));Check(Noise(smooth)<Noise(noisy)*.8,"local window lowers normal jitter against the known intended curve");Check(smooth[0].X==noisy[0].X&&smooth.Last().Y==noisy.Last().Y,"filter preserves exact first and released last point");
  var corner=Enumerable.Range(0,20).Select(i=>new V2(i*.02,0)).Concat(Enumerable.Range(1,20).Select(i=>new V2(.38,i*.02))).ToArray();var filtered=StrokeFilter.Apply(corner,1,10);Check(filtered[19].X==.38&&filtered[19].Y==0,"deliberate ninety-degree corner remains pinned");
  var shallow=Enumerable.Range(0,101).Select(i=>new V2(i*.01,.02*Math.Sin(i*Math.PI/100))).ToArray();var shallowSmooth=StrokeFilter.Apply(shallow,1,10);
  Check(shallowSmooth.Max(p=>p.Y)>.019&&shallowSmooth.Max(p=>p.Y)<.021,"a deliberate shallow arc retains its bulge at maximum correction");
  var window=new StrokeFilter();for(int i=0;i<30;i++)window.Append(new V2(i*.004,i%2==0?.003:-.003));
  var beforePoint=new V2(20*.004,.003);var after=window.Position(20,1,10);
  Check(Math.Abs(after.X-beforePoint.X)<1e-12&&Math.Abs(after.Y)<.003,"normal-only correction removes jitter without collapsing short segment spacing");
  var offsetArc=shallow.Select(p=>p+new V2(10000,10000)).ToArray();var offsetSmooth=StrokeFilter.Apply(offsetArc,1,10);
  Check(offsetSmooth.Zip(shallowSmooth,(a,b)=>(a-new V2(10000,10000)-b).Length).Max()<1e-8,"relative fitting remains stable on translated drawing surfaces");
  var opaqueParts=VectorGeometry.PressureParts(new Paths64(region.Rings.Select(VectorGeometry.Encode)),.0025,no);
  var opaquePaths=new Paths64(opaqueParts.Select(VectorGeometry.Encode));var exactPaths=new Paths64(region.Rings.Select(VectorGeometry.Encode));
  Check(Math.Abs(Clipper.Area(Clipper.Xor(opaquePaths,exactPaths,FillRule.NonZero)))/Math.Pow(VectorGeometry.Scale,2)<.00001,"pressure seam overlap preserves the exact exterior and enclosed hole");
  Check(opaqueParts.All(p=>p.Length<=256)&&opaqueParts.Sum(p=>Math.Abs(Region.SignedArea(p)))>region.Area+.001,"opaque native parts share an interior antialiasing strip with bounded meshes");
  var transparentParts=VectorGeometry.PressureParts(exactPaths,0,no);
  Check(Math.Abs(transparentParts.Sum(p=>Math.Abs(Region.SignedArea(p)))-region.Area)<.00001,"transparent strokes retain exact nonoverlapping partitions without darker seams");
  var clock=Stopwatch.StartNew();var longStroke=new InkPath(Enumerable.Range(0,2000).Select(i=>new V2(i*.005,Math.Sin(i*.01))).ToArray(),.05);var longResult=VectorGeometry.Outline(longStroke,.001,true,true,true,no);double strokeMs=clock.Elapsed.TotalMilliseconds;
  var longParts=VectorGeometry.Partition(longResult,no);Check(longParts.All(p=>p.Length<=256),"large geometry partitions bound each native mesh to 256 vertices");
  File.WriteAllText(System.IO.Path.Combine(output,"preview-data.json"),System.Text.Json.JsonSerializer.Serialize(new{rings=region.Rings,loop=loop.Points,parts},new System.Text.Json.JsonSerializerOptions{IncludeFields=true}));
  string Path(V2[] p)=>string.Join(" ",p.Select(v=>$"{20+v.X*260:0.###},{200-v.Y*90:0.###}"));
  File.WriteAllText(System.IO.Path.Combine(output,"smoothing.svg"),$"<svg xmlns='http://www.w3.org/2000/svg' width='500' height='350' viewBox='0 0 500 350'><rect width='500' height='350' fill='white'/><polyline points='{Path(noisy)}' fill='none' stroke='#ef8888' stroke-width='1'/><polyline points='{Path(smooth)}' fill='none' stroke='#526dc6' stroke-width='2'/><text x='20' y='320'>raw input / filtered input (same fixture)</text></svg>");
  File.WriteAllText(System.IO.Path.Combine(output,"report.json"),System.Text.Json.JsonSerializer.Serialize(new{ok=true,checks=passed.Count,passed,long_stroke_ms=strokeMs,long_stroke_points=2000,loop_native_polygons=parts.Count,game_loaded=false,gui_opened=false,reference_executed=false},new System.Text.Json.JsonSerializerOptions{WriteIndented=true}));Console.WriteLine(passed.Count+" kernel checks passed; 2000-point topology "+strokeMs.ToString("0.0")+"ms; loop parts "+parts.Count);
 }
}
