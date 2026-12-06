using System;using System.Collections.Generic;using System.IO;using System.Linq;
using Huixing.Artist;using UnityEngine;using UnityEngine.InputSystem;

static class InputAuditChecks
{
 internal static void Run(Action<bool,string> check,ArtistPlugin owner,string output)
 {
  bool baseline=Environment.GetEnvironmentVariable("HUIXING_INPUT_BASELINE")=="1";
  var facts=new List<object>();
  void Expect(bool ok,string label){facts.Add(new{ok,label});if(!baseline)check(ok,label);}
  void Fresh(){foreach(var k in Keyboard.current.allKeys)k.isPressed=false;Application.isFocused=true;KeyboardInput.FocusChanged();Time.frameCount++;KeyboardInput.BeginFrame();}
  void Tap(Key key){InputSystem.Emit(key,true);InputSystem.Emit(key,false);InputSystem.AfterUpdate();Time.frameCount++;KeyboardInput.BeginFrame();}
  void PressBinding(string binding)
  {
   var pieces=binding.Split('+');Key main;Enum.TryParse(pieces.Last(),true,out main);
   Key modifier=Key.None;
   if(pieces.Length==2)Enum.TryParse(pieces[0]=="Ctrl"?"LeftCtrl":"LeftShift",true,out modifier);
   if(modifier!=Key.None)InputSystem.Emit(modifier,true);
   InputSystem.Emit(main,true);InputSystem.Emit(main,false);
   if(modifier!=Key.None)InputSystem.Emit(modifier,false);
   InputSystem.AfterUpdate();Time.frameCount++;KeyboardInput.BeginFrame();
  }
  owner.Settings=new Settings();owner.Compatible=true;owner.Recording=null;owner.OverUi=false;
  GameAccess.Ready=GameAccess.Idle=true;GameAccess.Typing=false;GameAccess.Module=new LayerDrawModule();
  foreach(var item in owner.Settings.Keys)
  {
   var pieces=item.Value.Split('+');string key=pieces.Last();bool ctrl=pieces.Length==2&&pieces[0]=="Ctrl",shift=pieces.Length==2&&pieces[0]=="Shift"||key.EndsWith("Shift");
   var edge=new ShortcutBuffer();edge.Observe(key,true,ctrl,shift);edge.Observe(key,true,ctrl,shift);edge.BeginFrame();
   Expect(edge.Frame.Length==1&&edge.Down(item.Value),"default binding has one real press edge: "+item.Key);
   edge.BeginFrame();Expect(!edge.Down(item.Value),"holding default binding does not retrigger: "+item.Key);
   edge.Observe(key,false,ctrl,shift);edge.Observe(key,true,ctrl,shift,true);edge.BeginFrame();Expect(!edge.Down(item.Value),"Alt never leaks into default binding: "+item.Key);
   edge.Observe(key,false,ctrl,shift);edge.Observe(key,true,ctrl,shift,false,true);edge.BeginFrame();Expect(!edge.Down(item.Value),"Win never leaks into default binding: "+item.Key);
  }
  foreach(var item in owner.Settings.Keys)
  {
   Fresh();PressBinding(item.Value);
   Expect(KeyboardInput.Buffer.Down(item.Value),"production reader emits the first configured shortcut: "+item.Key);
   Time.frameCount++;KeyboardInput.BeginFrame();
   Expect(!KeyboardInput.Buffer.Down(item.Value),"configured shortcut is consumed before its release: "+item.Key);
   PressBinding(item.Value);
   Expect(KeyboardInput.Buffer.Down(item.Value),"configured shortcut can be pressed again after release: "+item.Key);
  }
  foreach(var key in new[]{Key.Digit1,Key.Digit2,Key.Digit3})
  {
   Fresh();Tap(key);Expect(KeyboardInput.Buffer.Down(key.ToString()),"layer digit emits a fresh first edge: "+key);
   Time.frameCount++;KeyboardInput.BeginFrame();Tap(key);
   Expect(KeyboardInput.Buffer.Down(key.ToString()),"layer digit emits a fresh edge after release: "+key);
  }
  Fresh();Keyboard.current[Key.F6].isPressed=true;KeyboardInput.FocusChanged();Time.frameCount++;KeyboardInput.BeginFrame();
  Expect(!KeyboardInput.Buffer.Down("F6"),"focus return never invents a fresh F6 press from a key still held");
  foreach(var modifier in new[]{Key.LeftCtrl,Key.LeftShift,Key.LeftAlt,Key.LeftMeta})
  {Fresh();InputSystem.Emit(modifier,true);Tap(Key.G);Expect(!KeyboardInput.Buffer.Down("G"),"plain G is not also triggered by "+modifier+"+G");}
  Fresh();InputSystem.Emit(Key.LeftCtrl,true);InputSystem.Emit(Key.J,true);InputSystem.Emit(Key.J,false);InputSystem.Emit(Key.LeftCtrl,false);InputSystem.AfterUpdate();Time.frameCount++;KeyboardInput.BeginFrame();
  Expect(KeyboardInput.Buffer.Down("Ctrl+J")&&!GameAccess.Ctrl,"completed Ctrl chord preserves its edge without leaving Ctrl held for wheel/pan");
  Fresh();InputSystem.Snapshot(new Dictionary<Key,bool>{{Key.LeftCtrl,true},{Key.J,true}});InputSystem.Snapshot(new Dictionary<Key,bool>());InputSystem.AfterUpdate();Time.frameCount++;KeyboardInput.BeginFrame();
  Expect(KeyboardInput.Buffer.Down("Ctrl+J")&&!KeyboardInput.Buffer.Down("J")&&!GameAccess.Ctrl,"full keyboard StateEvents preserve a quick chord without duplicated or stale modifiers");
  Fresh();Tap(Key.F6);owner.Menu=false;owner.ProcessMenuShortcut(false);owner.ProcessMenuShortcut(false);
  Expect(owner.Menu,"repeated menu handlers in one frame cannot toggle twice");
  Fresh();KeyboardConfiguration.Keys[KeyboardConfiguration.ShortcutType.Brush]=new ComplexInput{KeyCode=Key.F6};HookMethods.TestBindingsChanged();Tap(Key.F6);owner.Menu=false;
  Expect(!owner.ProcessMenuShortcut(false)&&!owner.Menu&&owner.Status.Contains("冲突"),"native F6 remapping cannot also trigger the assistant's backup menu");
  owner.Recording="palette";owner.ProcessShortcutRecording();Expect(owner.Recording==null&&!owner.Menu,"recording cancellation respects native F6 ownership too");KeyboardConfiguration.Keys.Clear();HookMethods.TestBindingsChanged();
  Fresh();Tap(Key.Digit1);GameAccess.Module.SelectedLayer=1;int color=0;bool native=HookMethods.TestPalette(ref color);
  GameAccess.Idle=false;owner.ProcessLayerShortcuts();
  Expect(!native&&GameAccess.Module.SelectedLayer==2,"native-first digit claim applies real layer before a later busy state can swallow it");GameAccess.Idle=true;
  owner.PrepareLayerInput();Expect(GameAccess.Module.SelectedLayer==2,"later assistant canvas initialization cannot overwrite native-first layer choice");
  Expect(NativeShortcutGuard.Collision("Tab")!=null,"Tab cannot be rebound to an assistant action");
  Expect(NativeShortcutGuard.Collision("NotARealKey")!=null,"unknown persisted/API key cannot be accepted as a usable binding");
  Fresh();Tap(Key.Digit2);int selections=GameAccess.LayerSelections;int selected=1;
  HookMethods.TestPalette(ref selected);owner.ProcessLayerShortcuts();owner.ProcessLayerShortcuts();selected=1;HookMethods.TestPalette(ref selected);
  Expect(GameAccess.LayerSelections==selections+1,"native and assistant layer readers apply a selected layer exactly once per frame");
  Fresh();Tap(Key.Digit3);GameAccess.FailSelect=true;int failed=2;bool fellBack=HookMethods.TestPalette(ref failed);owner.ProcessLayerShortcuts();GameAccess.FailSelect=false;
  Expect(fellBack&&failed==2&&owner.Status.Contains("失败"),"failed layer action preserves native color input with a concrete error");
  Fresh();owner.Settings.LayerMinimized=false;InputSystem.Emit(Key.Backquote,true);InputSystem.Emit(Key.Backquote,false);InputSystem.Emit(Key.Digit1,true);InputSystem.Emit(Key.Digit1,false);InputSystem.AfterUpdate();Time.frameCount++;KeyboardInput.BeginFrame();
  int closed=0;bool passed=HookMethods.TestPalette(ref closed);owner.ProcessLayerShortcuts();
  Expect(passed&&owner.Settings.LayerMinimized,"same-frame window close is processed once before deciding digit ownership");owner.Settings.LayerMinimized=false;
  Fresh();DrawModule.BrushSize.Value=60;owner.Settings.BrushSlots[0]=4;
  InputSystem.Emit(Key.J,true);InputSystem.Emit(Key.J,false);InputSystem.Emit(Key.LeftCtrl,true);InputSystem.Emit(Key.J,true);InputSystem.Emit(Key.J,false);InputSystem.Emit(Key.LeftCtrl,false);InputSystem.AfterUpdate();Time.frameCount++;KeyboardInput.BeginFrame();
  owner.ProcessBrushSlots();int saves=owner.Saves;owner.ProcessBrushSlots();
  Expect(DrawModule.BrushSize.Value==4&&owner.Settings.BrushSlots[0]==4&&owner.Saves==saves,"ordered J then Ctrl+J recalls and saves that width without duplicate execution");
  Fresh();DrawModule.BrushSize.Value=70;InputSystem.Emit(Key.LeftCtrl,true);InputSystem.Emit(Key.LeftShift,true);Tap(Key.J);owner.ProcessBrushSlots();
  Expect(DrawModule.BrushSize.Value==70&&owner.Settings.BrushSlots[0]==4,"Ctrl+Shift+J cannot accidentally recall or save the plain-J brush preset");
  Fresh();InputSystem.Emit(Key.LeftShift,true);InputSystem.AfterUpdate();Time.frameCount++;KeyboardInput.BeginFrame();
  Expect(GameAccess.KeyHeld("LeftShift"),"held straight-line modifier accepts its own Shift state");InputSystem.Emit(Key.LeftCtrl,true);
  Expect(!GameAccess.KeyHeld("LeftShift"),"Ctrl+Shift does not also activate plain-Shift straight mode");
  Fresh();Keyboard.current[Key.G].isPressed=true;Keyboard.current=new Keyboard();Keyboard.current[Key.G].isPressed=true;InputSystem.AfterUpdate();Time.frameCount++;KeyboardInput.BeginFrame();
  Expect(!KeyboardInput.Buffer.Down("G"),"keyboard device replacement seeds held keys without inventing shortcuts");
  Fresh();owner.Recording="palette";string original=owner.Settings.Keys["palette"];InputSystem.Emit(Key.LeftAlt,true);Tap(Key.G);owner.ProcessShortcutRecording();
  Expect(owner.Recording=="palette"&&owner.Settings.Keys["palette"]==original,"Alt chord recording is explicitly rejected instead of silently stored as plain G");
  Fresh();Tap(Key.Tab);owner.ProcessShortcutRecording();Expect(owner.Recording=="palette"&&owner.Settings.Keys["palette"]==original,"recorded Tab remains reserved for native game UI");
  Fresh();owner.Menu=false;Tap(Key.F6);owner.ProcessShortcutRecording();Expect(owner.Recording==null&&owner.Menu,"F6 cancels pending recording and restores access to the real menu");
  Fresh();owner.Recording="straight";Tap(Key.LeftShift);owner.ProcessShortcutRecording();Expect(owner.Recording==null&&owner.Settings.Keys["straight"]=="LeftShift","straight binding can be restored to its default LeftShift through production recording");
  Fresh();owner.Recording="brush1";InputSystem.Emit(Key.LeftCtrl,true);Tap(Key.G);owner.ProcessShortcutRecording();
  Expect(owner.Recording=="brush1"&&owner.Settings.Keys["brush1"]=="J","Ctrl preset binding is rejected because Ctrl is reserved for saving");owner.Recording=null;
  foreach(string invalid in new[]{"Tab","Escape","Ctrl+F6","Digit1","None"})
  {var config=new Settings();config.Keys["palette"]=invalid;config.Validate();Expect(config.Keys["palette"]=="I","legacy configuration repairs reserved binding "+invalid);}
  owner.Settings.Pressure=true;
  foreach(var key in new[]{Key.Semicolon,Key.I,Key.Space})
  {
   GameAccess.Module=new ChainDrawModule();
   for(int gate=0;gate<5;gate++)
   {
    Fresh();Tap(key);Application.isFocused=gate!=0;owner.Recording=gate==1?"palette":null;GameAccess.Typing=gate==2;owner.OverUi=gate==3;GameAccess.Idle=gate!=4;
    bool pressure=MenuGameSettings_D.UsePenPressure.Value,palette=owner.PaletteOpen,immersed=owner.View.Immersed;owner.ProcessDrawingShortcutActions();
    Expect(pressure==MenuGameSettings_D.UsePenPressure.Value&&palette==owner.PaletteOpen&&immersed==owner.View.Immersed,"drawing shortcut "+key+" respects blocked gate "+gate);
   }
   Application.isFocused=true;owner.Recording=null;GameAccess.Typing=owner.OverUi=false;GameAccess.Idle=true;
   Fresh();Tap(key);bool pressureBefore=MenuGameSettings_D.UsePenPressure.Value,paletteBefore=owner.PaletteOpen,immersedBefore=owner.View.Immersed;
   owner.ProcessDrawingShortcutActions();owner.ProcessDrawingShortcutActions();
   Expect(key==Key.Semicolon?pressureBefore!=MenuGameSettings_D.UsePenPressure.Value:key==Key.I?paletteBefore!=owner.PaletteOpen:immersedBefore!=owner.View.Immersed,"drawing shortcut "+key+" performs its actual effect once");
  }
  File.WriteAllText(Path.Combine(output,"input-audit.json"),Newtonsoft.Json.JsonConvert.SerializeObject(new{baseline,facts},Newtonsoft.Json.Formatting.Indented));
  Fresh();GameAccess.Ready=GameAccess.Idle=false;
 }
}
