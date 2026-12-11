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
    internal static partial class GameAccess
    {
        internal static bool ComicTextTool(DrawModule module)
            => module.ActiveDrawTool==DrawModule.DrawTool.NormalBubble||module.ActiveDrawTool==DrawModule.DrawTool.AnnouncementBubble||
               module.ActiveDrawTool==DrawModule.DrawTool.CaptionBubble||module.ActiveDrawTool==DrawModule.DrawTool.ThoughtBubble||
               module.ActiveDrawTool==DrawModule.DrawTool.FreeTextBubble;
        internal static DrawModule Module=>DrawModule.DrawModuleInstance;
        static readonly System.Reflection.PropertyInfo LineParent = AccessTools.Property(typeof(DrawModule), "LineParent");
        internal static RectTransform InkParent(DrawModule module)=>(RectTransform)LineParent.GetValue(module, null);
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
        internal static bool Ready=>Module!=null&&Module.isActiveAndEnabled&&Module.CanDraw()&&!Module.HasSubmitted&&!Module.IsPixelArt&&Module.DrawSurface!=null&&Module.DrawSurface.IsInitialised&&ModeCanDraw(Module);
        internal static bool Typing
        {
            get
            {
                if(IngameChat.Instance!=null&&IngameChat.Instance.ChatIsSelected)return true;
                return InputOwnership.IsTextInputFocused(EventSystem.current?.currentSelectedGameObject);
            }
        }
        internal static bool RepairStaleInputSelection()=>InputOwnership.RepairStaleSelection();
        internal static bool SelectedUiActive
        {
            get
            {
                var selected=EventSystem.current?.currentSelectedGameObject;
                return selected!=null&&selected.activeInHierarchy;
            }
        }
        internal static bool Idle=>Ready&&!(ArtistPlugin.Instance?.EditingBusy??false)&&!HasLiveStroke(Module);
        static bool HasLiveStroke(DrawModule module)
            =>LiveLine.GetValue(module) is DrawableLine line&&line!=null||
              LiveShape.GetValue(module) is DrawableShape shape&&shape!=null&&shape.ShapeCreator!=null&&!shape.ShapeCreator.Finished;
        internal static string LayerWaitReason(bool clear=false)
        {
            if(!Ready||!SupportsLayers)return "当前画布不支持图层操作";
            var owner=ArtistPlugin.Instance;
            if(owner?.AdapterBusy??false)return "请先暂停自动绘画";
            if(owner?.Captures?.Replaying??false)return "快照处理中";
            if(HasLiveStroke(Module))return "请先结束当前笔画或形状";
            if(owner!=null&&(owner.Work.LayerChangesBlocked||clear&&owner.Work.Busy))return owner.Work.Progress;
            return "";
        }
        internal static bool CanChangeLayer=>LayerWaitReason()=="";
        internal static void RequireLayerChange(bool clear=false)
        {
            var reason=LayerWaitReason(clear);
            if(reason!="")throw new InvalidOperationException(reason);
        }
        internal static Vector2 Pointer=>Mouse.current==null?Vector2.zero:Mouse.current.position.ReadValue();
        internal static bool Visible(int layer)
        {
            var m=Module as LayerDrawModule;if(m==null)return ModeLayers.Visible(layer);
            return (bool)AccessTools.Method(typeof(LayerDrawModule),"IsLayerVisible").Invoke(m,new object[]{layer});
        }
        internal static void SetVisible(int layer,bool visible)
        {
            RequireLayerChange();
            var m=Module as LayerDrawModule;if(m==null){ModeLayers.SetVisible(layer,visible);return;}
            var hub=NativeLayers;
            if(hub!=null&&hub.GetLayerVisible(layer)!=visible)
            {
                int previous=m.SelectedLayer;SelectLayer(layer);var buttons=(LayerButton_Simple[])AccessTools.Field(typeof(LayerToolHub),"LayerButtons").GetValue(hub);buttons[layer].ToggleVisibility();if(previous!=layer)SelectLayer(previous);if(ArtistPlugin.Instance!=null)ArtistPlugin.Instance.DrawingRevision++;return;
            }
            var values=Enumerable.Range(0,m.TotalLayers).ToDictionary(i=>i,i=>Visible(i));values[layer]=visible;m.SetLayersVisible(values);
            if(ArtistPlugin.Instance!=null)ArtistPlugin.Instance.DrawingRevision++;
        }
        internal static void SelectLayer(int layer)
        {
            RequireLayerChange();var m=Module as LayerDrawModule;
            if(m==null&&ModeLayers.Ensure(Module)){ModeLayers.SetLayer(Module,layer);return;}
            if(m==null||layer<0||layer>=m.TotalLayers)throw new InvalidOperationException("当前画布没有这个图层");
            var hub=NativeLayers;if(hub==null){m.SetLayer(layer);return;}
            var buttons=(LayerButton_Simple[])AccessTools.Field(typeof(LayerToolHub),"LayerButtons").GetValue(hub);buttons[layer].SelectLayer();if(m.SelectedLayer!=layer)hub.ForwardSelectLayer(layer);
        }
        internal static List<LineInformation> Lines(bool normalized=false)
        {
            var m=Module as LayerDrawModule;
            if(m!=null)return m.GetDrawingAsLineInfo(false,normalized,false);
            // Comic exports also include speech bubbles and use panel-local
            // coordinates. Snapshots carry only editable ink.
            if(Module is ComicDrawModule comic)
            {
                var parent=InkParent(comic);
                return Owned(comic).Where(e=>e!=null&&!e.IsMarkedAsDeleted&&e.transform.IsChildOf(parent))
                    .Select(e=>normalized?NativeGeometry.CaptureComicInk(e,parent):e.ToLineInformation(false,false))
                    .Where(row=>row!=null).ToList();
            }
            // A capture keeps hidden ink and visibility separately. The game's
            // final export still uses its own visible-only implementation.
            if(ModeLayers.Supported(Module))return Owned(Module).Where(e=>e!=null&&!e.IsMarkedAsDeleted).Select(e=>e.ToLineInformation(false,normalized)).Where(row=>row!=null).ToList();
            return Module.GetDrawingAsLineInfo(false,normalized);
        }
        internal static bool InkBelongsToCanvas(DrawModule module,DrawableElement element)
            => !(module is ComicDrawModule)||element.transform.IsChildOf(InkParent(module));

        // Comic's synchronized clear is a whole-panel operation that also
        // clears bubbles on peers. Reset only our ink in the current panel.
        internal static void ClearForArtwork(DrawModule module)
        {
            if(module is ComicDrawModule)
            {
                var parent=InkParent(module);
                foreach(var element in Owned(module).Where(e=>e!=null&&e.transform.IsChildOf(parent)).ToArray())
                {
                    if(!element.IsMarkedAsDeleted)module.TrackLineDeleteAndForward(element);
                    Owned(module).Remove(element);
                    UnityEngine.Object.Destroy(element.gameObject);
                }
            }
            else
            {
                module.ExecuteClearRequestFromUser(DrawingToolTrigger.System);
                module.ClearCanvas();
                if(module is SyncDrawModule)
                    ((System.Collections.IDictionary)AccessTools.Field(typeof(SyncDrawModule),"CurrentLines").GetValue(module)).Clear();
            }
            module.UndoSystem.Reset();
        }
        internal static bool CanRequestFill
        {
            get
            {
                var owner=ArtistPlugin.Instance;
                return Ready&&!HasLiveStroke(Module)&&!(owner?.AdapterBusy??false)&&
                    !(owner?.Captures?.Replaying??false)&&
                    (!SupportsLayers||Visible(Module.SelectedLayer));
            }
        }
        internal static void FillAt(Vector2 world,Color color)
        {
            if(!CanRequestFill)throw new InvalidOperationException("当前画布不可填色，或还有未结束的笔画");
            var m=Module;var previous=m.GetState();
            try{m.SetRGBColor(color,false,true,true,false);if(!ArtistPlugin.Instance.Work.Fill(m,world))AccessTools.Method(typeof(DrawModule),"CreateNewFill",new[]{typeof(Vector2)}).Invoke(m,new object[]{world});}
            finally{m.SetRGBColor(previous.RGBColor,true,false,false,false,true);}
        }
        internal static void SetBrush(int size)
        {
            if(!Ready)return;DrawModule.BrushSize.Value=Settings.Clamp(size,1,99);BrushRange.Sync(DrawModule.BrushSize.Value);
        }
        internal static string Mode=>Module==null?"none":Module.GetType().Name+":"+(Module is BattleRoyalDrawModule battle&&battle.InLobbyMode?"Practice":Module.SpecialMode.ToString());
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
            AccessTools.Method(typeof(DrawModule),"CreateNewShape",new[]{typeof(Vector2)}).Invoke(m,new object[]{outline[0]});
            var shape=(DrawableShape)LiveShape.GetValue(m);
            if(shape==null)throw new InvalidOperationException("游戏没有创建形状");
            shape.ShapeCreator.enabled=false;outline.Add(outline[outline.Count-1]);shape.Polygon.SetPoints(outline);
            shape.OutlinePolyLine.enabled=false;shape.ShapeCreator.FinishShape();
            }
            finally{m.SetRGBColor(original,true,false,false,false,true);}
        }
    }
}
