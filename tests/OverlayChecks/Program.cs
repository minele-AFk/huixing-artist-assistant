using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.IO;
using System.Reflection;
using Newtonsoft.Json;
using Huixing.Artist;
using U=UnityEngine;
using UI=UnityEngine.UI;

static class Program
{
 static readonly List<string> checks=new List<string>();
 static void Check(bool ok,string message){if(!ok)throw new Exception(message);checks.Add(message);}
 static T Field<T>(object instance,string name)=>(T)instance.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(instance);
 static void Main(string[] args){try{Run(args);}catch(Exception e){for(var v=e;v!=null;v=v.InnerException){Console.Error.WriteLine(v.GetType().FullName);Console.Error.WriteLine(v.Message);}Environment.ExitCode=1;}}
 static void Run(string[] args)
 {
  string output=Path.GetFullPath(args.Length>0?args[0]:"artifacts/overlay-checks");Directory.CreateDirectory(output);
  var owner=new ArtistPlugin();using(var overlay=new OverlayPanel(owner,new TMPro.TMP_FontAsset()))
  {
   var root=Field<U.GameObject>(overlay,"root");var frame=Field<U.GameObject>(overlay,"main");var content=Field<U.RectTransform>(overlay,"content");
   var nav=Field<UI.Button[]>(overlay,"navigation");var finder=Field<TMPro.TMP_InputField>(overlay,"finder");
   var exposed=new HashSet<string>();
   void Collect()
   {
    foreach(var item in content.gameObject.GetComponentsInChildren<U.RectTransform>(false))
    {if(item.gameObject.name.StartsWith("设置卡片-"))exposed.Add(item.gameObject.name.Substring(5));if(item.gameObject.name.StartsWith("数值卡片-"))exposed.Add(item.gameObject.name.Substring(5));}
   }
   for(int page=0;page<7;page++)
   {
    nav[page].onClick.Invoke();overlay.Update();ValidateRows(content);Collect();
    Check(!content.gameObject.GetComponentsInChildren<UI.Text>(false).Any(t=>t.text.Contains("skin.ini")||t.text.Contains("在线目录")||t.text.Contains("导入本地皮肤")),"cancelled skin entries absent from page "+page);
    Render(frame,Path.Combine(output,"overlay-page"+page+".png"));
    Check(Field<int>(overlay,"page")==page,"navigation selects page "+page);
    var entries=content.gameObject.GetComponentsInChildren<OverlayFold>(false).Select(fold=>fold.Key).ToArray();
    foreach(var entry in entries)
    {
     nav[page].onClick.Invoke();overlay.Update();
     var fold=Fold(content,entry);var primary=fold.GetComponentInChildren<UI.Toggle>();bool enabled=primary.isOn;
     fold.GetComponent<UI.Button>().onClick.Invoke();overlay.Update();ValidateRows(content);Collect();
     fold=Fold(content,entry);var group=content.gameObject.GetComponentsInChildren<U.RectTransform>(false).Single(t=>t.gameObject.name=="展开配置-"+entry);
     Check(fold.Expanded,"clicking the original feature row opens inline configuration: "+entry);
     Check(fold.GetComponentInChildren<UI.Toggle>().isOn==enabled,"opening configuration does not toggle the feature: "+entry);
     Check(group.parent==content&&group.anchoredPosition.y<((U.RectTransform)fold.transform).anchoredPosition.y-48,"configuration appears directly below its original feature: "+entry);
     Check(Field<UI.Text>(overlay,"pageTitle").text==new[]{"绘画工具","画布交互","对局辅助","画作快照","外观主题","偏好设置","关于绘星"}[page],"inline configuration retains the category title");
     Check(!content.gameObject.GetComponentsInChildren<UI.Text>(false).Any(t=>t.text=="‹ 返回"),"inline expansion never inserts a back page");
     Render(frame,Path.Combine(output,"overlay-open-"+entry+".png"));
     fold.GetComponent<UI.Button>().onClick.Invoke();overlay.Update();
     Check(!Fold(content,entry).Expanded&&!content.gameObject.GetComponentsInChildren<U.RectTransform>(false).Any(t=>t.gameObject.name=="展开配置-"+entry),"clicking the original feature again collapses it: "+entry);
    }
   }
   Check(exposed.Contains("Layers")&&exposed.Contains("Smoothing")&&exposed.Contains("PressureGamma")&&exposed.Contains("UiScale")&&exposed.Contains("TextWidth"),"advanced controls remain reachable across pages");
   foreach(var field in typeof(Settings).GetFields().Where(f=>f.FieldType==typeof(bool)))Check(exposed.Contains(field.Name),"boolean setting remains reachable: "+field.Name);
   nav[0].onClick.Invoke();finder.onEndEdit.Invoke("压力响应");overlay.Update();
   Check(content.gameObject.GetComponentsInChildren<UI.Slider>(false).Length==2,"Chinese search reveals both mouse and tablet pressure sliders");
   finder.onEndEdit.Invoke("不存在XYZ");overlay.Update();
   Check(content.gameObject.GetComponentsInChildren<UI.Text>(false).Any(t=>t.text.StartsWith("没有找到")),"empty search provides a clear recovery hint");
   finder.onEndEdit.Invoke("");overlay.RefreshPage();overlay.Update();
   Check(content.gameObject.GetComponentsInChildren<UI.Toggle>(false).Length==9,"initial drawing page includes the mouse pressure row");
   Check(!content.gameObject.GetComponentsInChildren<UI.Text>(false).Any(t=>t.text.Contains("详细设置")||t.text=="图层与画笔"||t.text.Length>1&&t.fontSize<15),"initial drawing page has no tiny explanations, group caption or standalone config rows");
   Check(content.rect.height>=414&&content.rect.height<=470,"primary features fit with at most one row of scrolling");
   Fold(content,"layers").GetComponent<UI.Button>().onClick.Invoke();overlay.Update();
   var layerSetting=content.gameObject.GetComponentsInChildren<UI.Toggle>(false).Single(t=>t.gameObject.name=="开关-显示图层窗");
   layerSetting.isOn=false;layerSetting.onValueChanged.Invoke(false);
   Fold(content,"pressure").GetComponent<UI.Button>().onClick.Invoke();overlay.Update();
   Check(Fold(content,"layers").Expanded&&Fold(content,"pressure").Expanded,"multiple feature configurations expand independently");
   Fold(content,"layers").GetComponent<UI.Button>().onClick.Invoke();overlay.Update();
   Check(!Fold(content,"layers").Expanded&&Fold(content,"pressure").Expanded,"collapsing one configuration leaves the other open");
   Fold(content,"layers").GetComponent<UI.Button>().onClick.Invoke();overlay.Update();
   Check(!owner.Settings.LayerWindow&&!content.gameObject.GetComponentsInChildren<UI.Toggle>(false).Single(t=>t.gameObject.name=="开关-显示图层窗").isOn,"edited parameters survive collapse and re-expansion");
   var primarySwitch=Fold(content,"pressure").GetComponentInChildren<UI.Toggle>();primarySwitch.isOn=true;primarySwitch.onValueChanged.Invoke(true);overlay.Update();
   Check(owner.Settings.Pressure&&Fold(content,"pressure").Expanded,"primary switch changes the setting without collapsing configuration");
   var switchRect=(U.RectTransform)primarySwitch.transform;
   Check(switchRect.rect.width<=50&&switchRect.anchoredPosition.x>650,"feature toggle hit area is isolated on the right");
   var scrolling=Field<UI.ScrollRect>(overlay,"scroll");scrolling.verticalNormalizedPosition=.8f;float beforeOffset=(1-scrolling.verticalNormalizedPosition)*(content.sizeDelta.y-414);
   Fold(content,"fill").GetComponent<UI.Button>().onClick.Invoke();overlay.Update();
   float afterOffset=(1-scrolling.verticalNormalizedPosition)*(content.sizeDelta.y-414);
   Check(Math.Abs(beforeOffset-afterOffset)<.1f,"expansion preserves the visible scroll offset instead of jumping by percentage");
   foreach(string key in new[]{"layers","pressure","fill"})if(Fold(content,key).Expanded){Fold(content,key).GetComponent<UI.Button>().onClick.Invoke();overlay.Update();}
   finder.onEndEdit.Invoke("压力响应");overlay.Update();
   Check(Fold(content,"pressure").Expanded,"search expands the parent of a matching child setting");
   Fold(content,"pressure").GetComponent<UI.Button>().onClick.Invoke();overlay.Update();
   Check(!Fold(content,"pressure").Expanded&&content.gameObject.GetComponentsInChildren<UI.Slider>(false).Length==1,"collapsing tablet pressure keeps the matching mouse slider visible");
   finder.onEndEdit.Invoke("");overlay.Update();
   Check(!Fold(content,"pressure").Expanded&&content.gameObject.GetComponentsInChildren<UI.Toggle>(false).Length==9,"clearing search restores normal collapsed layout");
   Fold(content,"layers").GetComponent<UI.Button>().onClick.Invoke();overlay.Update();
   finder.onEndEdit.Invoke("压力响应");overlay.Update();finder.onEndEdit.Invoke("");overlay.Update();
   Check(Fold(content,"layers").Expanded&&!Fold(content,"pressure").Expanded,"temporary search expansion preserves the user's previous manual folds");
   nav[1].onClick.Invoke();nav[0].onClick.Invoke();overlay.Update();
   Check(Fold(content,"layers").Expanded,"switching categories keeps manual folds for the current session");
   Fold(content,"layers").GetComponent<UI.Button>().onClick.Invoke();overlay.Update();
   var hint=content.gameObject.GetComponentsInChildren<OverlayHint>(false).First();hint.OnPointerEnter(null);overlay.Update();
   Check(root.GetComponentsInChildren<U.RectTransform>(false).Any(t=>t.gameObject.name=="功能说明"),"feature explanation appears only on explicit hover");
   hint.OnPointerExit(null);Check(!root.GetComponentsInChildren<U.RectTransform>(false).Any(t=>t.gameObject.name=="功能说明"),"feature explanation closes on pointer exit");
   var stabilize=content.gameObject.GetComponentsInChildren<UI.Toggle>(false).Single(t=>t.gameObject.name=="开关-抑制线条抖动");
   bool before=owner.Settings.Stabilize;int saves=owner.Saves;stabilize.isOn=!before;stabilize.onValueChanged.Invoke(!before);
   Check(owner.Settings.Stabilize!=before&&owner.Saves>saves,"production toggle writes its setting and schedules persistence");
   foreach(string theme in new[]{"星夜","晨光","海盐"})
   {
    owner.Settings.Theme=theme;overlay.Update();
    var surface=content.gameObject.GetComponentsInChildren<UI.Image>(false).First(i=>i.gameObject.name.StartsWith("设置卡片-"));
    var text=surface.gameObject.GetComponentsInChildren<UI.Text>(false).First();
    Check(Math.Abs(surface.color.grayscale-text.color.grayscale)>.25f,"setting contrast remains readable in "+theme);
    Render(frame,Path.Combine(output,"overlay-theme-"+theme+".png"));
   }
   var swatch=root.GetComponentsInChildren<ColorDrag>(true).First();var color=swatch.GetComponent<UI.Image>().color;
   overlay.RefreshTheme();overlay.Update();Check(swatch.GetComponent<UI.Image>().color.r==color.r,"theme refresh preserves palette swatches");
   owner.PaletteOpen=true;GameAccess.Ready=true;owner.Settings.PopupPalette=true;overlay.Update();var palette=Field<U.GameObject>(overlay,"palettePanel");
   Check(palette.activeSelf,"enabled quick palette opens on editable canvas");owner.Settings.PopupPalette=false;overlay.Update();Check(!palette.activeSelf,"turning off quick-palette master hides an already-open palette");
   owner.Settings.PopupPalette=true;owner.EditingBusy=true;overlay.Update();Check(!palette.activeSelf,"automation or replay cannot use quick palette to change drawing color");owner.EditingBusy=false;GameAccess.Ready=false;owner.PaletteOpen=false;
   foreach(var size in new[]{new Size(800,600),new Size(1280,720),new Size(1920,1080),new Size(2560,1440)})foreach(float scale in new[]{.75f,1f,2f})
   {
    U.Screen.width=size.Width;U.Screen.height=size.Height;owner.Settings.UiScale=scale;overlay.Update();float factor=root.GetComponent<UI.CanvasScaler>().scaleFactor;
    Check(1074*factor<=size.Width+.1f&&830*factor<=size.Height+.1f,"panel fits "+size.Width+"x"+size.Height+" at UI scale "+scale);
   }
   nav[0].onClick.Invoke();overlay.Update();
   UnityEngine.EventSystems.EventSystem.current=new UnityEngine.EventSystems.EventSystem();
   UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject=finder.gameObject;
   owner.Menu=false;overlay.MenuVisibilityChanged();overlay.Update();
   Check(!frame.activeSelf&&UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject==null,"menu close hides the panel and releases its stale input selection");
   owner.Menu=true;overlay.Update();Check(frame.activeSelf,"menu reopens after its search field had focus");
   // A modal remains a dim overlay after theme refresh; no confirm callback runs.
   U.Screen.width=1600;U.Screen.height=900;owner.Settings.Theme="星夜";
   overlay.GetType().GetMethod("Confirm",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(overlay,new object[]{"确认框离线检查",(Action)(()=>{throw new Exception("must not execute");})});overlay.Update();
   var blocker=root.GetComponentsInChildren<UI.Image>(true).Last(i=>i.gameObject.name=="助手确认遮罩");
   Check(blocker.color.a<.5f&&blocker.color.r==0,"modal dimming survives theme refresh");
   var target=(U.RectTransform)frame.transform;target.anchoredPosition=new U.Vector2(-900,500);OverlayDrag.ClampToCanvas(root.GetComponent<U.Canvas>(),target);
   Check(target.anchoredPosition.x==0&&target.anchoredPosition.y==0,"drag clamping ignores tall clipped scroll children");
   Check(U.GameObject.All.Where(g=>!g.Dead&&g.transform.parent==null).All(g=>g==root),"all overlay objects belong to the independent canvas");
  InputChecks.Run(Check,owner,overlay,output);
  }
  File.WriteAllText(Path.Combine(output,"report.json"),JsonConvert.SerializeObject(new{ok=true,checks=checks.Count,details=checks,production_ui_builder=true,host="inert uGUI layout/event shim",unity_runtime_loaded=false,visible_window_opened=false,game_started=false,os_input=false},Formatting.Indented));
  Console.WriteLine(checks.Count+" overlay layout/event checks passed. Inert host; Unity rendering/input still requires user testing.");
 }
 static void ValidateRows(U.RectTransform content)
 {
  var rows=content.Children.Where(t=>!t.gameObject.Dead&&t.gameObject.activeSelf).Cast<U.RectTransform>().ToArray();
  foreach(var row in rows)
  {
   var p=row.Position;Check(p.x>=-.1f&&p.x+row.rect.width<=content.rect.width+.1f&&-row.anchoredPosition.y+row.rect.height<=content.rect.height+.1f,"row stays inside its layout container: "+row.gameObject.name);
   if(row.gameObject.name.StartsWith("展开配置-"))ValidateRows(row);
  }
 }
 static OverlayFold Fold(U.RectTransform content,string key)=>content.gameObject.GetComponentsInChildren<OverlayFold>(false).Single(fold=>fold.Key==key);
 static Color C(U.Color c)=>Color.FromArgb((int)(255*U.Mathf.Clamp01(c.a)),(int)(255*U.Mathf.Clamp01(c.r)),(int)(255*U.Mathf.Clamp01(c.g)),(int)(255*U.Mathf.Clamp01(c.b)));
 static GraphicsPath Rounded(RectangleF r,float radius)
 {
  var path=new GraphicsPath();float d=Math.Min(radius*2,Math.Min(r.Width,r.Height));
  if(d<1){path.AddRectangle(r);return path;}
  path.AddArc(r.X,r.Y,d,d,180,90);path.AddArc(r.Right-d,r.Y,d,d,270,90);path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);path.AddArc(r.X,r.Bottom-d,d,d,90,90);path.CloseFigure();return path;
 }
 internal static void Render(U.GameObject frame,string path)
 {var size=((U.RectTransform)frame.transform).rect;using(var bitmap=new Bitmap(Math.Max(1,(int)size.width),Math.Max(1,(int)size.height)))using(var g=Graphics.FromImage(bitmap)){g.Clear(Color.White);g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;Paint(g,frame,0,0,true);bitmap.Save(path,ImageFormat.Png);}}
 static void Paint(Graphics g,U.GameObject go,float x,float y,bool root=false)
 {
  if(go.Dead||!go.activeSelf)return;var rect=(U.RectTransform)go.transform;var offset=root?U.Vector2.zero:rect.Position;x+=offset.x;y+=offset.y;
  var r=new RectangleF(x,y,rect.rect.width,rect.rect.height);if(r.Width<=0||r.Height<=0)return;var state=g.Save();
  if(go.GetComponent<UI.RectMask2D>()!=null)g.SetClip(r,CombineMode.Intersect);
  var image=go.GetComponent<UI.Image>();if(image!=null&&image.color.a>0){using(var shape=Rounded(r,Math.Min(12,r.Height/2)))using(var b=new SolidBrush(C(image.color)))g.FillPath(b,shape);}
  var raw=go.GetComponent<UI.RawImage>();if(raw?.texture?.Data!=null)using(var ms=new MemoryStream(raw.texture.Data))using(var art=Image.FromStream(ms))g.DrawImage(art,r);
  var text=go.GetComponent<UI.Text>();if(text!=null)
  {
   var input=go.transform.parent?.GetComponent<TMPro.TMP_InputField>();string value=input!=null&&!string.IsNullOrEmpty(input.text)?input.text:text.text;
   using(var font=new Font("Microsoft YaHei UI",text.fontSize,text.fontStyle==U.FontStyle.Bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))using(var b=new SolidBrush(C(text.color)))using(var format=new StringFormat{LineAlignment=StringAlignment.Center,Alignment=text.alignment==U.TextAnchor.MiddleCenter?StringAlignment.Center:text.alignment==U.TextAnchor.MiddleRight?StringAlignment.Far:StringAlignment.Near,Trimming=StringTrimming.EllipsisCharacter})g.DrawString(value,font,b,r,format);
  }
  foreach(var child in go.transform.Children.ToArray())Paint(g,child.gameObject,x,y);g.Restore(state);
 }
}
