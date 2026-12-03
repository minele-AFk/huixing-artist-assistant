using System;using Huixing.Artist;using UnityEngine;using UnityEngine.InputSystem;
static class ShortcutSafetyChecks
{
 internal static void Run(Action<bool,string> check,ArtistPlugin owner)
 {
  KeyboardConfiguration.Keys.Clear();
  KeyboardConfiguration.Keys[KeyboardConfiguration.ShortcutType.Brush]=new ComplexInput{KeyCode=Key.B};
  KeyboardConfiguration.Keys[KeyboardConfiguration.ShortcutType.FillTool]=new ComplexInput{KeyCode=Key.F};
  KeyboardConfiguration.Keys[KeyboardConfiguration.ShortcutType.UndoStroke]=new ComplexInput{KeyCode=Key.Z};
  KeyboardConfiguration.Keys[KeyboardConfiguration.ShortcutType.Chat]=new ComplexInput{KeyCode=Key.Enter};
  HookMethods.TestBindingsChanged();
  check(NativeShortcutGuard.Collision("F")=="油漆桶"&&NativeShortcutGuard.Collision("Ctrl+F")=="油漆桶","native simple key collision includes modified assistant bindings");
  check(NativeShortcutGuard.Collision("NumpadEnter")=="聊天","native Enter alias also protects NumpadEnter");
  check(NativeShortcutGuard.SamePrimary("G","Ctrl+g"),"assistant duplicate check catches same primary key despite modifier and case");
  int reads=KeyboardConfiguration.Reads;for(int i=0;i<1000;i++)NativeShortcutGuard.Collision("G");
  check(KeyboardConfiguration.Reads==reads,"held picker does not repeatedly clone all native bindings");
  owner.Settings.Keys["palette"]="F";check(!owner.ShortcutAllowed("palette")&&owner.Status.Contains("油漆桶"),"legacy conflicting assistant binding is blocked with a concrete native action");
  owner.Settings.Keys["palette"]="I";check(owner.ShortcutAllowed("palette"),"unoccupied default binding remains usable");
  KeyboardConfiguration.Keys[KeyboardConfiguration.ShortcutType.FillTool]=new ComplexInput{KeyCode=Key.G};HookMethods.TestBindingsChanged();
  check(NativeShortcutGuard.Collision("F")==null&&NativeShortcutGuard.Collision("G")=="油漆桶","native key changes invalidate cached collision map immediately");
  KeyboardConfiguration.Keys.Clear();HookMethods.TestBindingsChanged();
  GameAccess.Ready=GameAccess.Idle=true;GameAccess.Typing=false;owner.OverUi=false;
  void Tap(bool control=false){foreach(var k in Keyboard.current.allKeys)k.isPressed=false;KeyboardInput.FocusChanged();Time.frameCount++;if(control)InputSystem.Emit(Key.LeftCtrl,true);InputSystem.Emit(Key.J,true);InputSystem.Emit(Key.J,false);if(control)InputSystem.Emit(Key.LeftCtrl,false);InputSystem.AfterUpdate();KeyboardInput.BeginFrame();}
  owner.Settings.BrushWheel=false;DrawModule.BrushSize.Value=50;Tap();owner.ProcessBrushSlots();check(DrawModule.BrushSize.Value==50,"disabled quick-brush master also disables preset keys");
  owner.Settings.BrushWheel=true;owner.Settings.BrushSlots[0]=4;Tap();owner.ProcessBrushSlots();check(DrawModule.BrushSize.Value==4,"enabled quick-brush master applies preset once");
  DrawModule.BrushSize.Value=60;Tap(true);owner.ProcessBrushSlots();check(owner.Settings.BrushSlots[0]==60&&DrawModule.BrushSize.Value==60,"Ctrl preset save cannot also apply the old size");
  KeyboardConfiguration.Keys[KeyboardConfiguration.ShortcutType.Brush]=new ComplexInput{KeyCode=Key.J};HookMethods.TestBindingsChanged();DrawModule.BrushSize.Value=25;Tap();owner.ProcessBrushSlots();check(DrawModule.BrushSize.Value==25,"native key remapping to J prevents simultaneous brush preset action");
  KeyboardConfiguration.Keys.Clear();HookMethods.TestBindingsChanged();GameAccess.Ready=GameAccess.Idle=false;KeyboardInput.FocusChanged();
 }
}
