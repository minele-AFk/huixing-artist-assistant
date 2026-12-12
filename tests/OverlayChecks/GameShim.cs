using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
public class DrawModule{public static Counter BrushSize=new Counter();public int SelectedLayer=1;public void ExecuteClear(DrawingToolTrigger t,bool b){}public void SetRGBColor(Color c){}public bool GetWorldCoordsIfOverDrawSurface(out Vector2 world){world=Vector2.zero;return false;}}
public class Counter{public int Value=10;}
public class ComplexInput{public bool Empty,IsMouseInput;public UnityEngine.InputSystem.Key KeyCode;}
public static class KeyboardConfiguration{public enum ShortcutType{Brush,FillTool,ShapeTool,DropperTool,Eraser,MultiEraser,EraseAll,SetBGColor,Chat,UndoStroke,RedoStroke,IncreaseBrushSize,DecreaseBrushSize,PALineTool,ContentModeration}public static Dictionary<ShortcutType,ComplexInput> Keys=new Dictionary<ShortcutType,ComplexInput>();public static int Reads;public static ComplexInput CurrentSetKey(ShortcutType key){Reads++;return Keys.TryGetValue(key,out var value)?value:null;}}
public class ChainDrawModule:DrawModule{}public class SyncDrawModule:DrawModule{}public class MLDrawModule:DrawModule{}public static class MenuGameSettings_D{public static PressureFlag UsePenPressure=new PressureFlag();}public class PressureFlag{public bool Value;}
public class LayerDrawModule:DrawModule{}public class LobbyDrawModule:LayerDrawModule{}public enum DrawingToolTrigger{Button}
namespace Huixing.Artist
{
 internal static class DrawingHooks { internal static string LastMousePressure=""; }
 public sealed partial class ArtistPlugin
 {
  internal Settings Settings=new Settings();internal bool Menu=true,MouseThrough,PaletteOpen;internal string Status="就绪",Recording,title="今日的灵感",skinPath="",Root="inert";
  internal static ArtistPlugin Instance;internal bool Compatible=true,OverUi;
  internal OverlayPanel Overlay;internal Color? DragColor;internal DrawModule DragModule;internal bool DragReleased,EditingBusy;
  internal ViewShim View=new ViewShim();internal CaptureShim Captures=new CaptureShim();internal SkinShim Skins=new SkinShim();
  internal HashSet<string> selected=new HashSet<string>();internal List<SkinEntry> onlineSkins=new List<SkinEntry>();internal List<string> Hooks=new List<string>();internal int Saves;
  internal void Run(Action a)=>a();internal void SaveSoon(){Saves++;}internal void Notice(string s){Status=s;}internal void FetchSkins(){}internal void DownloadSkin(SkinEntry e){}internal string KeyLabel(string key)=>key=="Backquote"?"反引号":key;
  internal bool BeginColorDrag(ColorDrag source,Color color){DragColor=color;return true;}internal void EndColorDrag(ColorDrag source,Vector2 position){}
  internal void TogglePalette(){PaletteOpen=!PaletteOpen;}internal WorkShim Work=new WorkShim();
  internal static bool LoadPng(Texture2D t,byte[] b){t.Data=b;return true;}
 }
 internal static partial class GameAccess
 {internal static bool SupportsLayers=>Module is LayerDrawModule||Module is ChainDrawModule||Module is SyncDrawModule||Module is MLDrawModule;internal static void ClearLayer(int layer){SelectLayer(layer);Module.ExecuteClear(DrawingToolTrigger.Button,true);}internal static DrawModule Module=new DrawModule();internal static bool Ready=false,Idle=false,Typing=false;internal static bool CanChangeLayer=>Idle;internal static string Mode="inert";internal static Vector2 Pointer=Vector2.zero;internal static void SetBrush(int size){DrawModule.BrushSize.Value=size;}internal static bool FailSelect;internal static int LayerSelections;internal static void SelectLayer(int i){if(FailSelect)throw new Exception("synthetic layer error");Module.SelectedLayer=i;LayerSelections++;}internal static void SetVisible(int i,bool v){}internal static bool Visible(int i)=>true;internal static void FillAt(Vector2 p,Color c){}}
 internal static partial class HookMethods{static ArtistPlugin P=>ArtistPlugin.Instance;internal static void TestBindingsChanged()=>BindingsChanged();internal static bool TestPalette(ref int index){bool result=true;PaletteShortcut(ref result,ref index);return result;}}
 internal class ViewShim{internal bool Immersed,FullScreen,FullScreenWanted;internal void ZoomAt(float f,Vector2 p){}internal void SetImmersive(bool b,Settings s){Immersed=b;}internal void Reset(){}}
 internal class CaptureShim{internal bool Replaying;internal string ReplayProgress="",Root="inert";internal string[] Files=new string[0];internal void CancelReplay(){}internal void Capture(string title){}internal void BeginCapture(string title){}internal void Refresh(){}internal void Delete(HashSet<string> s){}internal string Name(string p)=>System.IO.Path.GetFileNameWithoutExtension(p);internal void Replay(string f){}}
 internal class WorkShim{internal bool Busy;internal string Progress="";internal void AbortAll(){Busy=false;}}
 internal class SkinShim{internal Dictionary<string,Theme> Themes=new Dictionary<string,Theme>();internal string[] Errors=new string[0];internal string Root="inert";internal void Import(string path){}internal void Refresh(){}}
 internal class SkinEntry{internal string Name;}
}

namespace Huixing.Artist{internal static class ModeLayers{internal static void Tick(){}}}
