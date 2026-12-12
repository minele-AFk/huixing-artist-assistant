using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
using Huixing.Artist;
using Huixing.Kernel;
using UnityEngine;
using Clipper2Lib;
using Newtonsoft.Json;
partial class Program
{
 static double Area(Paths64 rings)=>Math.Abs(rings.Sum(Clipper.Area));
 static void MousePathRegression(string output)
 {
  var saved=P.Settings;var oldModule=GameAccess.Module;var reports=new List<object>();
  var cases=new Dictionary<string,Vector2[]>{
   ["curve"]=Enumerable.Range(0,100).Select(i=>new Vector2(10+i*.12f,20+(float)Math.Sin(i*.08)*2)).ToArray(),
   ["hairpin"]=new[]{new Vector2(10,20),new Vector2(13,20),new Vector2(15,20),new Vector2(15,23),new Vector2(13,23),new Vector2(10,23),new Vector2(10,20)},
   ["loop"]=Enumerable.Range(0,145).Select(i=>new Vector2(15+3*(float)Math.Sin(i*Math.PI/72),20+2*(float)Math.Sin(i*Math.PI/36))).ToArray(),
   ["zigzag"]=Enumerable.Range(0,65).Select(i=>new Vector2(10+i*.15f,20+(i%2==0?0:.4f))).ToArray(),
  };
  foreach(var mode in new[]{"经典","自动笔锋"})
  foreach(var fixture in cases)
  {
   var module=new SketchbookDrawModule();module.LineParent.position=new Vector3(73,-27);module.LineParent.rect=new Rect(0,0,57,31);
   module.Pointer=fixture.Value[0];P.Settings=new Settings{MousePressure=true,MousePressureMode=mode,Pressure=false,Stabilize=true,Smoothing=.95f,CloseEndGap=true,MousePressureCloseEndGap=false};
   Time.realtimeSinceStartup+=1;var line=Begin(module);var frozen=new List<float>();bool liveVariation=false;
   for(int i=0;i<fixture.Value.Length;i++)
   {
    Time.realtimeSinceStartup+=i<fixture.Value.Length/2?.024f:.007f;
    AddPoint(module,line,fixture.Value[i]);
    var live=line.GetRawPoints();
    Check(live.Length==i+1&&Same(live[0],fixture.Value[0])&&Same(live[i],fixture.Value[i])&&
      live.Zip(fixture.Value,(a,b)=>Math.Abs(a.x-b.x)+Math.Abs(a.y-b.y)<1.55).All(v=>v),
      fixture.Key+": live correction preserves both anchors, sample count and bounded movement");
    if(mode=="经典")Check(line.PolylineRenderer.points.Take(frozen.Count).Select(p=>p.thickness).SequenceEqual(frozen),fixture.Key+": later samples never change widths already rendered");
    frozen=line.PolylineRenderer.points.Select(p=>p.thickness).ToList();
    liveVariation|=frozen.Distinct().Count()>2;
   }
   Check(liveVariation,fixture.Key+": width variation exists while still drawing before any Finish call");
   var accepted=line.PolylineRenderer.points.Select(p=>new V2(p.point.x,p.point.y)).ToArray();
   var radii=frozen.Select(p=>line.PolylineRenderer.Thickness*.5*p).ToArray();
   var expected=VectorGeometry.Outline(new InkPath(accepted,0){Radii=radii},.0001,
     P.Settings.MousePressureRoundStart,P.Settings.MousePressureRoundEnd,
     !P.Settings.MousePressureSharpCorners,CancellationToken.None);
   // A native distance check can reject a sampled pointer update. It must not
   // leave a hidden, second path to be substituted at release.
   var rejected=new Vector2(fixture.Value.Last().x+.001f,fixture.Value.Last().y+.001f);
   DrawingHooks.Point(module,ref rejected);DrawingHooks.PointAdded(module);StrokeSmoothing.Added(module);
   Check(!DrawingHooks.Finish(module,false)&&P.Work.Busy,fixture.Key+": releasing queues persistence of the visible stroke");
   Check(line.GetRawPoints().Zip(accepted,(a,b)=>Math.Abs(a.x-b.X)+Math.Abs(a.y-b.Y)<1e-8).All(v=>v)&&line.PolylineRenderer.points.Select(p=>p.thickness).SequenceEqual(frozen),fixture.Key+": release leaves preview vertices and every width unchanged");
   DrainGeometry();
   var published=module.Owned.Where(e=>e.Info!=null).ToArray();
   Check(published.Length>0&&published.All(e=>e.Info.IsNormalized),fixture.Key+": live world geometry avoids the native legacy fitting import");
   var actual=Clipper.Union(new Paths64(published.Select(e=>VectorGeometry.Encode(e.GetRawPoints().Select(p=>new V2(p.x,p.y))))),FillRule.NonZero);
   double error=Area(Clipper.Xor(expected,actual,FillRule.NonZero))/Math.Max(Area(expected),1e-10);
   Check(error<.002,fixture.Key+": final native-imported geometry matches pre-release visible geometry within float precision");
   var region=new Region{Rings=actual.Select(VectorGeometry.Decode).ToArray()};
   Check(accepted.All(region.Contains),fixture.Key+": final stroke covers the entire accepted centerline including bends and crossings");
   var before=VectorGeometry.Partition(expected,CancellationToken.None).ToArray();
   var legacy=before.SelectMany(r=>r).Select(p=>new Vector2((float)p.X,(float)p.Y)).ToArray();
   var legacyInfo=new LineInformation{Points=legacy.Select(p=>new SerializableV2(p.x,p.y)).ToArray(),IsNormalized=false};
   var legacyMoved=DrawHelpers.ImportPoints(legacyInfo,module.LineParent,module);
   double legacyError=legacy.Zip(legacyMoved,(a,b)=>Math.Sqrt(Math.Pow(a.x-b.x,2)+Math.Pow(a.y-b.y,2))).Max();
   Check(legacyError>1,fixture.Key+": realistic legacy-import fixture exposes the previous scale/origin displacement");
   if(mode=="经典")reports.Add(new{name=fixture.Key,relative_final_area_error=error,legacy_max_coordinate_error=legacyError,
     accepted=accepted.Select((p,i)=>new{x=p.X,y=p.Y,width=frozen[i]}).ToArray(),
     preview=before,final=actual.Select(VectorGeometry.Decode).ToArray(),live_width_change_before_release=liveVariation});
   DrawingHooks.Reset();
  }
  P.Settings=saved;GameAccess.Module=oldModule;
  File.WriteAllText(Path.Combine(output,"mouse-path.json"),JsonConvert.SerializeObject(new{ok=true,game_or_gui_executed=false,native_import="mathematical substitute checked against game metadata",cases=reports},Formatting.Indented));
 }
}
