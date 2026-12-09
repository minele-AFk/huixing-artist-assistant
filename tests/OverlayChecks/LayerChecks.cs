using System;using System.Reflection;using Huixing.Artist;using UnityEngine;using UnityEngine.UI;using UnityEngine.InputSystem;
static class LayerChecks
{
 internal static void Run(Action<bool,string> check,ArtistPlugin owner,OverlayPanel overlay,string output)
 {
  ArtistPlugin.Instance=owner;owner.Menu=false;owner.Overlay=overlay;owner.Settings.Layers=owner.Settings.LayerWindow=owner.Settings.DigitLayers=true;owner.Settings.LayerMinimized=false;owner.Settings.ReverseLayers=false;
  GameAccess.Module=new LayerDrawModule();GameAccess.Ready=GameAccess.Idle=true;GameAccess.Typing=false;owner.OverUi=false;
  var fields=BindingFlags.Instance|BindingFlags.NonPublic;
  var panel=(GameObject)typeof(OverlayPanel).GetField("layerPanel",fields).GetValue(overlay);
  var restore=(GameObject)typeof(OverlayPanel).GetField("layerRestore",fields).GetValue(overlay);
  void Tap(Key key){Time.frameCount++;InputSystem.Emit(key,true);InputSystem.Emit(key,false);InputSystem.AfterUpdate();KeyboardInput.BeginFrame();}
  void Plain(){foreach(var k in Keyboard.current.allKeys)k.isPressed=false;KeyboardInput.FocusChanged();}
  Plain();overlay.Update();check(panel.activeSelf&&!restore.activeSelf,"expanded layer window has no duplicate restore button");
  Program.Render(panel,System.IO.Path.Combine(output,"layer-expanded.png"));
  var close=panel.GetComponentsInChildren<Button>(false)[0];close.onClick.Invoke();overlay.Update();
  check(!panel.activeSelf&&restore.activeSelf&&owner.Settings.LayerMinimized,"collapsing layer window leaves a clickable restore entry");
  Program.Render(restore,System.IO.Path.Combine(output,"layer-minimized.png"));
  var drag=restore.GetComponent<OverlayDrag>();var fullRect=(RectTransform)panel.transform;var compactRect=(RectTransform)restore.transform;var canvas=drag.Canvas;
  var before=fullRect.anchoredPosition;float scale=canvas.scaleFactor;
  var motion=new UnityEngine.EventSystems.PointerEventData(null){delta=new Vector2(-45*scale,-30*scale)};
  drag.OnBeginDrag(motion);drag.OnDrag(motion);overlay.Update();
  check(Math.Abs(compactRect.anchoredPosition.x-before.x+45)<.01f&&Math.Abs(compactRect.anchoredPosition.y-before.y+30)<.01f,"compact layer drag survives the next production UI update and respects scale");
  drag.OnEndDrag(motion);check(!motion.eligibleForClick&&owner.Settings.LayerMinimized,"releasing a compact drag cannot also activate expand click");
  var canvasSize=((RectTransform)canvas.transform).rect.size;
  fullRect.anchoredPosition=new Vector2(-1,-1);drag.OnEndDrag(motion);overlay.Update();
  check(Math.Abs(fullRect.anchoredPosition.x+compactRect.rect.width)<.01f,"compact entry can reach right edge using its own width");
  restore.GetComponent<Button>().onClick.Invoke();overlay.Update();check(panel.activeSelf&&!owner.Settings.LayerMinimized&&!restore.activeSelf,"restore entry reopens layers without opening settings");
  check(Math.Abs(fullRect.anchoredPosition.x+fullRect.rect.width)<.01f,"expanding near right edge keeps complete layer panel on screen");
  owner.ToggleLayerWindow();overlay.Update();motion.delta=new Vector2(-30*scale,-10*scale);drag.OnBeginDrag(motion);drag.OnDrag(motion);drag.OnEndDrag(motion);var dragged=fullRect.anchoredPosition;
  restore.GetComponent<Button>().onClick.Invoke();overlay.Update();check(Math.Abs(fullRect.anchoredPosition.x-dragged.x)<.01f&&Math.Abs(fullRect.anchoredPosition.y-dragged.y)<.01f,"expanded panel follows dragged compact entry position");
  owner.Settings.LayerWindow=true;owner.Settings.LayerMinimized=false;overlay.Update();check(panel.activeSelf&&!restore.activeSelf,"layer window is visibly expanded before keyboard collapse test");owner.Settings.LayerWindow=false;owner.Settings.LayerMinimized=false;overlay.Update();check(restore.activeSelf&&!panel.activeSelf,"disabled layer-window display still offers compact restore while master is on");
  Tap(Key.Backquote);owner.ProcessLayerShortcuts();overlay.Update();check(panel.activeSelf&&owner.Settings.LayerWindow&&!owner.Settings.LayerMinimized,"backquote restores both hidden display and minimized state");
  int saves=owner.Saves;Tap(Key.Backquote);owner.ProcessLayerShortcuts();overlay.Update();check(restore.activeSelf&&owner.Saves>saves,"keyboard collapse persists state and retains restore entry");
  GameAccess.Idle=false;owner.EditingBusy=true;Tap(Key.Backquote);owner.ProcessLayerShortcuts();check(!owner.Settings.LayerMinimized,"layer window can expand while geometry is processing");owner.EditingBusy=false;GameAccess.Idle=true;
  foreach(var key in new[]{Key.Digit1,Key.Digit2,Key.Digit3})
  {
   Plain();Tap(key);int index=(int)key-(int)Key.Digit1;int queried=index;
   check(!HookMethods.TestPalette(ref queried)&&queried==-1,"native color shortcut is suppressed before layer handler for "+key);
   owner.ProcessLayerShortcuts();check(GameAccess.Module.SelectedLayer==2-index,"plain digit selects corresponding layer: "+key);
   queried=index;check(!HookMethods.TestPalette(ref queried),"native color shortcut is still suppressed after layer handler: "+key);
  }
  owner.Settings.ReverseLayers=true;Plain();Tap(Key.Digit1);owner.ProcessLayerShortcuts();check(GameAccess.Module.SelectedLayer==0,"reverse-layer numbering retains exclusive digit ownership");owner.Settings.ReverseLayers=false;
  foreach(var key in new[]{Key.Digit1,Key.Digit2,Key.Digit3})
  {
   Plain();InputSystem.Emit(Key.LeftAlt,true);Tap(key);int index=(int)key-(int)Key.Digit1;int color=index;int layer=GameAccess.Module.SelectedLayer;
   check(HookMethods.TestPalette(ref color)&&color==index,"expanded window gives Alt+digit to native color: "+key);
   owner.ProcessLayerShortcuts();check(GameAccess.Module.SelectedLayer==layer,"Alt+digit cannot also select a layer: "+key);
   Plain();Time.frameCount++;InputSystem.Emit(Key.LeftAlt,true);InputSystem.Emit(key,true);InputSystem.Emit(key,false);InputSystem.Emit(Key.LeftAlt,false);InputSystem.AfterUpdate();
   color=index;check(HookMethods.TestPalette(ref color),"native-first reader remembers Alt after same-update release: "+key);
   owner.ProcessLayerShortcuts();check(GameAccess.Module.SelectedLayer==layer,"native-first snapshot survives assistant processing: "+key);
   Plain();Time.frameCount++;InputSystem.Emit(Key.LeftAlt,true);InputSystem.Emit(key,true);InputSystem.Emit(key,false);InputSystem.Emit(Key.LeftAlt,false);InputSystem.AfterUpdate();KeyboardInput.BeginFrame();
   owner.ProcessLayerShortcuts();color=index;check(HookMethods.TestPalette(ref color)&&GameAccess.Module.SelectedLayer==layer,"assistant-first fast chord only changes native color: "+key);
  }
  Plain();Tap(Key.Digit2);int ordinary=1;check(!HookMethods.TestPalette(ref ordinary),"plain digit immediately after Alt release returns to layer selection");owner.ProcessLayerShortcuts();check(GameAccess.Module.SelectedLayer==1,"released Alt does not leak into next digit");
  Plain();Time.frameCount++;InputSystem.Emit(Key.Digit3,true);InputSystem.Emit(Key.Digit3,false);InputSystem.AfterUpdate();ordinary=2;check(!HookMethods.TestPalette(ref ordinary),"native-first fast plain digit still belongs exclusively to layers");owner.ProcessLayerShortcuts();check(GameAccess.Module.SelectedLayer==0,"assistant sees native-first plain press without consuming snapshot twice");
  void HiddenDigits(string reason)
  {
   foreach(var key in new[]{Key.Digit1,Key.Digit2,Key.Digit3})
   {Plain();Tap(key);int color=(int)key-(int)Key.Digit1;int layer=GameAccess.Module.SelectedLayer;check(HookMethods.TestPalette(ref color),"native digits restored when "+reason+": "+key);owner.ProcessLayerShortcuts();check(GameAccess.Module.SelectedLayer==layer,"hidden layers cannot consume digit when "+reason+": "+key);}
  }
  owner.Settings.LayerMinimized=true;HiddenDigits("collapsed");owner.Settings.LayerMinimized=false;
  owner.Settings.LayerWindow=false;HiddenDigits("display disabled");owner.Settings.LayerWindow=true;
  owner.View.Immersed=true;owner.Settings.HidePanels=true;HiddenDigits("immersive mode hides panels");owner.View.Immersed=false;
  owner.Settings.DigitLayers=false;HiddenDigits("digit selection disabled");owner.Settings.DigitLayers=true;
  owner.Overlay=null;HiddenDigits("overlay unavailable");owner.Overlay=overlay;
  // Actually exercise a close/open transition with a fresh press in each state.
  Plain();Tap(Key.Digit1);owner.ProcessLayerShortcuts();owner.ToggleLayerWindow();Plain();Tap(Key.Digit2);int closedColor=1;int closedLayer=GameAccess.Module.SelectedLayer;check(HookMethods.TestPalette(ref closedColor),"first digit after close immediately returns to native color");owner.ProcessLayerShortcuts();check(GameAccess.Module.SelectedLayer==closedLayer,"first closed-window digit does not change layer");
  owner.ToggleLayerWindow();Plain();Tap(Key.Digit3);int reopened=2;check(!HookMethods.TestPalette(ref reopened),"reopening reclaims plain digit for layer selection");owner.ProcessLayerShortcuts();check(GameAccess.Module.SelectedLayer==0,"reopened window selects expected layer");
  int fourth=3;check(HookMethods.TestPalette(ref fourth)&&fourth==3,"native palette slots 4 through 9 are untouched");
  void PassThrough(string reason){Time.frameCount++;int i=0;check(HookMethods.TestPalette(ref i)&&i==0,"native palette returns control when "+reason);}
  owner.Settings.DigitLayers=false;PassThrough("digit layers disabled");owner.Settings.DigitLayers=true;
  owner.Settings.Layers=false;PassThrough("layer master disabled");overlay.Update();check(!restore.activeSelf&&!panel.activeSelf,"turning off layer master hides both layer surfaces");owner.Settings.Layers=true;
  GameAccess.Ready=false;PassThrough("canvas not editable");GameAccess.Ready=true;GameAccess.Module=new DrawModule();PassThrough("canvas lacks layers");GameAccess.Module=new LayerDrawModule();
  GameAccess.Typing=true;PassThrough("typing");int selected=GameAccess.Module.SelectedLayer;Tap(Key.Digit1);owner.ProcessLayerShortcuts();check(GameAccess.Module.SelectedLayer==selected,"typing never selects a layer");GameAccess.Typing=false;
  owner.Recording="menu";PassThrough("recording a shortcut");owner.Recording=null;owner.OverUi=true;Plain();Tap(Key.Digit1);int hover=0;check(!HookMethods.TestPalette(ref hover),"hovering layer UI still permits layer selection");owner.OverUi=false;
  GameAccess.Idle=false;PassThrough("drawing or processing is busy");GameAccess.Idle=true;
  Application.isFocused=false;PassThrough("game is unfocused");Application.isFocused=true;
  foreach(var modifier in new[]{Key.LeftCtrl,Key.LeftShift,Key.LeftAlt})
  {Plain();InputSystem.Emit(modifier,true);Tap(Key.Digit1);PassThrough("modifier "+modifier+" is held");selected=GameAccess.Module.SelectedLayer;owner.ProcessLayerShortcuts();check(GameAccess.Module.SelectedLayer==selected,"modified number never selects a layer: "+modifier);}
  Plain();Tap(Key.Digit1);GameAccess.Idle=false;int allowed=0;check(HookMethods.TestPalette(ref allowed),"native-first shortcut is allowed when line was still active");
  GameAccess.Idle=true;selected=GameAccess.Module.SelectedLayer;owner.ProcessLayerShortcuts();check(GameAccess.Module.SelectedLayer==selected,"later line completion cannot make the same key both color and layer");
  Plain();Tap(Key.Digit3);owner.ProcessLayerShortcuts();GameAccess.Idle=false;int claimed=2;check(!HookMethods.TestPalette(ref claimed),"layer-first claim still suppresses native color if edit state changes within frame");GameAccess.Idle=true;
  Plain();owner.Settings.Keys["layers"]="X";owner.Settings.LayerWindow=false;Tap(Key.X);owner.ProcessLayerShortcuts();check(owner.Settings.LayerWindow&&!owner.Settings.LayerMinimized,"rebound layer shortcut can reopen a hidden window");owner.Settings.Keys["layers"]="Backquote";
  Plain();GameAccess.Ready=GameAccess.Idle=false;ModeInputChecks.Run(check,owner,overlay);
 }
}
