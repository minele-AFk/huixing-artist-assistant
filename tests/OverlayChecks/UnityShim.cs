// Inert uGUI layout/event host. No game/Unity DLLs, windows, OS input or network.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
namespace UnityEngine
{
 public class Object
 {
  internal bool Dead;public string name;
  public static void Destroy(Object o){if(o!=null)o.Dead=true;}
  public static void DontDestroyOnLoad(Object o){}
 }
 public class Component:Object
 {
  public GameObject gameObject;public Transform transform=>gameObject.transform;public bool enabled=true;public bool isActiveAndEnabled=>enabled&&gameObject!=null&&gameObject.activeInHierarchy;
  public T GetComponent<T>() where T:class=>gameObject.GetComponent<T>();
  public T GetComponentInChildren<T>() where T:class=>GetComponentsInChildren<T>(true).FirstOrDefault();
  public T GetComponentInParent<T>() where T:class=>GetComponent<T>()??transform.parent?.GetComponentInParent<T>();
  public T[] GetComponentsInChildren<T>(bool inactive=false) where T:class=>gameObject.GetComponentsInChildren<T>(inactive);
 }
 public class MonoBehaviour:Component{}
 public class GameObject:Object
 {
  internal static List<GameObject> All=new List<GameObject>();internal List<Component> Components=new List<Component>();
  public bool activeSelf=true;public bool activeInHierarchy{get{for(var node=this;node!=null;node=node.transform?.parent?.gameObject)if(!node.activeSelf)return false;return true;}}public Transform transform;
  public GameObject(string name,params Type[] types)
  {this.name=name;All.Add(this);AddComponent(typeof(RectTransform));foreach(var type in types)if(type!=typeof(RectTransform))AddComponent(type);}
  public Component AddComponent(Type t){var c=(Component)Activator.CreateInstance(t,true);c.gameObject=this;Components.Add(c);if(c is Transform tr)transform=tr;return c;}
  public T AddComponent<T>() where T:Component=>(T)AddComponent(typeof(T));
  public T GetComponent<T>() where T:class=>Components.FirstOrDefault(c=>!c.Dead&&c is T) as T;
  public T GetComponentInChildren<T>() where T:class=>GetComponentsInChildren<T>(true).FirstOrDefault();
  public T[] GetComponentsInChildren<T>(bool inactive=false) where T:class
  {var list=new List<T>();if(Dead||!activeSelf&&!inactive)return list.ToArray();list.AddRange(Components.Where(c=>!c.Dead).OfType<T>());foreach(var child in transform.Children)list.AddRange(child.gameObject.GetComponentsInChildren<T>(inactive));return list.ToArray();}
  public void SetActive(bool value){activeSelf=value;}
 }
 public class Transform:Component,IEnumerable<Transform>
 {
  public Transform parent;internal List<Transform> Children=new List<Transform>();
  public void SetParent(Transform p,bool world){parent?.Children.Remove(this);parent=p;p.Children.Add(this);}
  public bool IsChildOf(Transform target){for(var node=this;node!=null;node=node.parent)if(node==target)return true;return false;}
  public IEnumerator<Transform> GetEnumerator()=>Children.Where(c=>!c.gameObject.Dead).ToList().GetEnumerator();IEnumerator IEnumerable.GetEnumerator()=>GetEnumerator();
 }
 public class RectTransform:Transform
 {
  public Vector2 anchorMin=new Vector2(0,1),anchorMax=new Vector2(0,1),pivot=new Vector2(0,1),anchoredPosition,sizeDelta;
  Vector2 lo,hi;bool offsets;
  public Vector2 offsetMin{get=>lo;set{lo=value;offsets=true;}}public Vector2 offsetMax{get=>hi;set{hi=value;offsets=true;}}
  public Rect rect
  {get{if(parent==null)return new Rect(0,0,Screen.width,Screen.height);var p=((RectTransform)parent).rect;float w=p.width*(anchorMax.x-anchorMin.x),h=p.height*(anchorMax.y-anchorMin.y);return new Rect(0,0,w+(offsets?hi.x-lo.x:sizeDelta.x),h+(offsets?hi.y-lo.y:sizeDelta.y));}}
  internal Vector2 Position
  {get{var p=(RectTransform)parent;if(p==null)return Vector2.zero;var size=p.rect;var own=rect;if(offsets)return new Vector2(size.width*anchorMin.x+lo.x,size.height*(1-anchorMax.y)-hi.y);return new Vector2(size.width*(anchorMin.x+(anchorMax.x-anchorMin.x)*pivot.x)+anchoredPosition.x-own.width*pivot.x,size.height*(1-anchorMin.y-(anchorMax.y-anchorMin.y)*pivot.y)-anchoredPosition.y-own.height*(1-pivot.y));}}
 }
 public struct Vector2
 {
  public float x,y;public Vector2(float x,float y){this.x=x;this.y=y;}public static Vector2 zero=>new Vector2(0,0);public static Vector2 one=>new Vector2(1,1);
  public static Vector2 operator +(Vector2 a,Vector2 b)=>new Vector2(a.x+b.x,a.y+b.y);public static Vector2 operator /(Vector2 a,float b)=>new Vector2(a.x/b,a.y/b);
 }
 public struct Vector4{public Vector4(float a,float b,float c,float d){}}
 public struct Rect{public float x,y,width,height;public Rect(float x,float y,float w,float h){this.x=x;this.y=y;width=w;height=h;}public Vector2 size=>new Vector2(width,height);public float xMin=>x;public float xMax=>x+width;public float yMin=>y;public float yMax=>y+height;}
 public struct Bounds{public Vector2 min,max;}
 public static class RectTransformUtility{public static Bounds CalculateRelativeRectTransformBounds(RectTransform root,RectTransform target)=>new Bounds();}
 public struct Color
 {
  public float r,g,b,a;public Color(float r,float g,float b,float a=1){this.r=r;this.g=g;this.b=b;this.a=a;}public float grayscale=>(r+g+b)/3;public static Color white=>new Color(1,1,1);public static Color clear=>new Color(0,0,0,0);
  public static Color Lerp(Color x,Color y,float t)=>new Color(x.r+(y.r-x.r)*t,x.g+(y.g-x.g)*t,x.b+(y.b-x.b)*t,x.a+(y.a-x.a)*t);
 }
 public static class ColorUtility{public static bool TryParseHtmlString(string s,out Color c){c=new Color(Convert.ToInt32(s.Substring(1,2),16)/255f,Convert.ToInt32(s.Substring(3,2),16)/255f,Convert.ToInt32(s.Substring(5,2),16)/255f);return true;}}
 public static class Mathf{public static float Max(float a,float b)=>Math.Max(a,b);public static float Min(float a,float b)=>Math.Min(a,b);public static float Sqrt(float a)=>(float)Math.Sqrt(a);public static float Clamp(float v,float a,float b)=>Math.Max(a,Math.Min(b,v));public static float Clamp01(float v)=>Clamp(v,0,1);public static int RoundToInt(float v)=>(int)Math.Round(v);}
 public enum TextureFormat{RGBA32}public enum FilterMode{Bilinear}public enum TextureWrapMode{Clamp}public enum SpriteMeshType{FullRect}
 public class Texture2D:Object{internal byte[] Data;public Texture2D(int a,int b){}public Texture2D(int a,int b,TextureFormat f,bool m){}public FilterMode filterMode;public TextureWrapMode wrapMode;public void SetPixels(Color[] c){}public void Apply(){}}
 public class Sprite:Object{public static Sprite Create(Texture2D t,Rect r,Vector2 p,float u,int e,SpriteMeshType m,Vector4 border)=>new Sprite();}
 public class Font:Object{public static Font CreateDynamicFontFromOSFont(string[] names,int size)=>new Font();}
 public enum FontStyle{Normal,Bold}public enum TextAnchor{MiddleLeft,MiddleCenter,MiddleRight}public enum HorizontalWrapMode{Wrap}
 public enum RenderMode{ScreenSpaceOverlay}public class Canvas:Component{public RenderMode renderMode;public int sortingOrder;public float scaleFactor=1;public static void ForceUpdateCanvases(){}}
 public static class Screen{public static int width=1600,height=900;}public static class Time{public static int frameCount=20;}public static class GUIUtility{public static string systemCopyBuffer;}
 public static class Application{public static bool isFocused=true;}
}
namespace UnityEngine.UI
{
 using UnityEngine;using UnityEngine.EventSystems;
 public class Event{readonly List<Action> actions=new List<Action>();public void AddListener(Action a)=>actions.Add(a);public void Invoke(){foreach(var a in actions.ToArray())a();}}
 public class Event<T>{readonly List<Action<T>> actions=new List<Action<T>>();public void AddListener(Action<T> a)=>actions.Add(a);public void Invoke(T v){foreach(var a in actions.ToArray())a(v);}}
 public class Graphic:Component{public Color color=Color.white;public bool raycastTarget=true;}
 public class Image:Graphic{public enum Type{Sliced}public Type type;public Sprite sprite;}
 public class RawImage:Graphic{public Texture2D texture;}
 public class Text:Graphic{public Font font;public int fontSize;public string text="";public bool supportRichText;public TextAnchor alignment;public HorizontalWrapMode horizontalOverflow;public FontStyle fontStyle;public float preferredWidth=>(text??"").Sum(c=>c>255?fontSize:fontSize*.55f);}
 public struct ColorBlock{public Color normalColor,highlightedColor,pressedColor,selectedColor;}
 public class Selectable:Component{public enum Transition{None}public Transition transition;public Graphic targetGraphic;public bool interactable=true;}
 public class Button:Selectable{public Event onClick=new Event();public ColorBlock colors;}
 public class Toggle:Selectable{public Graphic graphic;public bool isOn;public Event<bool> onValueChanged=new Event<bool>();public void SetIsOnWithoutNotify(bool v){isOn=v;}}
 public class Slider:Selectable
 {public RectTransform fillRect,handleRect;public float minValue,maxValue;public bool wholeNumbers;public Event<float> onValueChanged=new Event<float>();public void SetValueWithoutNotify(float v){float t=(v-minValue)/(maxValue-minValue);fillRect.anchorMin=Vector2.zero;fillRect.anchorMax=new Vector2(t,1);handleRect.anchorMin=handleRect.anchorMax=new Vector2(t,.5f);}}
 public class Scrollbar:Selectable{public enum Direction{BottomToTop}public RectTransform handleRect;public Direction direction;}
 public class InputField:Selectable{public bool isFocused;public string text="";public Event<string> onEndEdit=new Event<string>();}
 public class ScrollRect:Component{public enum MovementType{Clamped}public enum ScrollbarVisibility{AutoHide}public RectTransform viewport,content;public bool horizontal,vertical;public float scrollSensitivity,verticalNormalizedPosition;public MovementType movementType;public Scrollbar verticalScrollbar;public ScrollbarVisibility verticalScrollbarVisibility;}
 public class RectMask2D:Component{}public class Shadow:Component{public Color effectColor;public Vector2 effectDistance;}
 public class CanvasScaler:Component{public enum ScaleMode{ConstantPixelSize}public ScaleMode uiScaleMode;public float scaleFactor=1;}
 public class GraphicRaycaster:Component{public void Raycast(PointerEventData d,List<RaycastResult> r){}}
}
namespace TMPro
{
 using UnityEngine;using UnityEngine.UI;
 public enum TextWrappingModes{NoWrap}public enum TextAlignmentOptions{MidlineLeft}public class TMP_FontAsset:Object{public Face faceInfo=new Face();}public class Face{public string familyName="test font";}
 public class TextMeshProUGUI:Graphic{public TMP_FontAsset font;public float fontSize;public TextWrappingModes textWrappingMode;public TextAlignmentOptions alignment;}
 public class TMP_InputField:Selectable{public RectTransform textViewport;public TextMeshProUGUI textComponent;public string text;public int characterLimit;public bool richText;public Graphic placeholder;public Color caretColor;public bool isFocused;public Event<string> onEndEdit=new Event<string>();public void SetTextWithoutNotify(string s){text=s;}}
}
namespace UnityEngine.EventSystems
{
 using UnityEngine;public interface IBeginDragHandler{}public interface IDragHandler{}public interface IEndDragHandler{}public interface IPointerDownHandler{}public interface IPointerEnterHandler{}public interface IPointerExitHandler{}
 public class EventSystem{public static EventSystem current;public GameObject currentSelectedGameObject;public void SetSelectedGameObject(GameObject selected){currentSelectedGameObject=selected;}}
 public class PointerEventData{public enum InputButton{Left,Right,Middle}public InputButton button;public Vector2 position,delta;public bool eligibleForClick=true;public PointerEventData(EventSystem e){}}public struct RaycastResult{}
}

