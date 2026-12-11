using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
namespace Huixing.Artist
{
    public sealed partial class ArtistPlugin
    {
        float UiScale=>Mathf.Clamp(Screen.height/900f,.85f,2.5f)*Settings.UiScale;
        float UiWidth=>Screen.width/UiScale;float UiHeight=>Screen.height/UiScale;
        internal string title="我的画作",Recording;
        internal bool PaletteOpen;
        Color? dragColor;
        ColorDrag dragSource;
        DrawModule dragModule;
        DrawableSurface dragSurface;
        int dragDrawing;
        Vector2? dragRelease;
        internal bool ColorDragActive=>dragColor.HasValue;
        internal readonly HashSet<string> selected=new HashSet<string>();
        internal int DrawingRevision;Font hintFont;
        Rect miniRect
        {
            get{float aspect=View.Minimap==null?16f/9:View.Minimap.width/(float)View.Minimap.height;float width=Mathf.Min(192,120*aspect),height=width/aspect;return new Rect(UiWidth-width-16,UiHeight-height-24,width,height);}
        }
        internal bool OverUi
        {
            get
            {
                if(MouseThrough||Mouse.current==null)return false;
                Vector2 point=GameAccess.Pointer/UiScale;point.y=UiHeight-point.y;
                return (Overlay!=null&&Overlay.PointerOver())||View.Zoom>1&&miniRect.Contains(point);
            }
        }
        void OnGUI()
        {
            if(!Compatible)return;
            var matrix=GUI.matrix;GUI.matrix=Matrix4x4.TRS(Vector3.zero,Quaternion.identity,Vector3.one*UiScale);
            if(hintFont==null)hintFont=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei","SimHei","Arial"},14);
            GUI.skin.font=hintFont;
            if(View.Zoom>1)Minimap();
            if(Settings.Fill&&Settings.FillCursor&&GameAccess.Ready&&GameAccess.Module.ActiveDrawTool==DrawModule.DrawTool.Fill&&!OverUi)
            {var point=GameAccess.Pointer/UiScale;var color=GUI.color;GUI.color=GameAccess.Module.GetActiveColorToUse();GUI.DrawTexture(new Rect(point.x+18,UiHeight-point.y+18,12,12),Texture2D.whiteTexture);GUI.color=color;}
            if(Settings.Fill&&Settings.GapTolerance>0&&GameAccess.Ready&&!View.FullScreen&&!OverUi&&GameAccess.Module.ActiveDrawTool==DrawModule.DrawTool.Fill&&Camera.main!=null)
            {
                var at=GameAccess.Pointer/UiScale;var world=View.ToWorld(GameAccess.Pointer);float width=Mathf.Abs(Camera.main.WorldToScreenPoint(world+Vector2.right*Settings.GapTolerance).x-Camera.main.WorldToScreenPoint(world).x)*View.Zoom/UiScale;
                GUI.DrawTexture(new Rect(at.x+18,UiHeight-at.y+36,Mathf.Max(1,width),2),Texture2D.whiteTexture);GUI.Label(new Rect(at.x+18,UiHeight-at.y+40,170,24),"补缝长度 "+Settings.GapTolerance.ToString("0.###"));
            }
            GUI.matrix=matrix;
        }
        bool ColorDropAllowed=>Compatible&&Settings.Fill&&Settings.DragFill&&!View.FullScreen&&
            Application.isFocused&&Recording==null&&!GameAccess.Typing&&GameAccess.CanRequestFill&&!Work.FillPending;
        internal bool BeginColorDrag(ColorDrag source,Color color)
        {
            if(!ColorDropAllowed||!GameAccess.TryDrawingId(GameAccess.Module,out int drawing))return false;
            dragColor=color;dragSource=source;dragModule=GameAccess.Module;dragSurface=dragModule.DrawSurface;
            dragDrawing=drawing;dragRelease=null;
            return true;
        }
        internal void EndColorDrag(ColorDrag source,Vector2 screen)
        {if(dragColor.HasValue&&ReferenceEquals(source,dragSource))dragRelease=screen;}
        internal void CancelColorDrag()
        {dragColor=null;dragSource=null;dragModule=null;dragSurface=null;dragRelease=null;}
        void TickColorDrop()
        {
            if(!dragColor.HasValue)return;
            if(!ColorDropAllowed||dragModule!=GameAccess.Module||dragSurface!=dragModule.DrawSurface||
                !GameAccess.SameDrawing(dragModule,dragDrawing))
            {CancelColorDrag();return;}
            if(!dragRelease.HasValue)
            {
                // A release event is handled by Unity's EventSystem. Clear a
                // lost drag on a later frame when neither down nor up is held.
                if(Mouse.current==null||!Mouse.current.leftButton.isPressed&&!Mouse.current.leftButton.wasReleasedThisFrame)
                    CancelColorDrag();
                return;
            }
            var point=dragRelease.Value;var color=dragColor.Value;
            CancelColorDrag();
            if(MouseOverCanvas(point))Run(()=>GameAccess.FillAt(View.ToWorld(point),color));
        }
        void Minimap()
        {
            GUI.Box(miniRect,"小地图  "+View.Zoom.ToString("0.0")+"×");
            if(View.Minimap!=null)GUI.DrawTexture(miniRect,View.Minimap,ScaleMode.StretchToFill);
            var area=View.VisibleArea();var box=new Rect(miniRect.x+miniRect.width*area.x,miniRect.y+miniRect.height*(1-area.yMax),miniRect.width*area.width,miniRect.height*area.height);
            var color=GUI.color;GUI.color=new Color(.8f,.65f,1);GUI.DrawTexture(new Rect(box.x,box.y,box.width,2),Texture2D.whiteTexture);GUI.DrawTexture(new Rect(box.x,box.yMax-2,box.width,2),Texture2D.whiteTexture);GUI.DrawTexture(new Rect(box.x,box.y,2,box.height),Texture2D.whiteTexture);GUI.DrawTexture(new Rect(box.xMax-2,box.y,2,box.height),Texture2D.whiteTexture);GUI.color=color;
            if(Application.isFocused&&Recording==null&&!GameAccess.Typing&&!EditingBusy&&!MouseThrough&&Mouse.current!=null&&Mouse.current.leftButton.isPressed)
            {var point=GameAccess.Pointer/UiScale;point.y=UiHeight-point.y;if(miniRect.Contains(point))View.CenterAt((point.x-miniRect.x)/miniRect.width,1-(point.y-miniRect.y)/miniRect.height);}
        }
        internal string KeyLabel(string key)
        {string[] ids={"menu","straight","pressure","layers","brush1","brush2","brush3","immersive","skip","palette","picker"};string[] labels={"显示菜单","按住绘制直线","切换游戏压感","展开 / 收起图层窗","画笔一","画笔二","画笔三","沉浸绘画","房主跳过展示","光标调色盘","按住取色"};int index=Array.IndexOf(ids,key);return index<0?key:labels[index];}
    }
}
