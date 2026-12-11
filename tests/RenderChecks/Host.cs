// Lifecycle-only substitutes: no Unity/game assemblies, GPU, windows or input.
using System;using System.Linq;using System.Collections.Generic;using System.Reflection;
namespace HarmonyLib{static class AccessTools{public static FieldInfo Field(Type t,string n)=>t.GetField(n);public static PropertyInfo Property(Type t,string n)=>t.GetProperty(n);}}
namespace UnityEngine
{
 public class Object
 {
  internal static readonly List<Object> Scene=new List<Object>();
  public static T[] FindObjectsByType<T>(FindObjectsSortMode mode)=>Scene.OfType<T>().ToArray();
  public static void Destroy(Object o){Scene.Remove(o);if(o is GameObject g)foreach(var c in g.Components)Scene.Remove(c);}
 }
 public enum FindObjectsSortMode{None}
 public class GameObject:Object
 {
  internal List<Component> Components=new List<Component>();public int layer;public bool activeInHierarchy=true;public Transform transform;
  public GameObject(string name,params Type[] types){transform=new RectTransform();transform.gameObject=this;foreach(var t in types)AddComponent(t);Scene.Add(this);}
  Component AddComponent(Type t){var c=typeof(Transform).IsAssignableFrom(t)?transform:(Component)Activator.CreateInstance(t);c.gameObject=this;Components.Add(c);Scene.Add(c);return c;}
  public T AddComponent<T>() where T:Component,new()=>(T)AddComponent(typeof(T));
  public T GetComponent<T>() where T:class=>Components.OfType<T>().FirstOrDefault();
 }
 public class Component:Object{public GameObject gameObject;public Transform transform=>gameObject.transform;public T GetComponent<T>() where T:class=>gameObject.GetComponent<T>();}
 public class Transform:Component{public Vector3 position;public Quaternion rotation;public void SetParent(Transform t,bool world){}public void SetPositionAndRotation(Vector3 p,Quaternion q){position=p;rotation=q;}}
 public class RectTransform:Transform{public List<Renderer> Ink=new List<Renderer>();public Vector2 anchorMin,anchorMax,offsetMin,offsetMax;public T[] GetComponentsInChildren<T>(bool active)=>Ink.OfType<T>().ToArray();}
 public class Renderer:Component{public bool enabled=true,forceRenderingOff;}
 public class CanvasRenderer:Component{}
 public struct Vector2{public float x,y;public Vector2(float a,float b){x=a;y=b;}public static Vector2 zero=>new Vector2();public static Vector2 one=>new Vector2(1,1);}
 public struct Vector3{public float x,y,z;}
 public struct Quaternion{}
 public struct Rect{public float x,y,width,height;public Rect(float a,float b,float w,float h){x=a;y=b;width=w;height=h;}}
 public struct Color{}
 public struct Matrix4x4{public float m00,m11,m03,m13;public static Matrix4x4 identity=>new Matrix4x4{m00=1,m11=1};public static Matrix4x4 operator*(Matrix4x4 a,Matrix4x4 b)=>a;}
 public struct LayerMask{public int value;public static implicit operator LayerMask(int v)=>new LayerMask{value=v};}
 public class Texture:Object{public int width,height;}
 public enum RenderTextureFormat{ARGB32}public enum FilterMode{Bilinear}
 public struct RenderTextureDescriptor{public int msaaSamples;}
 public class RenderTexture:Texture
 {
  public static RenderTexture active;public static bool FailCreate;public string name;public FilterMode filterMode;public int antiAliasing=1;public bool Created;
  public RenderTexture(int w,int h,int depth,RenderTextureFormat f){width=w;height=h;Scene.Add(this);}
  public RenderTextureDescriptor descriptor=>new RenderTextureDescriptor{msaaSamples=antiAliasing};
  public bool Create()=>Created=!FailCreate;public void Release(){Created=false;}
 }
 public static class SystemInfo{public static int GetRenderTextureSupportedMSAASampleCount(RenderTextureDescriptor d)=>Math.Min(2,d.msaaSamples);}
 public static class QualitySettings{public static int antiAliasing=8;}
 public static class Mathf{public static int Max(int a,int b)=>Math.Max(a,b);public static int CeilToInt(float f)=>(int)Math.Ceiling(f);}
 public enum CameraClearFlags{Color}
 public class Camera:Component
 {
  public static Camera main;public static event Action<Camera> onPreCull,onPostRender;public static Action<Camera> Draw;
  public bool enabled=true,allowHDR=true,allowMSAA=true,useOcclusionCulling=true;public RenderTexture targetTexture;public Rect rect,pixelRect=new Rect(0,0,100,100);public int cullingMask=-1;public Color backgroundColor;public CameraClearFlags clearFlags;public Matrix4x4 worldToCameraMatrix,projectionMatrix,cullingMatrix;
  public static void Begin(Camera c)=>onPreCull?.Invoke(c);public static void End(Camera c)=>onPostRender?.Invoke(c);
  public static int Listeners=>(onPreCull?.GetInvocationList().Length??0)+(onPostRender?.GetInvocationList().Length??0);
  public void CopyFrom(Camera source){}public void Render(){Draw?.Invoke(this);}
 }
}
namespace UnityEngine.UI{public class RawImage:UnityEngine.Component{public UnityEngine.RectTransform rectTransform=>(UnityEngine.RectTransform)transform;public bool enabled=true,raycastTarget;public UnityEngine.Texture texture;}}
namespace UnityEngine.Rendering
{
 public struct ScriptableRenderContext{}
 public static class GraphicsSettings{public static object currentRenderPipeline;}
 public static class RenderPipelineManager{public static event Action<ScriptableRenderContext,UnityEngine.Camera> beginCameraRendering,endCameraRendering;public static int Listeners=>(beginCameraRendering?.GetInvocationList().Length??0)+(endCameraRendering?.GetInvocationList().Length??0);public static void Begin(UnityEngine.Camera c)=>beginCameraRendering?.Invoke(new ScriptableRenderContext(),c);public static void End(UnityEngine.Camera c)=>endCameraRendering?.Invoke(new ScriptableRenderContext(),c);}
 public static class RenderPipeline{public static bool Supported=true;public static bool SupportsRenderRequest(UnityEngine.Camera c,object request)=>Supported;public static void SubmitRenderRequest(UnityEngine.Camera c,object request)=>c.Render();}
}
namespace UnityEngine.Rendering.Universal
{
 public enum CameraRenderType{Base}public enum CameraOverrideOption{Off}
 public class UniversalRenderer{public UnityEngine.LayerMask opaqueLayerMask=>-1;public UnityEngine.LayerMask transparentLayerMask=>-1;public UnityEngine.LayerMask prepassLayerMask=>-1;}
 public class UniversalAdditionalCameraData:UnityEngine.Component{public static bool Unsupported;public bool renderPostProcessing,renderShadows;public CameraRenderType renderType;public CameraOverrideOption requiresColorOption,requiresDepthOption;public object scriptableRenderer=>Unsupported?new object():new UniversalRenderer();}
 public class UniversalRenderPipeline{public class SingleCameraRequest{public UnityEngine.RenderTexture destination;}}
}
public class DrawableSurface{public UnityEngine.Transform transform=new UnityEngine.RectTransform();}
public class DrawModule{public DrawableSurface DrawSurface=new DrawableSurface();public UnityEngine.RectTransform LineParent=new UnityEngine.RectTransform();public UnityEngine.Color BGAndTipExColor;}
public class LayerDrawModule:DrawModule{public UnityEngine.RectTransform[] Layers={new UnityEngine.RectTransform()};}
namespace Huixing.Artist
{
 class CanvasView{internal CanvasRender Render;internal int Resets;internal void ResetZoom(){Resets++;Render.Dispose();}}
 class ArtistPlugin{internal static ArtistPlugin Instance=new ArtistPlugin();internal CanvasView View=new CanvasView();internal string Message;internal void Notice(string s){Message=s;}}
}

namespace Huixing.Artist {internal static class GameAccess {internal static UnityEngine.RectTransform InkParent(DrawModule module)=>module.LineParent;}}
