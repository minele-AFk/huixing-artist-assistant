using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;
namespace Huixing.Artist
{
    internal sealed class CanvasView
    {
        readonly Huixing.Kernel.CanvasViewport viewport=new Huixing.Kernel.CanvasViewport();readonly CanvasRender render=new CanvasRender();Vector2 last;DrawModule bound;DrawableSurface surface;int drawingId;Rect frame;
        readonly Dictionary<GameObject,bool> hidden=new Dictionary<GameObject,bool>();
        internal float Zoom=>(float)viewport.Zoom;internal bool Immersed,FullScreen,FullScreenWanted;
        internal Texture Minimap=>render.Minimap;
        internal Vector2 MapScreen(Vector2 screen)
        {
            if(Zoom<=1||frame.width<=0||frame.height<=0)return screen;
            var point=viewport.Map(new Huixing.Kernel.V2((screen.x-frame.x)/frame.width,(screen.y-frame.y)/frame.height));
            return new Vector2(frame.x+(float)point.X*frame.width,frame.y+(float)point.Y*frame.height);
        }
        internal Vector2 ToWorld(Vector2 screen)=>Camera.main==null?screen:(Vector2)Camera.main.ScreenToWorldPoint(MapScreen(screen));
        Rect ScreenFrame()
        {
            var rect=GameAccess.Module.DrawSurface.transform as RectTransform;if(rect==null)return new Rect(0,0,Screen.width,Screen.height);
            var corners=new Vector3[4];rect.GetWorldCorners(corners);Vector2 min=Camera.main.WorldToScreenPoint(corners[0]),max=min;
            foreach(var corner in corners){Vector2 q=Camera.main.WorldToScreenPoint(corner);min=Vector2.Min(min,q);max=Vector2.Max(max,q);}return Rect.MinMaxRect(min.x,min.y,max.x,max.y);
        }
        internal void Tick(Settings settings,bool inputBlocked)
        {
            var module=GameAccess.Module;
            if(!GameAccess.Ready||!GameAccess.TryDrawingId(module,out int id)){Reset();bound=null;surface=null;return;}
            if(bound!=module||surface!=module.DrawSurface||drawingId!=id)
            {Reset();bound=module;surface=module.DrawSurface;drawingId=id;}
            if(Immersed&&!settings.Immersive){RestoreHidden();Immersed=false;}
            FullScreen=FullScreenWanted&&GameAccess.Module is LobbyDrawModule;
            if((!settings.Zoom||FullScreen)&&Zoom!=1)ResetZoom();
            frame=ScreenFrame();
            if(!inputBlocked&&!GameAccess.Typing&&settings.Zoom&&!FullScreen&&GameAccess.Ctrl&&Mouse.current!=null)
            {
                float scroll=Mouse.current.scroll.ReadValue().y;if(scroll!=0)ZoomAt(Mathf.Pow(1.15f,Mathf.Sign(scroll)),GameAccess.Pointer);
                if(Zoom>1&&Mouse.current.leftButton.isPressed&&!Mouse.current.leftButton.wasPressedThisFrame&&frame.width>0&&frame.height>0)
                    viewport.Pan(new Huixing.Kernel.V2((GameAccess.Pointer.x-last.x)/frame.width,(GameAccess.Pointer.y-last.y)/frame.height));
            }
            last=GameAccess.Pointer;
            if(Zoom>1)try{render.Update(GameAccess.Module,frame,VisibleArea());}catch(Exception error){ResetZoom();ArtistPlugin.Instance.Notice("画布预览不可用，已恢复视野："+error.GetBaseException().Message);}
        }
        internal void ZoomAt(float factor,Vector2 screen)
        {
            if(!GameAccess.Idle||FullScreen||Camera.main==null)return;
            if(GameAccess.Module is ComicDrawModule comic)
            {if(factor>1)comic.FocusToCurrentActivePanel();else if(factor<1)comic.FocusToOverview();return;}
            frame=ScreenFrame();if(frame.width<=0||frame.height<=0)return;
            viewport.Scale(factor,new Huixing.Kernel.V2(Mathf.Clamp01((screen.x-frame.x)/frame.width),Mathf.Clamp01((screen.y-frame.y)/frame.height)));
            if(Zoom==1)render.Dispose();
        }
        internal void CenterAt(float x,float y){viewport.Center(new Huixing.Kernel.V2(x,y));}
        internal Rect VisibleArea()=>new Rect((float)viewport.Left,(float)viewport.Bottom,(float)viewport.Size,(float)viewport.Size);
        internal void ResetZoom(){viewport.Reset();render.Dispose();}
        internal void SetImmersive(bool active,Settings settings)
        {
            RestoreHidden();Immersed=active;
            if(!active||!(GameAccess.Module is ChainDrawModule))return;
            if(settings.HideChat&&IngameChat.Instance!=null)Hide(IngameChat.Instance.gameObject);
            var player=ChainDGPlayer.ChainLocalPlayer;
            if(player!=null)foreach(string field in new[]{"ChainHeader","RoundInfoDisplay"})
            {var value=AccessTools.Field(typeof(ChainDGPlayer),field)?.GetValue(player);var component=value as Component;var obj=value as GameObject;if(component!=null)Hide(component.gameObject);else if(obj!=null)Hide(obj);}
            if(!settings.KeepToolbar)
            {var hub=AccessTools.Field(typeof(DrawModule),"DrawingToolHub").GetValue(GameAccess.Module) as DrawingToolHub;if(hub!=null)Hide(hub.gameObject);}
        }
        void Hide(GameObject obj){if(!hidden.ContainsKey(obj)){hidden[obj]=obj.activeSelf;obj.SetActive(false);}}
        void RestoreHidden(){foreach(var pair in hidden)if(pair.Key!=null)pair.Key.SetActive(pair.Value);hidden.Clear();}
        internal void Reset(){ResetZoom();RestoreHidden();Immersed=false;FullScreen=false;}
    }
}
