using System;
using System.IO;
using System.Linq;
using System.Threading;
using Huixing.Kernel;
using System.Collections.Generic;
using Huixing.Artist;
using UnityEngine;
using UnityEngine.InputSystem;
partial class Program
{
 static List<string> checks=new List<string>();static ArtistPlugin P=>ArtistPlugin.Instance;
 static void Check(bool v,string s){if(!v)throw new Exception(s);checks.Add(s);}
 static bool Same(Vector2 a,Vector2 b)=>Math.Abs(a.x-b.x)<.0001&&Math.Abs(a.y-b.y)<.0001;
 static DrawableLine Begin(DrawModule m,bool straight=false,bool pen=false)
 {GameAccess.Module=m;GameAccess.ShiftHeld=straight;Pen.current=pen?new Pen():null;var line=new DrawableLine();m.LineInProgress=line;m.Owned.Add(line);DrawingHooks.Begin(m);return line;}
 static void DrainGeometry(){var clock=System.Diagnostics.Stopwatch.StartNew();while(P.Work.Busy){P.Work.Tick();if(clock.ElapsedMilliseconds>15000)throw new Exception("Geometry work did not drain: "+P.Status);Thread.Sleep(1);}}
 static void DrainCapture(){var clock=System.Diagnostics.Stopwatch.StartNew();while(P.Captures.Replaying){P.Captures.TickReplay();if(clock.ElapsedMilliseconds>10000)throw new Exception("Capture did not drain");Thread.Sleep(1);}}
 static void AddPoint(DrawModule m,DrawableLine line,Vector2 p){if(DrawingHooks.Point(m,ref p))line.PolylineRenderer.points.Add(new Shapes.PolylinePoint{point=p,thickness=1});DrawingHooks.PointAdded(m);StrokeSmoothing.Added(m);}
 static void VerifyLayerRecovery()
 {
  var previous=ArtistPlugin.Instance;
  var module=new SketchbookDrawModule();
  ArtistPlugin.Instance=new ArtistPlugin();
  try
  {
   var ink=Begin(module,false,true);
   var points=new[]{new Sample(12,20),new Sample(15,22),new Sample(18,20)};
   P.Work.Pressure(module,ink,points,.1);
   Check(P.Work.Busy&&GameAccess.CanChangeLayer,"Queued pressure without a live stroke permits selecting a layer");
   GameAccess.SelectLayer(0);
   Check(module.SelectedLayer==0&&ink.Layer==1,"Selection changes while queued ink keeps its original layer");
   Check(GameAccess.LayerWaitReason(clear:true)!="","Clearing is blocked while queued ink could repopulate the layer");
   var next=Begin(module,false,false);next.PolylineRenderer.points.Add(new Shapes.PolylinePoint{point=new Vector2(13,21),thickness=1});
   DrawInput.Held=true;
   for(int n=0;n<10;n++){P.Work.Tick();Thread.Sleep(1);}
   Check(!GameAccess.CanChangeLayer&&module.LineInProgress==next&&module.FinishCalls==0,"Pending geometry preserves a still-held native brush");
   DrawInput.Held=false;
   DrainGeometry();
   Check(module.LineInProgress==null&&module.FinishCalls==1&&module.HasHandledPointerUpEvent&&GameAccess.CanChangeLayer,
       "Missing native pointer-up is settled once and releases the geometry and layer locks");
   Check(module.Owned.Where(e=>e.Info!=null).All(e=>e.Info.Layer==1)&&module.SelectedLayer==0,
       "Recovered queue publishes its original layer and restores the new selection");
   P.Settings.Fill=true;
   Check(P.Work.Fill(module,new Vector2(25,25))&&P.Work.BlocksDrawing,"Fill blocks new drawing during an edit");
   Check(HookMethods.TestPrepareScope()&&!HookMethods.TestDrawScope(),"Native release and Undo preparation stays available while new brush sampling is blocked");
   Check(!GameAccess.CanChangeLayer,"A pending fill keeps its layer boundaries stable");
   Check(P.Work.UndoPending()&&GameAccess.CanChangeLayer,"Undo releases the fill and the layer guard");
   var lastInk=Begin(module,false,true);
   P.Work.Pressure(module,lastInk,points,.1);
   var fillColor=new Color(.15f,.45f,.8f);
   GameAccess.FillAt(new Vector2(24,24),fillColor);
   Check(P.Work.FillPending,"clicking fill while a pressure stroke completes queues the request");
   DrainGeometry();
   Check(module.Owned.Any(e=>e.Info!=null&&e.Info.DrawElementType==3&&e.Info.Color==fillColor.ToHex()),"queued fill reaches the canvas with the original color after earlier geometry is published");
  }
  finally{DrawInput.Held=false;P.Work.Dispose();ArtistPlugin.Instance=previous;DrawingHooks.Reset();}
 }
 static void Main(string[] args)
 {
  Directory.CreateDirectory(args[0]);var m=new SketchbookDrawModule();P.Settings=new Settings{Stabilize=true,Pressure=true,IgnoreDots=true};
  var smoothLine=Begin(m);Check(StrokeSmoothing.PreservePoints(m),"corrected native freehand keeps visible point geometry on release");
  P.Settings.Stabilize=false;smoothLine=Begin(m);Check(!StrokeSmoothing.PreservePoints(m),"disabled correction preserves native simplification settings");
  P.Settings.Stabilize=true;smoothLine=Begin(m,true);Check(!StrokeSmoothing.PreservePoints(m),"intentional straight tool retains its native finish path");
  DrawingHooks.Reset();Check(!StrokeSmoothing.PreservePoints(m),"released/reset strokes do not leak a simplification override to later tools");
  var line=Begin(m,true,true);Check(!line.Pressure.enabled,"straight stroke disables native dynamic pressure");
  AddPoint(m,line,new Vector2(24,29));AddPoint(m,line,new Vector2(30,25));
  Check(line.GetRawPoints().Length==2&&line.GetRawPoints().All(p=>Math.Abs((p.x-10)*5-(p.y-20)*20)<.001f),"straight hook preserves the native sample path projected onto one line");
  Check(Same(line.GetRawPoints()[0],m.Pointer),"straight stroke starts at actual draw pointer");
  Check(DrawingHooks.Finish(m,true),"straight finish continues through native undo/sync path");
  var released=new Vector2(32,27);AddPoint(m,line,released);Check(line.GetRawPoints().Length==3&&line.GetRawPoints().All(p=>Math.Abs((p.x-10)*7-(p.y-20)*22)<.001f)&&Same(line.GetRawPoints()[2],released),"native finishing sample stays on the same line with the full sample path retained");DrawingHooks.Reset();
  P.Settings.IgnoreDots=false;line=Begin(m,false,false);var target=new Vector2(30,25);DrawingHooks.Point(m,ref target);Check(target.x==30,"window filter accepts raw pointer before adjusting a local tail");
  Check(DrawingHooks.Finish(m,true),"mouse stroke retains native completion despite pressure preference");target=new Vector2(30,25);DrawingHooks.Point(m,ref target);Check(target.x==30&&target.y==25,"smoothing preserves exact released endpoint");DrawingHooks.Reset();
  var savedSettings=P.Settings;var mouseModule=new SketchbookDrawModule();P.Settings=new Settings{Pressure=false,MousePressure=true,Stabilize=false,IgnoreDots=false};Time.realtimeSinceStartup=10;
  var mouseLine=Begin(mouseModule,false,false);Check(!mouseLine.Pressure.enabled,"opt-in mouse simulation owns the native width component");
  for(int i=1;i<=30;i++){Time.realtimeSinceStartup+=i<15?.04f:.003f;AddPoint(mouseModule,mouseLine,new Vector2(10+i*.4f,20));}
  Check(mouseLine.PolylineRenderer.points.Select(p=>p.thickness).Distinct().Count()>3,"production mouse preview has varying per-point widths");
  Check(!DrawingHooks.Finish(mouseModule,false)&&P.Work.Busy,"mouse simulation commits actual variable-width geometry through the worker");DrainGeometry();
  Check(mouseModule.Owned.Any(e=>e.Info!=null)&&mouseModule.UndoSystem.Events.Count==1,"mouse pressure output uses native synchronized shapes and one undo group");DrawingHooks.Reset();
  MousePathRegression(args[0]);
  VerifyLayerRecovery();VerifyBucketInput();VerifyNewBrushTools();
  P.Settings.MousePressureGamma=.5f;var gammaBefore=Begin(mouseModule,false,false);Time.realtimeSinceStartup+=1;AddPoint(mouseModule,gammaBefore,new Vector2(12,20));AddPoint(mouseModule,gammaBefore,new Vector2(15,20));float lowGamma=gammaBefore.PolylineRenderer.points.Last().thickness;DrawingHooks.Reset();P.Settings.MousePressureGamma=2f;var gammaAfter=Begin(mouseModule,false,false);Time.realtimeSinceStartup+=1;AddPoint(mouseModule,gammaAfter,new Vector2(12,20));AddPoint(mouseModule,gammaAfter,new Vector2(15,20));float highGamma=gammaAfter.PolylineRenderer.points.Last().thickness;Check(lowGamma>highGamma+.15,"mouse pressure gamma changes live per-vertex width without a release-time jump");DrawingHooks.Reset();P.Settings.MousePressureGamma=1;
  P.Settings.MousePressureIgnoreDots=true;var dot=Begin(mouseModule,false,false);AddPoint(mouseModule,dot,new Vector2(12,20));Check(!DrawingHooks.Finish(mouseModule,false)&&!P.Work.Busy&&!mouseModule.Owned.Contains(dot),"mouse-only ignore dots removes a stationary stroke without using pen settings");DrawingHooks.Reset();P.Settings.MousePressureIgnoreDots=false;
  P.Settings.MousePressureRoundStart=false;P.Settings.MousePressureRoundEnd=false;P.Settings.MousePressureSharpCorners=false;var shaped=Begin(mouseModule,false,false);Time.realtimeSinceStartup+=1;AddPoint(mouseModule,shaped,new Vector2(12,20));AddPoint(mouseModule,shaped,new Vector2(18,20));AddPoint(mouseModule,shaped,new Vector2(18,26));Check(!DrawingHooks.Finish(mouseModule,false)&&P.Work.Busy,"mouse cap and corner settings queue final geometry");DrainGeometry();Check(mouseModule.Owned.Any(e=>e.Info!=null),"mouse cap and corner settings still publish native geometry");DrawingHooks.Reset();P.Settings.MousePressureRoundStart=P.Settings.MousePressureRoundEnd=P.Settings.MousePressureSharpCorners=true;
  mouseLine=Begin(mouseModule,false,true);Check(DrawingHooks.Finish(mouseModule,false),"mouse-only switch does not take over a real pen when pen enhancement is off");DrawingHooks.Reset();
  P.Settings.MousePressure=false;mouseLine=Begin(mouseModule,false,false);Check(DrawingHooks.Finish(mouseModule,false)&&!P.Work.Busy,"disabling mouse pressure restores the native completion path");DrawingHooks.Reset();
  P.Settings=savedSettings;GameAccess.Module=m;
  line=Begin(m,false,true);line.RGBColor=new Color(.2f,.4f,.6f);m.CurrentColor=new Color(1,0,0);Check(!line.Pressure.enabled,"custom pressure owns only actual pen stroke");target=new Vector2(12,20);DrawingHooks.Point(m,ref target);DrawModule.BrushSize.Value=80;Check(!DrawingHooks.Finish(m,false)&&P.Work.Busy,"pen outline queues worker instead of blocking native finish");Check(m.LineInProgress==null,"queued pressure releases live-line slot for next pen stroke");DrainGeometry();var generated=m.Owned.Last(e=>e.Info!=null).Info;
  Check(generated.Color==line.RGBColor.ToHex(),"pressure completion retains original stroke color after palette changes");Check(m.Owned.Last(e=>e.Info!=null).GetRawPoints().All(p=>p.y<21&&p.y>19),"pressure worker preserves stroke-start width after global brush changes");DrawingHooks.Reset();
  P.Settings.Pressure=false;P.Settings.IgnoreDots=true;line=Begin(m);Check(DrawingHooks.Finish(m,true),"pressure child ignore-dot does not remove ordinary mouse dots when master is off");DrawingHooks.Reset();m.LineInProgress=null;
  var slider=new ScrollBrushSize();DrawModule.BrushSize.Value=80;BrushRange.Apply(slider,true);Check(slider.slider.maxValue==99&&slider.slider.minValue==1&&slider.slider.value==80,"native brush slider accepts full advertised range");int calls=slider.slider.Calls;BrushRange.Apply(slider,true);Check(calls==slider.slider.Calls,"brush range refresh does not repeatedly trigger slider events");BrushRange.Apply(slider,false);Check(slider.slider.minValue==2&&slider.slider.maxValue==35,"disabling extended brush restores original slider bounds");BrushRange.Apply(slider,true);
  P.Settings.BrushWheel=true;Mouse.current.scroll.Value=new Vector2(0,120);DrawModule.Direct=true;DrawModule.BrushSize.Value=10;Time.frameCount++;
  Check(!HookMethods.TestScroll(slider)&&DrawModule.BrushSize.Value==11&&slider.slider.value==11,"native-prefix first updates brush width and native slider");
  P.ProcessBrushWheel();HookMethods.TestScroll(new ScrollBrushSize());Check(DrawModule.BrushSize.Value==11,"same frame custom Update and multiple native components cannot double wheel");
  Time.frameCount++;P.ProcessBrushWheel();HookMethods.TestScroll(slider);Check(DrawModule.BrushSize.Value==12,"custom Update first changes width exactly once");
  Time.frameCount++;Mouse.current.scroll.Value=new Vector2(0,-120);P.ProcessBrushWheel();Check(DrawModule.BrushSize.Value==11,"negative wheel shrinks real preference");
  DrawModule.BrushSize.Value=1;Time.frameCount++;P.ProcessBrushWheel();Check(DrawModule.BrushSize.Value==1,"wheel lower clamp is one");
  DrawModule.BrushSize.Value=99;Mouse.current.scroll.Value=new Vector2(0,120);Time.frameCount++;P.ProcessBrushWheel();Check(DrawModule.BrushSize.Value==99,"wheel upper clamp is ninety-nine");
  GameAccess.SetBrush(10);
  for(int gate=0;gate<8;gate++){Time.frameCount++;P.Compatible=gate!=0;Application.isFocused=gate!=1;P.Recording=gate==2?"picker":null;GameAccess.Ready=gate!=3;P.AdapterBusy=gate==4;GameAccess.Typing=gate==5;P.OverUi=gate==6;DrawModule.Direct=gate!=7;HookMethods.TestScroll(slider);P.ProcessBrushWheel();Check(DrawModule.BrushSize.Value==10,"wheel respects input ownership gate "+gate);}
  P.Compatible=Application.isFocused=GameAccess.Ready=DrawModule.Direct=true;P.Recording=null;P.AdapterBusy=GameAccess.Typing=P.OverUi=false;
  P.Settings.Zoom=true;GameAccess.Ctrl=true;Time.frameCount++;Check(!HookMethods.TestScroll(slider)&&!P.ProcessBrushWheel()&&DrawModule.BrushSize.Value==10,"Ctrl wheel zoom cannot alter brush");GameAccess.Ctrl=false;
  P.Settings.BrushWheel=false;Check(HookMethods.TestScroll(slider)&&!P.ProcessBrushWheel(),"disabled feature preserves native wheel path");
  P.Settings.BrushWheel=true;Mouse.current.scroll.Value=new Vector2();Check(HookMethods.TestScroll(slider),"native keyboard brush shortcuts remain without wheel");
  Mouse.current.scroll.Value=new Vector2(0,float.NaN);Time.frameCount++;Check(!P.ProcessBrushWheel()&&DrawModule.BrushSize.Value==10,"invalid wheel cannot change width");Mouse.current.scroll.Value=new Vector2();
  DrawModule.Direct=false;Mouse.current.scroll.Value=new Vector2(0,120);Time.frameCount++;Check(HookMethods.TestScroll(slider)&&!P.ProcessBrushWheel()&&DrawModule.BrushSize.Value==10,"native panel receives wheel when pointer is outside the draw surface");DrawModule.Direct=true;
  GameAccess.SetBrush(47);Check(DrawModule.BrushSize.Value==47&&slider.slider.value==47,"preset and workbench brush updates synchronize the native slider");
  int notifications=slider.slider.Calls;GameAccess.SetBrush(47);Check(slider.slider.Calls==notifications,"equal brush updates do not notify the native slider again");

  P.Settings.Fill=false;m.CurrentColor=new Color(.1f,.2f,.3f);GameAccess.FillAt(new Vector2(),new Color(1,0,0));Check(m.Fills==1&&m.SetStates==0&&m.CurrentColor.r==.1f,"drag fill restores color without restoring stale erase-button/tool state");m.ThrowFill=true;try{GameAccess.FillAt(new Vector2(),new Color(1,0,0));}catch{}Check(m.CurrentColor.r==.1f,"failed fill still restores previous color");m.ThrowFill=false;
  Mouse.current.leftButton.wasReleasedThisFrame=false;P.Settings.Fill=P.Settings.DragFill=true;var swatch=new ColorDrag();Check(P.BeginColorDrag(swatch,new Color(0,1,0)),"color drag begins on current drawing");P.EndColorDrag(swatch,GameAccess.Pointer);int fills=m.Fills;P.DropTick();Check(P.Work.Busy,"late UI drag-release enters vector worker");P.DropTick();DrainGeometry();Check(m.Fills==fills,"color drop does not also invoke native raster fill");
  P.BeginColorDrag(swatch,new Color());P.EndColorDrag(swatch,GameAccess.Pointer);P.OverUi=true;P.DropTick();Check(m.Fills==fills,"dropping color over UI does not fill canvas behind it");P.OverUi=false;
  P.BeginColorDrag(swatch,new Color());P.EndColorDrag(swatch,GameAccess.Pointer);GameAccess.Module=new ChainDrawModule();P.DropTick();GameAccess.Module=m;Check(m.Fills==fills&&!P.ColorDragActive,"color drag cannot leak into a different canvas");
  var view=new CanvasView();P.Settings.Immersive=true;IngameChat.Instance=new IngameChat();GameAccess.Module=new ChainDrawModule();view.Tick(P.Settings,false);view.SetImmersive(true,P.Settings);Check(!IngameChat.Instance.gameObject.activeSelf,"immersion hides requested chat");P.Settings.Immersive=false;view.Tick(P.Settings,false);Check(IngameChat.Instance.gameObject.activeSelf&&!view.Immersed,"turning off immersion master immediately restores hidden UI");
  view.ZoomAt(2,new Vector2(0,0));Check(view.Zoom==2,"camera zoom reaches requested scale");P.Settings.Zoom=false;view.Tick(P.Settings,false);Check(view.Zoom==1&&Camera.main.orthographicSize==10,"turning off zoom master restores camera");
  P.Settings.Zoom=true;view.FullScreenWanted=true;GameAccess.Module=new LobbyDrawModule();view.Tick(P.Settings,false);Check(view.FullScreen,"full-screen intent activates only on tea canvas");GameAccess.Module=m;view.Tick(P.Settings,false);Check(!view.FullScreen,"full-screen leaves other canvas modes unchanged");
  P.Settings.Picker=P.Settings.UnlockPicker=true;m.ActiveDrawTool=DrawModule.DrawTool.Dropper;
  DrawInput.PrimaryDown=false;Check(!HookMethods.TestNative(m)&&P.NativePicks==0&&!HookMethods.TestHover(),"enhanced native dropper suppresses collider path but never picks on mere hover");
  DrawInput.PrimaryDown=true;Check(!HookMethods.TestNative(m)&&P.NativePicks==1,"enhanced native dropper actually picks on a primary click");
  for(int gate=0;gate<5;gate++){Application.isFocused=gate!=0;P.Recording=gate==1?"picker":null;GameAccess.Typing=gate==2;P.OverUi=gate==3;GamePause.Paused=gate==4;HookMethods.TestNative(m);Check(P.NativePicks==1,"dropper ignores blocked input gate "+gate);}
  Application.isFocused=true;P.Recording=null;GameAccess.Typing=P.OverUi=GamePause.Paused=false;DrawInput.PrimaryDown=false;
  P.Settings.UnlockPicker=false;Check(HookMethods.TestNative(m)&&HookMethods.TestHover(),"disabling enhanced dropper restores native input path");P.Settings.UnlockPicker=true;
  P.Settings.FreePolygon=true;var shapeInput=new ShapeCreator(m);Keyboard.current.enterKey.wasPressedThisFrame=true;
  for(int gate=0;gate<6;gate++){Application.isFocused=gate!=0;P.Recording=gate==1?"palette":null;GameAccess.Typing=gate==2;P.OverUi=gate==3;GamePause.Paused=gate==4;GameAccess.Ready=gate!=5;Check(!HookMethods.TestPolygon(shapeInput)&&shapeInput.Finishes==0&&!shapeInput.poly.meshOutOfDate,"polygon Enter and hover ignored while blocked gate "+gate);}
  Application.isFocused=GameAccess.Ready=true;P.Recording=null;GameAccess.Typing=P.OverUi=GamePause.Paused=false;
  Check(!HookMethods.TestPolygon(new ShapeCreator(new ChainDrawModule())),"old shape instance cannot consume input in the new active canvas");
  Check(!HookMethods.TestPolygon(shapeInput)&&shapeInput.Finishes==1,"polygon Enter finishes its actual active shape once");Keyboard.current.enterKey.wasPressedThisFrame=false;
  var clickShape=new ShapeCreator(m);Time.unscaledTime=1;DrawInput.PrimaryDown=true;Check(!HookMethods.TestPolygon(clickShape)&&clickShape.Adds==1,"polygon click adds one real point");Time.unscaledTime=1.1f;Check(!HookMethods.TestPolygon(clickShape)&&clickShape.Finishes==1,"polygon double-click finishes instead of adding another point");DrawInput.PrimaryDown=false;P.Settings.FreePolygon=false;


  m.Lines.Add(new LineInformation{Layer=0,Points=new[]{new SerializableV2(0,0),new SerializableV2(1,0)}});m.Lines.Add(new LineInformation{Layer=1,Points=new[]{new SerializableV2(1.02f,0),new SerializableV2(2,0)}});P.Settings.GapTolerance=.05f;P.Settings.VisibleLayerFill=false;
  Check(DrawingHooks.Boundary(m).Count==1,"selected-layer fill boundary excludes other layers while retaining gap feature");P.Settings.VisibleLayerFill=true;
  Check(DrawingHooks.Boundary(m).Count==3,"all-visible-layer fill closes a short inter-stroke gap");GameAccess.VisibleLayers[0]=false;Check(DrawingHooks.Boundary(m).Count==1,"hidden layer cannot become a fill boundary");GameAccess.VisibleLayers[0]=true;m.Lines.Clear();
  P.Captures=new SnapshotService(Path.Combine(args[0],"fixture-"+Guid.NewGuid().ToString("N")));m.Lines.Add(new LineInformation{Layer=0,SortingOrder=1000});string file=P.Captures.Capture("test");P.Captures.Replay(file);Check(m.SyncClears==0&&P.Captures.Replaying,"background snapshot preparation does not clear canvas before backup finishes");bool primary=true;Check(!HookMethods.TestPrimary(ref primary)&&!primary&&!GameAccess.Idle,"snapshot preparation blocks manual drawing and layer operations");DrainCapture();Check(m.SyncClears==1&&m.Clears==1,"snapshot replacement sends native clear after recovery snapshot is written");Check(m.Owned.Count==1&&m.SelectedLayer==1,"snapshot completes and restores selected layer after releasing replay lease");Check(m.SortOrder.Next==1001,"new stroke sorts above restored highest stroke");
  P.Captures.Replay(file);m.SpecialMode=GameSpecialMode.Weight;P.Captures.TickReplay();Check(!P.Captures.Replaying&&m.SyncClears==1,"mode change during background preparation cancels before clearing canvas");m.SpecialMode=GameSpecialMode.Normal;
  m.LineInProgress=null;P.Captures.BeginCapture("background");Check(P.Captures.Replaying,"capture write exposes progress while worker owns frozen data");DrainCapture();Check(P.Captures.Files.Length>=2,"background capture finishes with discoverable file");
  m.UndoSystem.Reset();m.Owned.Clear();P.Settings.Pressure=true;P.Settings.IgnoreDots=false;line=Begin(m,false,true);var samples=new[]{new Sample(1,1),new Sample(3,1),new Sample(3,3),new Sample(1,3),new Sample(1,1)};
  Check(P.Work.Pressure(m,line,samples,.1),"closed pressure stroke can enter asynchronous queue");DrainGeometry();Check(m.Owned.Count>1&&m.UndoSystem.Events.Count==1,"multi-polygon pressure publication makes exactly one native undo event");m.UndoSystem.Events[0].Undo();Check(m.Owned.All(e=>e.IsMarkedAsDeleted),"one undo removes every generated pressure polygon");m.UndoSystem.Events[0].Redo();Check(m.Owned.All(e=>!e.IsMarkedAsDeleted),"one redo restores every generated pressure polygon");
  Check(P.Work.RecolorGroup(m,m.Owned.First(),new Color(.8f,.2f,.5f))&&m.Owned.All(e=>e.RGBColor.r==.8f),"recoloring one partition updates entire logical pressure/fill object");m.UndoSystem.Events.Last().Undo();Check(m.Owned.Select(e=>e.RGBColor.r).Distinct().Count()==1,"one undo restores group colors together");
  Check(P.Work.DeleteGroup(m,m.Owned.First())&&m.Owned.All(e=>e.IsMarkedAsDeleted),"erasing one native partition erases whole logical object");m.UndoSystem.Events.Last().Undo();Check(m.Owned.All(e=>!e.IsMarkedAsDeleted),"one erase undo restores all group partitions");
  m.Lines=m.Owned.Select(e=>e.Info.Clone()).ToList();P.Captures.BeginCapture("grouped pressure");DrainCapture();string groupedFile=P.Captures.Files.First();var groupData=P.Captures.Read(groupedFile);Check(groupData.Groups!=null&&groupData.Groups.Count==m.Owned.Count,"snapshot serializes logical multi-polygon membership");P.Captures.Replay(groupedFile);DrainCapture();Check(m.UndoSystem.Events.Count==1&&m.Owned.Select(P.Work.GroupId).Distinct().Count()==1&&P.Work.GroupId(m.Owned.First())>0,"snapshot replay restores one-undo groups and future whole-object editing");
  m.Owned.Clear();m.UndoSystem.Reset();line=Begin(m,false,true);P.Work.Pressure(m,line,samples,.1);Check(P.Work.UndoPending()&&!P.Work.Busy&&!m.Owned.Contains(line),"undo cancels pending pressure and removes unsent preview");
  var roundChain=new ChainDrawModule();line=Begin(roundChain,false,true);P.Work.Pressure(roundChain,line,samples,.1);ChainDGPlayer.ChainLocalPlayer.DrawingId++;P.Work.Tick();Check(!P.Work.Busy&&roundChain.UndoSystem.Events.Count==0,"round-identity change discards worker output without publishing in new round");
  GameAccess.Module=m;m.LineInProgress=null;var color=new Color(.2f,.3f,.4f);m.CurrentColor=color;P.Settings.Fill=true;Check(P.Work.Fill(m,new Vector2(25,25)),"native vector-fill route starts asynchronous geometry solve");DrainGeometry();Check(m.Owned.Count>0&&m.Owned.All(e=>e.Info.DrawElementType==3),"vector-fill result commits native fill polygons rather than freehand lines");Check(m.CurrentColor.r==color.r,"background fill restores current color after publication");
  m.Owned.Clear();m.UndoSystem.Reset();line=Begin(m,false,true);var many=new List<Sample>();for(int i=0;i<32;i++){double x=10+(i%8)*3,y=20+(i/8)*3;many.AddRange(new[]{new Sample(x,y),new Sample(x+1,y),new Sample(x+1,y+1),new Sample(x,y+1),new Sample(x,y)});}P.Work.Pressure(m,line,many,.03);
  var wait=System.Diagnostics.Stopwatch.StartNew();while(m.Owned.Count<=1&&P.Work.Busy){P.Work.Tick();Thread.Sleep(1);if(wait.ElapsedMilliseconds>10000)throw new Exception("multi-frame geometry did not publish");}
  Check(P.Work.Busy&&m.Owned.Count>1,"complex topology publishes a bounded slice across multiple frames");int partialCount=m.Owned.Count;GamePause.Paused=true;P.Work.Tick();Check(m.Owned.Count==partialCount,"manual pause cannot publish additional generated geometry");GamePause.Paused=false;P.Work.UndoPending();Check(!P.Work.Busy&&m.Owned.Count==0&&m.UndoSystem.Events.Count==0,"cancelling partial publication rolls back every already-sent partition as one operation");
  line=Begin(m,false,true);P.Work.Pressure(m,line,samples,.1);Check(line.Layer==m.SelectedLayer,"queued preview tracks actual native layer before clear or erase");line.IsMarkedAsDeleted=true;P.Work.Tick();Check(!P.Work.Busy&&m.Owned.Count==0,"deleting pending preview prevents later worker result from reappearing");
  line=Begin(m,false,true);P.Work.Pressure(m,line,samples,.1);m.Owned.Clear();P.Work.Tick();Check(!P.Work.Busy&&m.Owned.Count==0,"clearing canvas discards worker output even before delayed Unity destruction");
  GameAccess.Module=m;var nativePalette=new NativePalette();var popup=m.DrawingToolHub.RGBSelectorButton.Popup;popup.anchoredPosition3D=new Vector3(4,5);Check(nativePalette.Toggle(m,new Vector2(90,90))&&nativePalette.Open,"I action opens full original RGB selector instead of twelve fixed swatches");Check(popup.position.x+40<=100&&popup.position.y+30<=100,"full palette is clamped into screen near pointer edge");nativePalette.Toggle(m,new Vector2(10,10));Check(!nativePalette.Open&&popup.anchoredPosition3D.x==4&&popup.anchoredPosition3D.y==5,"second toggle closes palette and restores exact original location");nativePalette.Toggle(m,new Vector2(50,50));nativePalette.Tick(false);Check(!nativePalette.Open&&popup.anchoredPosition3D.x==4,"turning off feature restores original RGB popup");nativePalette.Toggle(m,new Vector2(50,50));GameAccess.Module=new ChainDrawModule();nativePalette.Tick(true);Check(!nativePalette.Open&&popup.anchoredPosition3D.y==5,"changing canvas restores and releases owned native palette");GameAccess.Module=m;nativePalette.Dispose();
  m.Owned.Clear();m.UndoSystem.Reset();line=Begin(m,false,true);DrawHelpers.FailAfter=1;P.Work.Pressure(m,line,samples,.1);DrainGeometry();
  Check(!P.Work.Busy&&m.Owned.Count==1&&m.Owned.Contains(line)&&m.FinishCalls==1,"native publication failure rolls back partitions and completes original stroke once");
  m.Owned.Clear();m.UndoSystem.Reset();line=Begin(m,false,true);DrawHelpers.FailAfter=0;m.ThrowFinish=true;P.Work.Pressure(m,line,samples,.1);DrainGeometry();
  Check(!P.Work.Busy&&!P.Work.Fallback&&m.LineInProgress==null&&m.Owned.Contains(line),"double native failure releases queue and input while preserving local preview");
  Check(P.Status.Contains("仅保留本地预览"),"failed native fallback never reports a successfully saved stroke");
  int finishCalls=m.FinishCalls;P.Work.Tick();Check(m.FinishCalls==finishCalls,"native fallback failure is not retried every frame");m.ThrowFinish=false;DrawHelpers.FailAfter=-1;
  m.Owned.Clear();m.UndoSystem.Reset();line=Begin(m,false,true);P.Work.Pressure(m,line,samples,.1);DrainGeometry();Check(m.Owned.Any(e=>e.Info!=null),"new geometry work succeeds after failed native fallback");
  int completedEvents=m.UndoSystem.Events.Count;line=Begin(m,false,true);P.Work.Pressure(m,line,samples,.1);
  Check(!HookMethods.TestUndo()&&!P.Work.Busy&&m.UndoSystem.Events.Count==completedEvents,"one native undo consumes pending pressure without undoing previous completed stroke");
  Check(HookMethods.TestUndo(),"next separate native undo returns to normal history when queue is empty");
  RunModeAndSoloChecks(args[0]);RunComicAndBattleChecks(args[0]);BrushRange.Restore();var report=new{ok=true,checks=checks.Count,passed=checks,production_methods=true,game_loaded=false,gui_opened=false,os_input=false};File.WriteAllText(Path.Combine(args[0],"report.json"),Newtonsoft.Json.JsonConvert.SerializeObject(report,Newtonsoft.Json.Formatting.Indented));Console.WriteLine(checks.Count+" production behavior checks passed; inert API data host, no engine/GUI/input.");
 }
}
