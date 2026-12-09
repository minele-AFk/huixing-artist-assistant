using System;
using System.Linq;
using Huixing.Artist;
using UnityEngine;
using UnityEngine.InputSystem;

static class ModeInputChecks
{
 internal static void Run(Action<bool,string> check,ArtistPlugin owner,OverlayPanel overlay)
 {
  foreach(string source in new[]{"raw"})
  foreach(var module in new DrawModule[]{new ChainDrawModule(),new SyncDrawModule(),new MLDrawModule()})
  {
   owner.Settings=new Settings();owner.Menu=false;owner.Recording=null;owner.Overlay=overlay;owner.Compatible=true;owner.OverUi=true;
   GameAccess.Module=module;GameAccess.Ready=GameAccess.Idle=true;GameAccess.Typing=false;
   Keyboard.current=new Keyboard();KeyboardInput.FocusChanged();KeyboardConfiguration.Keys.Clear();NativeShortcutGuard.Reset();
   string label=source+"/"+module.GetType().Name;var palette=new PaletteManager(module);int color=-1;
   for(int i=0;i<3;i++){int slot=i;palette.Slot(i).Selected=()=>color=slot;}
   void Event(Key key,bool down)
   {
    InputSystem.Emit(key,down);
   }
   void Frame(){Time.frameCount++;}
   void Flush(){InputSystem.AfterUpdate();KeyboardInput.BeginFrame();}
   void Tap(Key key){Event(key,true);Event(key,false);}
   for(int i=0;i<3;i++)
   {
    Frame();Key key=(Key)((int)Key.Digit1+i);Tap(key);Flush();
    if(i%2==0)palette.RunUpdate(i);owner.ProcessLayerShortcuts();palette.RunUpdate(i);
    check(module.SelectedLayer==2-i&&palette.Slot(i).Clicks==0,label+": plain digit selects layer exclusively despite panel hover: "+key);
    Frame();int layer=module.SelectedLayer;Event(Key.LeftAlt,true);Tap(key);Event(Key.LeftAlt,false);Flush();
    if(i%2==0)owner.ProcessLayerShortcuts();palette.RunUpdate(i);owner.ProcessLayerShortcuts();palette.RunUpdate(i);
    check(module.SelectedLayer==layer&&palette.Slot(i).Clicks==1&&color==i,label+": fast released Alt digit clicks native palette exactly once: "+key);
   }
   Frame();owner.Settings.LayerMinimized=true;Tap(Key.Digit1);Flush();owner.ProcessLayerShortcuts();palette.RunUpdate(0);
   check(palette.Slot(0).Clicks==2,label+": collapsed number restores native color");
   Frame();owner.Settings.LayerMinimized=false;owner.Menu=true;int selected=module.SelectedLayer;Tap(Key.Digit2);Flush();owner.ProcessLayerShortcuts();palette.RunUpdate(1);
   check(module.SelectedLayer==selected&&palette.Slot(1).Clicks==1,label+": open settings menu blocks both actions");
   owner.Menu=false;overlay.Update();
   var panel=(GameObject)typeof(OverlayPanel).GetField("layerPanel",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(overlay);
   check(panel.activeSelf,label+": existing compact three-layer panel appears");
  }
  owner.OverUi=false;owner.Menu=false;GameAccess.Ready=GameAccess.Idle=false;
 }
}
