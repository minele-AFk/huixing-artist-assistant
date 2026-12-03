using System;
using Huixing.Artist;
using UnityEngine;
using UnityEngine.InputSystem;

static class InputChecks
{
 internal static void Run(Action<bool,string> check,ArtistPlugin owner,OverlayPanel overlay,string output)
 {
  Application.isFocused=true;Keyboard.current=new Keyboard();KeyboardInput.Initialize();
  InputSystem.Emit(Key.RightShift,true);InputSystem.Emit(Key.RightShift,false);InputSystem.AfterUpdate();KeyboardInput.BeginFrame();
  check(KeyboardInput.Buffer.Down("RightShift"),"production keyboard reader preserves first same-update right Shift tap");
  check(MenuShortcut.ShouldToggle(KeyboardInput.Buffer,"RightShift",false,false),"right Shift opens a closed menu");
  check(MenuShortcut.ShouldToggle(KeyboardInput.Buffer,"RightShift",true,true),"right Shift closes an open menu even with focused assistant input");
  owner.Overlay=overlay;owner.Menu=true;check(owner.ProcessMenuShortcut(true)&&!owner.Menu,"production menu handler closes from a native right Shift event");overlay.Update();
  var panel=(GameObject)overlay.GetType().GetField("main",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(overlay);
  check(!panel.activeSelf,"native key to production handler hides the actual overlay tree");
  check(!MenuShortcut.ShouldToggle(KeyboardInput.Buffer,"RightShift",false,true),"right Shift does not open while typing in game chat");
  KeyboardInput.BeginFrame();check(!KeyboardInput.Buffer.Down("RightShift"),"native key edge is consumed exactly once");
  InputSystem.Emit(Key.F6,true);InputSystem.AfterUpdate();KeyboardInput.BeginFrame();
  check(MenuShortcut.ShouldToggle(KeyboardInput.Buffer,"RightShift",true,true),"F6 closes menu while input is focused");
  check(MenuShortcut.ShouldToggle(KeyboardInput.Buffer,"J",false,true),"F6 remains available after rebinding and during text editing");
  check(owner.ProcessMenuShortcut(true)&&owner.Menu,"production F6 handler reopens after a focused-field close");overlay.Update();
  KeyboardInput.BeginFrame();check(!KeyboardInput.Buffer.Down("F6"),"holding F6 never repeatedly toggles the menu");
  InputSystem.Emit(Key.F6,false);InputSystem.Emit(Key.LeftCtrl,true);InputSystem.Emit(Key.J,true);InputSystem.Emit(Key.J,false);InputSystem.Emit(Key.LeftCtrl,false);InputSystem.AfterUpdate();KeyboardInput.BeginFrame();
  check(KeyboardInput.Buffer.Down("Ctrl+J"),"modifier state is read from the event payload before device updates");
  Keyboard.current[Key.G].isPressed=true;InputSystem.AfterUpdate();KeyboardInput.BeginFrame();
  check(KeyboardInput.Buffer.Down("G"),"device sampling recovers a key without any action callback or raw event");
  KeyboardInput.BeginFrame();check(!KeyboardInput.Buffer.Down("G"),"event and polling sources do not duplicate held keys");
  Application.isFocused=false;InputSystem.Emit(Key.F6,true);InputSystem.AfterUpdate();KeyboardInput.BeginFrame();
  check(KeyboardInput.Buffer.Frame.Length==0,"unfocused game discards keyboard presses");
  Keyboard.current[Key.F6].isPressed=false;Keyboard.current[Key.G].isPressed=false;Application.isFocused=true;KeyboardInput.FocusChanged();
  InputSystem.Emit(Key.RightShift,true);InputSystem.Emit(Key.RightShift,false);InputSystem.AfterUpdate();KeyboardInput.BeginFrame();
  check(KeyboardInput.Buffer.Down("RightShift"),"keyboard reader resumes on first tap after focus returns");
  KeyboardInput.Dispose();KeyboardInput.Initialize();InputSystem.Emit(Key.F6,true);InputSystem.Emit(Key.F6,false);InputSystem.AfterUpdate();KeyboardInput.BeginFrame();
  check(KeyboardInput.Buffer.Frame.Length==1,"reinitialization does not duplicate native subscriptions");LayerChecks.Run(check,owner,overlay,output);ShortcutSafetyChecks.Run(check,owner);KeyboardInput.Dispose();
 }
}
