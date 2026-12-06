using System;
using Huixing.Artist;
using UnityEngine;
using UnityEngine.InputSystem;

static class InputChecks
{
 internal static void Run(Action<bool,string> check,ArtistPlugin owner,OverlayPanel overlay,string output)
 {
  Application.isFocused=true;Keyboard.current=new Keyboard();KeyboardInput.Initialize();
  InputSystem.Emit(Key.RightShift,true);InputSystem.Emit(Key.RightShift,false);InputSystem.AfterUpdate();Time.frameCount++;KeyboardInput.BeginFrame();
  check(KeyboardInput.Buffer.Down("RightShift"),"production keyboard reader preserves first same-update right Shift tap");
  check(MenuShortcut.ShouldToggle(KeyboardInput.Buffer,"RightShift",false,false),"right Shift opens a closed menu");
  check(MenuShortcut.ShouldToggle(KeyboardInput.Buffer,"RightShift",true,true),"right Shift closes an open menu even with focused assistant input");
  owner.Overlay=overlay;owner.Menu=true;check(owner.ProcessMenuShortcut(true)&&!owner.Menu,"production menu handler closes from a native right Shift event");overlay.Update();
  var panel=(GameObject)overlay.GetType().GetField("main",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(overlay);
  check(!panel.activeSelf,"native key to production handler hides the actual overlay tree");
  check(!MenuShortcut.ShouldToggle(KeyboardInput.Buffer,"RightShift",false,true),"right Shift does not open while typing in game chat");
  Time.frameCount++;KeyboardInput.BeginFrame();check(!KeyboardInput.Buffer.Down("RightShift"),"native key edge is consumed exactly once");
  InputSystem.Emit(Key.F6,true);InputSystem.AfterUpdate();Time.frameCount++;KeyboardInput.BeginFrame();
  check(MenuShortcut.ShouldToggle(KeyboardInput.Buffer,"RightShift",true,true),"F6 closes menu while input is focused");
  check(MenuShortcut.ShouldToggle(KeyboardInput.Buffer,"J",false,true),"F6 remains available after rebinding and during text editing");
  check(owner.ProcessMenuShortcut(true)&&owner.Menu,"production F6 handler reopens after a focused-field close");overlay.Update();
  Time.frameCount++;KeyboardInput.BeginFrame();check(!KeyboardInput.Buffer.Down("F6"),"holding F6 never repeatedly toggles the menu");
  InputSystem.Emit(Key.F6,false);InputSystem.AfterUpdate();Time.frameCount++;KeyboardInput.BeginFrame();
  InputSystem.Emit(Key.F6,true);InputSystem.Emit(Key.F6,false);InputSystem.AfterUpdate();Time.frameCount++;KeyboardInput.BeginFrame();
  check(KeyboardInput.Buffer.Down("F6"),"releasing and pressing F6 again produces a fresh shortcut edge");
  InputSystem.Emit(Key.F6,false);InputSystem.Emit(Key.LeftCtrl,true);InputSystem.Emit(Key.J,true);InputSystem.Emit(Key.J,false);InputSystem.Emit(Key.LeftCtrl,false);InputSystem.AfterUpdate();Time.frameCount++;KeyboardInput.BeginFrame();
  check(KeyboardInput.Buffer.Down("Ctrl+J"),"modifier state is read from the event payload before device updates");
  Keyboard.current[Key.G].isPressed=true;InputSystem.AfterUpdate();Time.frameCount++;KeyboardInput.BeginFrame();
  check(KeyboardInput.Buffer.Down("G"),"device sampling recovers a key without any action callback or raw event");
  Time.frameCount++;KeyboardInput.BeginFrame();check(!KeyboardInput.Buffer.Down("G"),"event and polling sources do not duplicate held keys");
  Application.isFocused=false;InputSystem.Emit(Key.F6,true);InputSystem.AfterUpdate();Time.frameCount++;KeyboardInput.BeginFrame();
  check(KeyboardInput.Buffer.Frame.Length==0,"unfocused game discards keyboard presses");
  Keyboard.current[Key.F6].isPressed=false;Keyboard.current[Key.G].isPressed=false;Application.isFocused=true;KeyboardInput.FocusChanged();
  Time.frameCount++;KeyboardInput.BeginFrame();
  InputSystem.Emit(Key.RightShift,true);InputSystem.Emit(Key.RightShift,false);InputSystem.AfterUpdate();Time.frameCount++;KeyboardInput.BeginFrame();
  check(KeyboardInput.Buffer.Down("RightShift"),"keyboard reader resumes on first tap after focus returns");
  foreach(var modifier in new[]{Key.LeftCtrl,Key.RightCtrl,Key.LeftShift,Key.RightShift,Key.LeftAlt,Key.RightAlt,Key.LeftMeta,Key.RightMeta})
  {
   foreach(var k in Keyboard.current.allKeys)k.isPressed=false;Application.isFocused=true;KeyboardInput.FocusChanged();Keyboard.current[modifier].isPressed=true;KeyboardInput.FocusChanged();Time.frameCount++;KeyboardInput.BeginFrame();
   check(KeyboardInput.UnconfirmedHeld>0&&!KeyboardInput.Held(modifier),"focus return quarantines stale "+modifier);
   InputSystem.Emit(modifier,false);InputSystem.AfterUpdate();Time.frameCount++;KeyboardInput.BeginFrame();
   check(!KeyboardInput.Held(modifier),"real release clears stale "+modifier);
   InputSystem.Emit(modifier,true);InputSystem.AfterUpdate();Time.frameCount++;KeyboardInput.BeginFrame();
   check(KeyboardInput.Held(modifier),"fresh press after stale release restores "+modifier);
   InputSystem.Emit(modifier,false);InputSystem.AfterUpdate();Time.frameCount++;KeyboardInput.BeginFrame();
  }
  var eventSystem=new UnityEngine.EventSystems.EventSystem();UnityEngine.EventSystems.EventSystem.current=eventSystem;
  var tmpObject=new GameObject("tmp-input",typeof(TMPro.TMP_InputField));var tmp=tmpObject.GetComponent<TMPro.TMP_InputField>();tmp.isFocused=true;
  check(InputOwnership.IsTextInputFocused(tmp)&&InputOwnership.IsTextInputFocused(tmpObject),"visible editable TMP field owns keyboard input");
  tmp.interactable=false;check(!InputOwnership.IsTextInputFocused(tmpObject),"non-interactable TMP field cannot swallow shortcuts");
  tmp.interactable=true;tmp.enabled=false;check(!InputOwnership.IsTextInputFocused(tmpObject),"disabled TMP field cannot swallow shortcuts");
  tmp.enabled=true;tmpObject.SetActive(false);check(!InputOwnership.IsTextInputFocused(tmpObject),"hidden TMP field cannot swallow shortcuts");
  eventSystem.currentSelectedGameObject=tmpObject;check(InputOwnership.RepairStaleSelection()&&eventSystem.currentSelectedGameObject==null,"focus recovery clears a stale hidden text selection");
  var inputParent=new GameObject("input-page");var childTmpObject=new GameObject("child-tmp-input",typeof(TMPro.TMP_InputField));childTmpObject.transform.SetParent(inputParent.transform,false);
  var childTmp=childTmpObject.GetComponent<TMPro.TMP_InputField>();childTmp.isFocused=true;
  check(InputOwnership.IsTextInputFocused(inputParent),"a focused child text field retains input ownership");
  childTmp.isFocused=false;eventSystem.currentSelectedGameObject=inputParent;
  check(InputOwnership.RepairStaleSelection()&&eventSystem.currentSelectedGameObject==null,"focus recovery clears a stale selected page containing an unfocused text child");
  var parent=new GameObject("hidden-parent");var child=new GameObject("child-input",typeof(UnityEngine.UI.InputField));child.transform.SetParent(parent.transform,false);parent.SetActive(false);
  check(!InputOwnership.IsTextInputFocused(child),"inactive parent removes legacy input ownership");
  var buttonObject=new GameObject("ordinary-button",typeof(UnityEngine.UI.Button));eventSystem.currentSelectedGameObject=buttonObject;
  check(!InputOwnership.RepairStaleSelection()&&eventSystem.currentSelectedGameObject==buttonObject,"focus recovery preserves a normal UI button selection");
  foreach(var k in Keyboard.current.allKeys)k.isPressed=false;KeyboardInput.FocusChanged();Time.frameCount++;KeyboardInput.BeginFrame();
  KeyboardInput.Dispose();KeyboardInput.Initialize();InputSystem.Emit(Key.F6,true);InputSystem.Emit(Key.F6,false);InputSystem.AfterUpdate();Time.frameCount++;KeyboardInput.BeginFrame();
  check(KeyboardInput.Buffer.Frame.Length==1,"reinitialization does not duplicate native subscriptions");LayerChecks.Run(check,owner,overlay,output);ShortcutSafetyChecks.Run(check,owner);InputAuditChecks.Run(check,owner,output);KeyboardInput.Dispose();
 }
}
