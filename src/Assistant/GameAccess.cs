using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using TMPro;

namespace Huixing.Artist
{
    internal static class GameAccess
    {
        internal static DrawModule Module=>DrawModule.DrawModuleInstance;
        internal static readonly System.Reflection.FieldInfo LiveLine=AccessTools.Field(typeof(DrawModule),"LineInProgress");
        internal static readonly System.Reflection.FieldInfo LiveShape=AccessTools.Field(typeof(DrawModule),"ShapeInProgress");
        static readonly System.Reflection.FieldInfo InputMode=AccessTools.Field(typeof(DrawInput),"LastInputMode");
        internal static bool UsingPen=>InputMode?.GetValue(null)?.ToString()=="Pen";
        static LayerDrawModule hubModule;static LayerToolHub layerHub;
        static LayerToolHub NativeLayers
        {
            get
            {
                var m=Module as LayerDrawModule;if(m==null)return null;
                if(hubModule!=m||layerHub==null){hubModule=m;layerHub=UnityEngine.Object.FindObjectsByType<LayerToolHub>(FindObjectsInactive.Include,FindObjectsSortMode.None).FirstOrDefault(h=>ReferenceEquals(AccessTools.Field(typeof(LayerToolHub),"DrawModule").GetValue(h),m));}
                return layerHub;
            }
        }
        internal static bool Ready=>Module!=null&&Module.isActiveAndEnabled&&Module.CanDraw()&&!Module.HasSubmitted&&!Module.IsPixelArt&&Module.DrawSurface!=null&&Module.DrawSurface.IsInitialised;
        internal static bool Typing
        {
            get
            {
                if(IngameChat.Instance!=null&&IngameChat.Instance.ChatIsSelected)return true;
                var selected=EventSystem.current?.currentSelectedGameObject;
                return selected!=null&&((selected.GetComponent<TMP_InputField>()?.isFocused??false)||(selected.GetComponent<UnityEngine.UI.InputField>()?.isFocused??false));
            }
        }
        internal static bool Idle=>Ready&&!(ArtistPlugin.Instance?.EditingBusy??false)&&LiveLine.GetValue(Module)==null&&(Module.GetState().ShapeInProgress==null||Module.GetState().ShapeInProgress.ShapeCreator.Finished);
        internal static Vector2 Pointer=>Mouse.current==null?Vector2.zero:Mouse.current.position.ReadValue();
        internal static bool KeyHeld(string name)
        {
            if(Keyboard.current==null)return false;
            var parts=name.Split('+');Key key;if(!Enum.TryParse(parts.Last(),true,out key))return false;
            return Keyboard.current[key].isPressed&&(parts.Length==1||(parts[0]=="Ctrl"?Ctrl:Shift));
        }
        internal static bool KeyDown(string name)
        {
            return KeyboardInput.Buffer.Down(name);
        }
        internal static bool Ctrl=>Keyboard.current!=null&&(Keyboard.current.leftCtrlKey.isPressed||Keyboard.current.rightCtrlKey.isPressed)||KeyboardInput.Buffer.Frame.Any(p=>p.Control);
        internal static bool Shift=>Keyboard.current!=null&&(Keyboard.current.leftShiftKey.isPressed||Keyboard.current.rightShiftKey.isPressed)||KeyboardInput.Buffer.Frame.Any(p=>p.Shift);
        internal static bool Visible(int layer)
        {
            var m=Module as LayerDrawModule;if(m==null)return true;
            return (bool)AccessTools.Method(typeof(LayerDrawModule),"IsLayerVisible").Invoke(m,new object[]{layer});
        }
        internal static void SetVisible(int layer,bool visible)
        {
            var m=Module as LayerDrawModule;if(m==null)throw new InvalidOperationException("当前画布不支持图层");
            if(!Idle)throw new InvalidOperationException("请先结束笔画，或等待当前几何 / 快照处理完成");
            var hub=NativeLayers;
            if(hub!=null&&hub.GetLayerVisible(layer)!=visible)
            {
                int previous=m.SelectedLayer;SelectLayer(layer);var buttons=(LayerButton_Simple[])AccessTools.Field(typeof(LayerToolHub),"LayerButtons").GetValue(hub);buttons[layer].ToggleVisibility();if(previous!=layer)SelectLayer(previous);return;
            }
            var values=Enumerable.Range(0,m.TotalLayers).ToDictionary(i=>i,i=>Visible(i));values[layer]=visible;m.SetLayersVisible(values);
            if(ArtistPlugin.Instance!=null)ArtistPlugin.Instance.DrawingRevision++;
        }
        internal static void SelectLayer(int layer)
        {
            if(!Idle)throw new InvalidOperationException("请先结束笔画，或等待当前几何 / 快照处理完成");var m=Module as LayerDrawModule;
            if(m==null||layer<0||layer>=m.TotalLayers)throw new InvalidOperationException("当前画布没有这个图层");
            var hub=NativeLayers;if(hub==null){m.SetLayer(layer);return;}
            var buttons=(LayerButton_Simple[])AccessTools.Field(typeof(LayerToolHub),"LayerButtons").GetValue(hub);buttons[layer].SelectLayer();if(m.SelectedLayer!=layer)hub.ForwardSelectLayer(layer);
        }
        internal static List<LineInformation> Lines(bool normalized=false)
        {
            var m=Module as LayerDrawModule;
            return m!=null?m.GetDrawingAsLineInfo(false,normalized,false):Module.GetDrawingAsLineInfo(false,normalized);
        }
        internal static void FillAt(Vector2 world,Color color)
        {
            if(!Idle)throw new InvalidOperationException("当前画布不可填色，或还有未结束的笔画");
            var m=Module;var previous=m.GetState();
            try{m.SetRGBColor(color,false,true,true,false);if(!ArtistPlugin.Instance.Work.Fill(m,world))AccessTools.Method(typeof(DrawModule),"CreateNewFill").Invoke(m,new object[]{world});}
            finally{m.SetRGBColor(previous.RGBColor,true,false,false,false,true);}
        }
        internal static void SetBrush(int size)
        {
            if(!Ready)return;DrawModule.BrushSize.Value=Settings.Clamp(size,1,99);
        }
        internal static string Mode=>Module==null?"none":Module.GetType().Name+":"+Module.SpecialMode;
        internal static void Recycle(string path)
        {
            Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(path,Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin,Microsoft.VisualBasic.FileIO.UICancelOption.ThrowException);
        }
        internal static ObservableCollection<DrawableElement> Owned(DrawModule m)=>(ObservableCollection<DrawableElement>)AccessTools.Field(typeof(DrawModule),"CreatedDrawablesByMe").GetValue(m);
        internal static void SubmitShape(List<Vector2> outline,Color strokeColor)
        {
            var m=Module;if(outline.Count<3||m==null)return;
            var original=m.GetState().RGBColor;
            try
            {
            m.SetRGBColor(strokeColor,false,true,true,false,true);
            AccessTools.Method(typeof(DrawModule),"CreateNewShape").Invoke(m,new object[]{outline[0]});
            var shape=(DrawableShape)LiveShape.GetValue(m);
            if(shape==null)throw new InvalidOperationException("游戏没有创建形状");
            shape.ShapeCreator.enabled=false;outline.Add(outline[outline.Count-1]);shape.Polygon.SetPoints(outline);
            shape.OutlinePolyLine.enabled=false;shape.ShapeCreator.FinishShape();
            }
            finally{m.SetRGBColor(original,true,false,false,false,true);}
        }
    }
}
