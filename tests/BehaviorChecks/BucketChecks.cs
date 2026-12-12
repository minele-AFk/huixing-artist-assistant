using System;
using System.Linq;
using UnityEngine;
using Huixing.Artist;
partial class Program
{
 static void VerifyBucketInput()
 {
  var previous=ArtistPlugin.Instance;var oldModule=GameAccess.Module;
  try
  {
   foreach(int layer in new[]{0,1})
   {
    ArtistPlugin.Instance=new ArtistPlugin();var m=new SketchbookDrawModule();GameAccess.Module=m;GameAccess.Ready=true;
    P.Settings.Fill=true;m.ActiveDrawTool=DrawModule.DrawTool.Fill;m.SelectedLayer=layer;
    m.CurrentColor=new Color(.8f,.2f,.4f);m.Pointer=new Vector2(25,25);DrawInput.PrimaryDown=true;Time.frameCount++;
    // Exact production CheckSpecialDrawTools prefix is exercised before the
    // native AnyActive branch. A stale native hover must never swallow a tap.
    bool nativeAllowed=HookMethods.TestNative(m),nativeAnyActive=true;
    if(nativeAllowed&&!nativeAnyActive)m.Fills++;
    Check(!nativeAllowed&&P.Work.FillPending&&P.Status.Contains("填色"),"bucket click starts a visible fill task despite a stale native shape hover, layer "+layer);
    BucketInput.Tick();Check(!HookMethods.TestNative(m),"native callback, frame tick and hover callback cannot duplicate one fill click");
    Time.frameCount++;BucketInput.Tick();Check(P.Status.Contains("稍候"),"another click during pending fill gets feedback instead of silently disappearing");
    DrainGeometry();Check(m.Fills==0&&m.Owned.Count>0&&m.Owned.All(e=>e.Layer==layer),"one click paints through native polygons on exactly the selected layer");
    int undo=m.UndoSystem.Events.Count;Check(undo==1,"bucket output has one grouped undo event");
    P.Work.Dispose();
   }
   ArtistPlugin.Instance=new ArtistPlugin();var targetModule=new SketchbookDrawModule();GameAccess.Module=targetModule;
   P.Settings.Fill=true;targetModule.ActiveDrawTool=DrawModule.DrawTool.Fill;targetModule.Pointer=new Vector2(25,25);
   DrawInput.PrimaryDown=true;GameAccess.VisibleLayers[targetModule.SelectedLayer]=false;Time.frameCount++;BucketInput.Tick();
   Check(!P.Work.Busy&&P.Status.Contains("隐藏"),"hidden selected layer explains why the bucket cannot paint in diagnostics without an overlay");GameAccess.VisibleLayers[targetModule.SelectedLayer]=true;
   for(int gate=0;gate<6;gate++)
   {
    Application.isFocused=gate!=0;P.Recording=gate==1?"picker":null;GameAccess.Typing=gate==2;P.OverUi=gate==3;GamePause.Paused=gate==4;
    DrawInput.PrimaryDown=gate!=5;Time.frameCount++;BucketInput.Tick();Check(!P.Work.Busy,"bucket cannot bypass focus, UI, typing, pause or click gate "+gate);
   }
   Application.isFocused=true;P.Recording=null;GameAccess.Typing=P.OverUi=GamePause.Paused=false;DrawInput.PrimaryDown=true;
   var ink=new DrawableElement{Layer=targetModule.SelectedLayer,RGBColor=new Color(0,0,0)};targetModule.Owned.Add(ink);P.BucketTarget=ink;
   targetModule.CurrentColor=new Color(.1f,.8f,.5f);Time.frameCount++;BucketInput.Tick();
   Check(!P.Work.Busy&&ink.RGBColor==targetModule.CurrentColor&&ink.LineFillable.Refreshes==1&&targetModule.UndoSystem.Events.Count==1,"actual ink hit recolors once and refreshes native hover color instead of creating a fill");
   BucketInput.Tick();Check(targetModule.UndoSystem.Events.Count==1,"recolor callback order cannot produce duplicate undo entries");
   Time.frameCount++;BucketInput.Tick();Check(P.Status.Contains("已经是"),"same-color ink click explains the no-op");
   P.Settings.Fill=false;Check(!BucketInput.Handle(targetModule,targetModule.Pointer),"disabled enhancement preserves the original bucket route");
  }
  finally
  {
   P.Work.Dispose();ArtistPlugin.Instance=previous;GameAccess.Module=oldModule;DrawInput.PrimaryDown=false;GameAccess.Ready=true;
   Application.isFocused=true;GameAccess.Typing=GamePause.Paused=false;
  }
 }
}
