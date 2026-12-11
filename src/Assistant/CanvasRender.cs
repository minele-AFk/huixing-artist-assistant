using System;
using System.Linq;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
namespace Huixing.Artist
{
    // Dedicated rendering of drawing objects. The main camera, native tools and
    // original canvas transform never move. Every temporary render state restores.
    internal sealed class CanvasRender:IDisposable
    {
        struct Saved{internal Renderer Item;internal int Layer;internal bool Hidden;}
        readonly List<Saved> saved=new List<Saved>();
        DrawModule module;Camera source,copy;RawImage image;RenderTexture target,map;Rect pixels;Rect view;bool nested;
        internal Texture Minimap=>map;
        internal void Update(DrawModule m,Rect frame,Rect sourceView)
        {
            if(module!=m||source!=Camera.main){Dispose();module=m;source=Camera.main;}
            pixels=frame;view=sourceView;if(source==null||pixels.width<=0||pixels.height<=0)throw new InvalidOperationException("画布渲染区域不可用");
            if(copy==null)
            {
                copy=new GameObject("Huixing.CanvasCamera",typeof(Camera)).GetComponent<Camera>();copy.enabled=false;
                if(GraphicsSettings.currentRenderPipeline!=null){var data=copy.gameObject.AddComponent<UniversalAdditionalCameraData>();data.renderPostProcessing=false;data.renderShadows=false;data.renderType=CameraRenderType.Base;data.requiresColorOption=data.requiresDepthOption=CameraOverrideOption.Off;}
                image=new GameObject("Huixing.CanvasView",typeof(RectTransform),typeof(CanvasRenderer),typeof(RawImage)).GetComponent<RawImage>();image.transform.SetParent(m.DrawSurface.transform,false);image.rectTransform.anchorMin=Vector2.zero;image.rectTransform.anchorMax=Vector2.one;image.rectTransform.offsetMin=image.rectTransform.offsetMax=Vector2.zero;image.raycastTarget=false;
                Camera.onPreCull+=BeforeBuiltIn;Camera.onPostRender+=AfterBuiltIn;RenderPipelineManager.beginCameraRendering+=BeforeSrp;RenderPipelineManager.endCameraRendering+=AfterSrp;
            }
            int width=Mathf.Max(1,Mathf.CeilToInt(frame.width)),height=Mathf.Max(1,Mathf.CeilToInt(frame.height));
            if(target==null||target.width!=width||target.height!=height)
            {
                if(target!=null){target.Release();UnityEngine.Object.Destroy(target);}target=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32){name="Huixing.Canvas",filterMode=FilterMode.Bilinear,antiAliasing=Math.Max(1,QualitySettings.antiAliasing)};
                target.antiAliasing=Math.Max(1,SystemInfo.GetRenderTextureSupportedMSAASampleCount(target.descriptor));
                if(!target.Create())throw new InvalidOperationException("无法创建画布预览纹理");image.texture=target;
            }
            int mapHeight=Mathf.Max(1,Mathf.CeilToInt(320f*height/width));
            if(map==null||map.height!=mapHeight)
            {
                if(map!=null){map.Release();UnityEngine.Object.Destroy(map);}map=new RenderTexture(320,mapHeight,24,RenderTextureFormat.ARGB32){name="Huixing.CanvasMap",filterMode=FilterMode.Bilinear};
                if(!map.Create())throw new InvalidOperationException("无法创建画布小地图");
            }
        }
        void BeforeBuiltIn(Camera c){if(GraphicsSettings.currentRenderPipeline==null)Before(c);}
        void AfterBuiltIn(Camera c){if(GraphicsSettings.currentRenderPipeline==null)After(c);}
        void BeforeSrp(ScriptableRenderContext context,Camera c)=>Before(c);
        void AfterSrp(ScriptableRenderContext context,Camera c)=>After(c);
        void Before(Camera c)
        {
            if(c!=source||nested||copy==null||module==null)return;Restore();nested=true;
            try
            {
                IEnumerable<Renderer> ink;
                if(module is LayerDrawModule layer)ink=((RectTransform[])AccessTools.Field(typeof(LayerDrawModule),"Layers").GetValue(layer)).SelectMany(t=>t.GetComponentsInChildren<Renderer>(false));
                else ink=GameAccess.InkParent(module).GetComponentsInChildren<Renderer>(false);
                var all=UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);uint used=0;foreach(var r in all)used|=1u<<r.gameObject.layer;foreach(var r in UnityEngine.Object.FindObjectsByType<CanvasRenderer>(FindObjectsSortMode.None))used|=1u<<r.gameObject.layer;
                uint allowed=uint.MaxValue;var data=copy.GetComponent<UniversalAdditionalCameraData>();
                if(GraphicsSettings.currentRenderPipeline!=null)
                {
                    if(!(data?.scriptableRenderer is UniversalRenderer renderer))throw new InvalidOperationException("当前管线不支持画布图层隔离");
                    foreach(string name in new[]{"opaqueLayerMask","transparentLayerMask","prepassLayerMask"})
                    {var prop=AccessTools.Property(typeof(UniversalRenderer),name);if(prop==null)throw new InvalidOperationException("画布渲染层过滤不可用："+name);allowed&=(uint)((LayerMask)prop.GetValue(renderer,null)).value;}
                }
                int free=-1;for(int i=31;i>=8;i--)if(((~used)&allowed&(1u<<i))!=0){free=i;break;}if(free<0)throw new InvalidOperationException("当前渲染管线没有独立画布图层");
                foreach(var r in ink.Distinct())if(r!=null&&r.enabled&&r.gameObject.activeInHierarchy)saved.Add(new Saved{Item=r,Layer=r.gameObject.layer,Hidden=r.forceRenderingOff});
                foreach(var entry in saved)entry.Item.gameObject.layer=free;
                try{RenderTo(target,view,free);RenderTo(map,new Rect(0,0,1,1),free);}
                finally{foreach(var e in saved)if(e.Item!=null)e.Item.gameObject.layer=e.Layer;}
                foreach(var e in saved)if(e.Item!=null)e.Item.forceRenderingOff=true;image.enabled=true;
            }
            catch(Exception e){Restore();image.enabled=false;ArtistPlugin.Instance.Notice("画布缩放渲染暂停："+e.GetBaseException().Message);ArtistPlugin.Instance.View.ResetZoom();}
            finally{nested=false;}
        }
        void RenderTo(RenderTexture destination,Rect area,int layer)
        {
            var crop=Matrix4x4.identity;double left=(pixels.x+area.x*pixels.width-source.pixelRect.x)/source.pixelRect.width,bottom=(pixels.y+area.y*pixels.height-source.pixelRect.y)/source.pixelRect.height,w=pixels.width*area.width/source.pixelRect.width,h=pixels.height*area.height/source.pixelRect.height;
            crop.m00=(float)(1/w);crop.m11=(float)(1/h);crop.m03=(float)((1-2*left-w)/w);crop.m13=(float)((1-2*bottom-h)/h);
            copy.CopyFrom(source);copy.transform.SetPositionAndRotation(source.transform.position,source.transform.rotation);copy.enabled=false;copy.targetTexture=destination;copy.rect=new Rect(0,0,1,1);copy.cullingMask=1<<layer;copy.clearFlags=CameraClearFlags.Color;copy.backgroundColor=(Color)AccessTools.Field(typeof(DrawModule),"BGAndTipExColor").GetValue(module);copy.allowHDR=false;copy.allowMSAA=destination.antiAliasing>1;copy.useOcclusionCulling=false;copy.worldToCameraMatrix=source.worldToCameraMatrix;copy.projectionMatrix=crop*source.projectionMatrix;copy.cullingMatrix=copy.projectionMatrix*copy.worldToCameraMatrix;
            var active=RenderTexture.active;
            try{if(GraphicsSettings.currentRenderPipeline==null)copy.Render();else{var request=new UniversalRenderPipeline.SingleCameraRequest{destination=destination};if(!RenderPipeline.SupportsRenderRequest(copy,request))throw new InvalidOperationException("管线不支持独立画布请求");RenderPipeline.SubmitRenderRequest(copy,request);}}
            finally{copy.targetTexture=null;RenderTexture.active=active;}
        }
        void After(Camera c){if(c==source&&!nested)Restore();}
        void Restore(){foreach(var e in saved)if(e.Item!=null){e.Item.gameObject.layer=e.Layer;e.Item.forceRenderingOff=e.Hidden;}saved.Clear();}
        public void Dispose()
        {
            Camera.onPreCull-=BeforeBuiltIn;Camera.onPostRender-=AfterBuiltIn;RenderPipelineManager.beginCameraRendering-=BeforeSrp;RenderPipelineManager.endCameraRendering-=AfterSrp;Restore();
            if(image!=null)UnityEngine.Object.Destroy(image.gameObject);if(copy!=null)UnityEngine.Object.Destroy(copy.gameObject);if(target!=null){target.Release();UnityEngine.Object.Destroy(target);}if(map!=null){map.Release();UnityEngine.Object.Destroy(map);}image=null;copy=null;target=null;map=null;module=null;source=null;
        }
    }
}
