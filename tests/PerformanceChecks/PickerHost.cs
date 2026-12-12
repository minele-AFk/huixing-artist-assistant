// Inert data host: no Unity engine, physics, windows, game or OS input is run.
using System;
using System.Collections.Generic;
using System.Reflection;
namespace HarmonyLib { static class AccessTools { public static FieldInfo Field(Type t,string n)=>t.GetField(n,BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public); } }
namespace UnityEngine
{
 public struct Vector2{public float x,y;public Vector2(float a,float b){x=a;y=b;}}
 public struct Vector3{public float x,y,z;public Vector3(float a,float b,float c=0){x=a;y=b;z=c;}public static implicit operator Vector3(Vector2 p)=>new Vector3(p.x,p.y);}
 public struct Matrix4x4{public float m00,m01,m10,m11;}
 public class GameObject{public bool activeInHierarchy=true;public string tag="";public object Data;public bool CompareTag(string s)=>tag==s;public T GetComponent<T>() where T:class=>Data as T;}
 public class Transform
 {
  public Vector3 position;public Matrix4x4 localToWorldMatrix=new Matrix4x4{m00=1,m11=1};public List<DrawableElement> Elements=new List<DrawableElement>();
  public Vector3 TransformPoint(Vector3 p)=>new Vector3(localToWorldMatrix.m00*p.x+localToWorldMatrix.m01*p.y+position.x,localToWorldMatrix.m10*p.x+localToWorldMatrix.m11*p.y+position.y);
  public T[] GetComponentsInChildren<T>(bool inactive) where T:class=>Elements.ConvertAll(e=>e as T).ToArray();
 }
 public class RectTransform:Transform{}
 public class Component{public GameObject gameObject=new GameObject();public Transform transform=new Transform();public bool enabled=true;}
 public class Collider2D:Component{public Vector2 offset;}
 public class EdgeCollider2D:Collider2D{public Vector2[] points;public float edgeRadius;}
 public class CircleCollider2D:Collider2D{public float radius;}
 public class PolygonCollider2D:Collider2D{public Vector2[][] paths;public int pathCount=>paths.Length;public Vector2[] GetPath(int i)=>paths[i];}
 public struct Color
 {public float r,g,b,a;public Color(float x,float y,float z,float alpha=1){r=x;g=y;b=z;a=alpha;}public static Color white=>new Color(1,1,1);}
 public class Camera{public static Camera main=new Camera();public float scale=1,offsetX,offsetY;public Vector3 ScreenToWorldPoint(Vector3 p)=>new Vector3(p.x*scale+offsetX,p.y*scale+offsetY);}
 public static class SortingLayer{public static int GetLayerValueFromID(int id)=>id;}
 public static class Time{public static float realtimeSinceStartup;}
}
namespace UnityEngine.UI {public class Image{public bool raycastTarget=true;}}
namespace UnityEngine.EventSystems
{
 public struct RaycastResult{public UnityEngine.GameObject gameObject;}
 public class PointerEventData{public UnityEngine.Vector2 position;public PointerEventData(EventSystem e){}}
 public class EventSystem{public static EventSystem current=new EventSystem();public bool Blocked,Tool;public void RaycastAll(PointerEventData p,List<RaycastResult> result){if(Blocked||Tool)result.Add(new RaycastResult{gameObject=new UnityEngine.GameObject{tag=Tool?"DrawingTool":"",Data=new UnityEngine.UI.Image()}});result.Add(new RaycastResult{gameObject=new UnityEngine.GameObject{Data=DrawableSurface.Current}});}}
}
public class ShapeRenderer:UnityEngine.Component{public int SortingLayerID,SortingOrder;}
public class DrawableElement:UnityEngine.Component
{public int Layer;public bool IsMarkedAsDeleted;public object LineDropperable=new object();public UnityEngine.Color RGBColor;public ShapeRenderer Renderer=new ShapeRenderer();public ShapeRenderer GetGenericRenderer()=>Renderer;}
public class DrawableLine:DrawableElement
{readonly UnityEngine.EdgeCollider2D MyOnHoverTrigger;public DrawableLine(UnityEngine.EdgeCollider2D c){MyOnHoverTrigger=c;}}
public class DrawableDisc:DrawableElement
{readonly UnityEngine.CircleCollider2D MyOnHoverTrigger;public DrawableDisc(UnityEngine.CircleCollider2D c){MyOnHoverTrigger=c;}}
public class DrawableShape:DrawableElement
{readonly UnityEngine.PolygonCollider2D OnHoverTrigger;public DrawableShape(UnityEngine.PolygonCollider2D c){OnHoverTrigger=c;}}
public enum GameSpecialMode{Normal,Weight}
public class DrawableSurface{public static DrawableSurface Current;public bool Contains=true;public bool ContainsPoint(UnityEngine.Vector2 p,UnityEngine.Camera c){Current=this;return Contains;}}
public class DrawModule
{public int SelectedLayer;readonly UnityEngine.Color BGAndTipExColor;public DrawableSurface DrawSurface=new DrawableSurface();public GameSpecialMode SpecialMode;public UnityEngine.Transform LineParent=new UnityEngine.Transform();public DrawModule(UnityEngine.Color bg){BGAndTipExColor=bg;}}
public class LayerDrawModule:DrawModule
{readonly UnityEngine.RectTransform[] Layers;public LayerDrawModule(UnityEngine.RectTransform[] roots):base(new UnityEngine.Color(.2f,.3f,.4f)){Layers=roots;}}
public class LobbyDrawModule:DrawModule
{public List<DrawableElement> Shared=new List<DrawableElement>();public LobbyDrawModule():base(UnityEngine.Color.white){}public IEnumerable<DrawableElement> GetAllUnhiddenDrawablesFromMulti()=>Shared;}

namespace Huixing.Artist {internal static class GameAccess {internal static UnityEngine.Transform InkParent(DrawModule module)=>module.LineParent;internal static bool InkBelongsToCanvas(DrawModule module,DrawableElement element)=>true;}}
