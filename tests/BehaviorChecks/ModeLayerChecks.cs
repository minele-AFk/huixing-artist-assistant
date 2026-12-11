using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
using System.Reflection;
using Huixing.Artist;
using UnityEngine;

partial class Program
{
 static DrawableElement Ink(DrawModule m,int layer,int id,bool fill=false)
 {
  var e=new DrawableElement{Ident=id,Layer=0,DrawType=fill?DrawElementT.Fill:DrawElementT.Line,
   RGBColor=new Color(.3f,.4f,.5f),WorldPoints=new[]{new Vector2(1,1),new Vector2(2,2),new Vector2(3,1)},
   Renderer=new ShapeRenderer{SortingLayerID=DrawHelpers.GetSortingLayer(layer,fill,m.SortingLayerForSpawnLines),SortingOrder=id}};
  e.transform.parent=m.LineParent;m.Owned.Add(e);return e;
 }
 static void ResetMode(DrawModule m)
 {
  ModeLayers.Restore();P.Work.Dispose();ArtistPlugin.Instance=new ArtistPlugin();
  GameAccess.Module=m;GameAccess.Ready=true;GameAccess.Typing=false;GamePause.Paused=false;
  ChainDGPlayer.ChainLocalPlayer=new ChainDGPlayer();SyncDGPlayer.SyncLocalPlayer=new SyncDGPlayer();MLDGPlayer.MLLocalPlayer=new MLDGPlayer();
  ComicDGPlayer.ComicLocalPlayer=new ComicDGPlayer();ComicRoundManager.Instance=new ComicRoundManager();
 }
 static void ChangeRound(DrawModule m)
 {
  if(m is SyncDrawModule)SyncDGPlayer.SyncLocalPlayer.DrawingId++;
  else if(m is MLDrawModule)MLDGPlayer.MLLocalPlayer.DrawingId++;
  else if(m is ComicDrawModule comic){comic.currentActivePanelIdxFromZero++;ComicRoundManager.Instance.SyncedState.ActiveComicPanelIdxFromZero++;ComicDGPlayer.ComicLocalPlayer.DrawingId++;}
  else if(m is BattleRoyalDrawModule battle)battle.BRManager._roundsPlayed++;
  else ChainDGPlayer.ChainLocalPlayer.DrawingId++;
 }
 static void RunModeAndSoloChecks(string output)
 {
  int first=checks.Count;
  foreach(var m in new DrawModule[]{new ChainDrawModule(),new SyncDrawModule(),new MLDrawModule(),new ComicDrawModule(),new BattleRoyalDrawModule()})
  {
   ResetMode(m);var name=m.GetType().Name;
   var lower=Ink(m,0,10);var middle=Ink(m,1,11);var upper=Ink(m,2,12,true);var points=upper.WorldPoints;
   Check(ModeLayers.Ensure(m)&&GameAccess.LayerCount(m)==3,name+": exposes three original render layers");
   Check(m.Owned.Count==3&&m.Clears==0&&m.SyncClears==0&&ReferenceEquals(points,upper.WorldPoints),name+": enabling preserves existing art without clearing or respawning");
   Check(lower.Layer==0&&middle.Layer==1&&upper.Layer==2,name+": existing raw strokes and fills inherit their actual render layer");
   GameAccess.SelectLayer(2);var added=Ink(m,2,13);m.OnFinishDrawingCurrent(added);
   var editable=ModeLayers.Editable(m,m.Owned.ToList());Check(editable.Count==2&&editable.All(e=>e.Layer==2),name+": native erase, recolor and multi-erase select current layer only");
   ModeLayers.BeginClear();Check(ModeLayers.Editable(m,m.Owned.ToList()).Count==4,name+": system clear sees every layer");ModeLayers.EndClear();
   Check(added.Layer==2&&added.GetRawPoints().SequenceEqual(points),name+": production completion hook stamps layer without changing input geometry");
   if(m is SyncDrawModule sync)Check(sync.Sent.Single().Layer==2&&sync.Sent.Single().Points.Length==3,name+": native outgoing message contains stamped layer before serialization");
   GameAccess.SetVisible(2,false);Check(!upper.gameObject.activeSelf&&!added.gameObject.activeSelf&&middle.gameObject.activeSelf&&ModeLayers.SelectedHidden,name+": hide affects chosen layer only and blocks drawing onto it");
   upper.gameObject.SetActive(true);typeof(HookMethods).GetMethod("ModeLayerVisibility",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{upper});
   Check(!upper.gameObject.activeSelf,name+": native undo/revive cannot reveal a hidden layer");
   var frozen=GameAccess.Lines(true);Check(frozen.Count==4&&frozen.Count(e=>e.Layer==2)==2&&GameAccess.LayerVisibility(m)[2]==false,name+": capture retains hidden ink and three visibility flags");
   GameAccess.Ready=false;ModeLayers.Tick();Check(!upper.gameObject.activeSelf&&!ModeLayers.Visible(2),name+": submitted flag cannot reveal hidden strokes before final export");GameAccess.Ready=true;
   Check(!ModeLayers.BeforeNativeClear(m,DrawingToolTrigger.Button,out bool scope)&&!scope,name+": original clear button is routed to a precise selected-layer operation");
   Check(m.DeletedIds.OrderBy(v=>v).SequenceEqual(new[]{12,13})&&!middle.IsMarkedAsDeleted&&!lower.IsMarkedAsDeleted&&m.SyncClears==0,name+": clear sends precise IDs and preserves other two layers");
   Check(ModeLayers.BeforeNativeClear(m,DrawingToolTrigger.System,out scope)&&scope&&ModeLayers.Editable(m,m.Owned.ToList()).Count==4,name+": system clear keeps original whole-drawing operation");ModeLayers.EndClear();
   GameAccess.SetVisible(2,true);Check(!upper.gameObject.activeSelf,name+": revealing a cleared layer does not resurrect deleted artwork");
   int events=m.UndoSystem.Events.Count;m.UndoSystem.Events.Last().Undo();
   Check(!upper.IsMarkedAsDeleted&&!added.IsMarkedAsDeleted&&events==2,name+": one undo restores both strokes cleared as one operation");
   GameAccess.SetVisible(1,false);ChangeRound(m);ModeLayers.Tick();
   Check(ModeLayers.Visible(1)&&middle.gameObject.activeSelf&&m.SelectedLayer==P.Settings.DefaultLayer,name+": reused module starts the next drawing with fresh controls");
   GameAccess.SetVisible(1,false);P.Settings.Layers=false;ModeLayers.Tick();
   Check(middle.gameObject.activeSelf&&!ModeLayers.SelectedHidden,name+": turning layers off restores only the ink hidden by the plugin");
  }
  ResetMode(new SyncDrawModule());SyncDGPlayer.SyncLocalPlayer.IsActivePlayer=false;
  Check(!ModeLayers.Ensure(GameAccess.Module)&&!GameAccess.TryDrawingId(GameAccess.Module,out _),"Sync: a guesser cannot obtain drawing-layer ownership");
  foreach(var m in new DrawModule[]{new ChainDrawModule{SpecialMode=GameSpecialMode.Weight},new SyncDrawModule{SpecialMode=GameSpecialMode.Weight},new BattleRoyalDrawModule{SpecialMode=GameSpecialMode.Weight},new ComicDrawModule{SpecialMode=GameSpecialMode.Invisible}})
   Check(!ModeLayers.Supported(m),m.GetType().Name+": special mode keeps original layer behavior");
  Check(GameAccess.SupportsLayersFor(new LobbyDrawModule())&&GameAccess.SupportsLayersFor(new SketchbookDrawModule()),"Tea and sketchbook retain existing native layers");
  ResetMode(new ChainDrawModule());ModeLayers.Ensure(GameAccess.Module);var groupModule=GameAccess.Module;
  var pressure=Begin(groupModule,false,true);P.Work.Pressure(groupModule,pressure,new[]{new Sample(1,1),new Sample(3,1),new Sample(3,3),new Sample(1,3),new Sample(1,1)},.1);DrainGeometry();
  int originalGroup=P.Work.GroupId(groupModule.Owned.First());Check(originalGroup>0&&groupModule.Owned.Count>1,"Layer clear fixture contains a real multi-part pressure group");
  ModeLayers.Clear(groupModule.SelectedLayer);Check(groupModule.Owned.All(e=>e.IsMarkedAsDeleted),"Clearing a pressure group does not create nested undo transactions");
  groupModule.UndoSystem.Events.Last().Undo();Check(groupModule.Owned.All(e=>!e.IsMarkedAsDeleted&&P.Work.GroupId(e)==originalGroup),"Undo of layer clear preserves original stroke groups rather than merging an entire layer");
  foreach(var m in new DrawModule[]{new ChainDrawModule(),new SyncDrawModule(),new MLDrawModule()})
  {
   ResetMode(m);ModeLayers.Ensure(m);P.Settings.Fill=true;
   var line=Begin(m,false,true);var samples=new[]{new Sample(1,1),new Sample(3,1),new Sample(3,3)};
   P.Work.Pressure(m,line,samples,.1);ChangeRound(m);P.Work.Tick();
   Check(!P.Work.Busy&&m.UndoSystem.Events.Count==0,m.GetType().Name+": pending geometry cannot publish in the next round");
   ModeLayers.Tick();P.Captures=new SnapshotService(Path.Combine(output,"modes",m.GetType().Name));
   m.LineInProgress=null;
   for(int i=0;i<3;i++){var e=Ink(m,i,100+i);ModeLayers.Stamp(m,e);}
   GameAccess.SetVisible(0,false);GameAccess.SelectLayer(2);
   var file=P.Captures.Capture("three layers");var value=P.Captures.Read(file);
   Check(value.Lines.Count==3&&value.Visible.Count==3&&!value.Visible[0],m.GetType().Name+": saved snapshot contains hidden layer geometry");
   if(m is SyncDrawModule sync)sync.CurrentLines[99]=new DrawableElement();
   P.Captures.Replay(file);DrainCapture();
   Check(m.Owned.Count==3&&m.Owned.Select(e=>e.Layer).OrderBy(i=>i).SequenceEqual(new[]{0,1,2})&&m.SelectedLayer==2&&!ModeLayers.Visible(0),m.GetType().Name+": replay restores three layers, selection and visibility");
   if(m is SyncDrawModule syncAfter)Check(!syncAfter.CurrentLines.ContainsKey(99)&&syncAfter.CurrentLines.Count==3,"Sync: replay clears stale native line index before importing");
   P.Captures.Replay(file);ChangeRound(m);P.Captures.TickReplay();
   Check(!P.Captures.Replaying&&m.SyncClears==1,m.GetType().Name+": next-round transition cancels snapshot preparation before destructive clear");
   P.Captures.Replay(file);while(m.SyncClears==1){P.Captures.TickReplay();Thread.Sleep(1);}ChangeRound(m);P.Captures.TickReplay();
   Check(!P.Captures.Replaying&&m.Owned.Count==0,m.GetType().Name+": next-round transition also cancels active replay");
  }
  RunComicAndBattleChecks(output);
  ResetMode(new SketchbookDrawModule());RoundManager.ActiveRM=null;MatchSyncController.Instance=null;
  P.Settings.SoloStart=true;LobbyPartyBehaviour.StaticLocalUserIsHost=true;
  bool allow=false;P.AdapterBusy=true;HookMethods.TestSolo(ref allow);
  Check(allow,"Solo: lobby host can start below minimum even while drawing adapter is busy");
  LobbyPartyBehaviour.StaticLocalUserIsHost=false;RoundManager.ActiveRM=new ChainRoundManager{IsHost=true};MatchSyncController.Instance=new MatchSyncController{Host=true};
  allow=false;HookMethods.TestSolo(ref allow);Check(allow,"Solo: match uses match host after lobby controller is gone");
  var round=RoundManager.ActiveRM;
  foreach(int players in new[]{0,1,2,3}){round.Players=players;Check(SoloStart.Enough(round,false)==(players>0),"Solo: full match player check at count "+players);}
  P.Compatible=false;Check(!SoloStart.Allow&&!SoloStart.Enough(round,false),"Solo: incompatible plugin preserves native restrictions");P.Compatible=true;
  P.Settings.SoloStart=false;Check(!SoloStart.Allow&&!SoloStart.Enough(round,false),"Solo: switching off restores native minimum checks");
  P.Settings.SoloStart=true;round.IsHost=false;MatchSyncController.Instance.Host=false;
  Check(!SoloStart.Allow&&!SoloStart.Enough(round,false)&&SoloStart.Enough(round,true),"Solo: clients cannot change host rules or revoke a valid native result");
  var report=new{ok=true,checks=checks.Count-first,passed=checks.Skip(first).ToArray(),production_methods=true,game_loaded=false,gui_opened=false};
  File.WriteAllText(Path.Combine(output,"mode-layer-solo-report.json"),Newtonsoft.Json.JsonConvert.SerializeObject(report,Newtonsoft.Json.Formatting.Indented));
  ModeLayers.Restore();RoundManager.ActiveRM=null;MatchSyncController.Instance=null;
 }
 static void RunComicAndBattleChecks(string output)
 {
  var comic=new ComicDrawModule();
  ResetMode(comic);
  comic.ActiveDrawTool=DrawModule.DrawTool.NormalBubble;
  Check(!DrawingHooks.Active,"Comic text bubble tools retain the native drawing path");
  comic.ActiveDrawTool=DrawModule.DrawTool.Brush;
  Check(GameAccess.ModeCanDraw(comic)&&GameAccess.TryDrawingId(comic,out int original),
      "Comic drawing has a validated panel-local identity");
  ComicRoundManager.Instance.SyncedState.ActiveComicPanelIdxFromZero=1;
  Check(!GameAccess.ModeCanDraw(comic),"Comic staged panel cannot be targeted before native surface catches up");
  comic.currentActivePanelIdxFromZero=1;
  ComicDGPlayer.ComicLocalPlayer.DrawingId=2;
  Check(GameAccess.ModeCanDraw(comic)&&!GameAccess.SameDrawing(comic,1),
      "Reusing the same module and surface cannot carry edits into the next comic panel");
  ComicRoundManager.Instance.SyncedState.RoundPhase=ComicModeRoundPhase.ChoosingWord;
  Check(!GameAccess.ModeCanDraw(comic),"Comic title selection rejects drawing operations");
  ComicRoundManager.Instance.SyncedState.RoundPhase=ComicModeRoundPhase.Drawing;

  var panel=comic.LineParent;
  panel.rect=new Rect(0,0,40,20);
  panel.lossyScale=new Vector3(2,3);
  var ink=Ink(comic,1,101);
  ink.WorldPoints=new[]{new Vector2(-18,-12),new Vector2(22,11)};
  var frozen=NativeGeometry.CaptureComicInk(ink,panel);
  Check(NativeGeometry.SpawnSnapshot(out var replay,comic,frozen,panel)&&
      replay.GetRawPoints().Zip(ink.WorldPoints,(x,y)=>Math.Abs(x.x-y.x)+Math.Abs(x.y-y.y)).All(error=>error<.0001),
      "Comic snapshot restores its points across non-uniform native panel scaling");
  Check(Math.Abs(replay.Info.ScaleFactorWidth-1f/40)<.0001&&Math.Abs(frozen.ScaleFactorWidth-1f/80)<.0001,
      "Comic snapshot stores width in portable world units and decodes it in native panel units");
  var prior=Ink(comic,1,102);
  prior.transform.parent=new RectTransform();
  GameAccess.ClearForArtwork(comic);
  Check(comic.Owned.SequenceEqual(new[]{prior})&&comic.Bubbles==1&&comic.SyncClears==0&&comic.DeletedIds.SequenceEqual(new[]{101}),
      "Artwork replacement uses exact deletion IDs in the current comic panel and preserves bubbles and other panels");
  Camera.main=new Camera();
  P.View.ZoomAt(2,Vector2.zero);P.View.ZoomAt(.5f,Vector2.zero);
  Check(comic.Focused==1&&comic.Overview==1&&P.View.Zoom==1,"Comic zoom uses the native focus camera without remapping input");

  var battle=new BattleRoyalDrawModule();
  ResetMode(battle);
  Check(GameAccess.ModeCanDraw(battle)&&GameAccess.TryDrawingId(battle,out int round)&&round==1,
      "Battle royale drawing uses the running match round");
  battle.hasSubmit=true;
  Check(!GameAccess.ModeCanDraw(battle),"Battle royale rejects late strokes after native submission");
  battle.hasSubmit=false;battle.BRManager._roundsPlayed++;
  Check(!GameAccess.SameDrawing(battle,1),"Battle royale invalidates tasks from the previous match round");
  battle.InLobbyMode=true;
  Check(GameAccess.ModeCanDraw(battle)&&!GameAccess.SameDrawing(battle,2),"Practice is separate from a competitive round");
 }
}
