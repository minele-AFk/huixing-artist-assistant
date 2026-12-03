using System;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace Huixing.Artist
{
    // Roles are explicit so recoloring never touches native game objects or swatches.
    internal enum Tone { Paper, Rail, Surface, Soft, Accent, Ink, Muted, OnAccent, Line, Clear }
    internal sealed class OverlayTone : MonoBehaviour { internal Tone Role; }
    internal sealed class OverlayFold : MonoBehaviour { internal string Key;internal bool Expanded; }
    internal sealed class OverlayHint : MonoBehaviour,IPointerEnterHandler,IPointerExitHandler
    {
        internal Action Show,Hide;
        public void OnPointerEnter(PointerEventData e){Show?.Invoke();}
        public void OnPointerExit(PointerEventData e){Hide?.Invoke();}
    }
    internal sealed class OverlaySwitch : MonoBehaviour
    {
        internal Toggle Toggle;internal Image Track;internal RectTransform Knob;
        internal void Refresh(Color active,Color inactive)
        {Track.color=Toggle.isOn?active:inactive;Knob.anchoredPosition=new Vector2(Toggle.isOn?23:3,-3);}
    }
    internal sealed class OverlayVisuals : IDisposable
    {
        internal readonly Texture2D Corners,Art;internal readonly Sprite Rounded;
        internal OverlayVisuals()
        {
            Corners=new Texture2D(40,40,TextureFormat.RGBA32,false);Corners.name="Huixing rounded UI";
            Corners.filterMode=FilterMode.Bilinear;Corners.wrapMode=TextureWrapMode.Clamp;
            var pixels=new Color[1600];
            for(int y=0;y<40;y++)for(int x=0;x<40;x++)
            {
                float dx=Mathf.Max(13-x,x-26),dy=Mathf.Max(13-y,y-26);
                float distance=Mathf.Sqrt(Mathf.Max(0,dx)*Mathf.Max(0,dx)+Mathf.Max(0,dy)*Mathf.Max(0,dy));
                pixels[y*40+x]=new Color(1,1,1,Mathf.Clamp01(13-distance));
            }
            Corners.SetPixels(pixels);Corners.Apply();
            Rounded=Sprite.Create(Corners,new Rect(0,0,40,40),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect,new Vector4(14,14,14,14));
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Huixing.StarlitStudio.png"))
            {
                if(stream!=null)using(var buffer=new MemoryStream())
                {stream.CopyTo(buffer);Art=new Texture2D(2,2);ArtistPlugin.LoadPng(Art,buffer.ToArray());Art.filterMode=FilterMode.Bilinear;}
            }
        }
        public void Dispose()
        {if(Rounded!=null)UnityEngine.Object.Destroy(Rounded);if(Corners!=null)UnityEngine.Object.Destroy(Corners);if(Art!=null)UnityEngine.Object.Destroy(Art);}
    }
}
