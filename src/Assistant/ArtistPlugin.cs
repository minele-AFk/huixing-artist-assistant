using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using BepInEx;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Huixing.Artist
{
    [BepInPlugin("local.huixing.artist","绘星画师助手","0.2.8")]
    public sealed partial class ArtistPlugin:BaseUnityPlugin
    {
        internal static ArtistPlugin Instance;
        internal Settings Settings=new Settings();internal bool Compatible,Menu=false,MouseThrough;
        bool adapterBusy;Type adapterType;System.Reflection.FieldInfo adapterJob,adapterOwner;
        internal bool AdapterBusy
        {
            get
            {
                if(BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue("local.huixing.drawguess",out var info)&&info.Instance!=null)
                {
                    if(adapterType!=info.Instance.GetType()){adapterType=info.Instance.GetType();adapterJob=AccessTools.Field(adapterType,"job");adapterOwner=AccessTools.Field(adapterType,"foregroundOwner");}
                    if(adapterJob?.GetValue(info.Instance)!=null||adapterOwner?.GetValue(info.Instance)!=null)return true;
                }
                return adapterBusy;
            }
            set{adapterBusy=value;}
        }
        internal readonly CanvasView View=new CanvasView();internal readonly GeometryWork Work=new GeometryWork();readonly NativePalette nativePalette=new NativePalette();internal SnapshotService Captures;internal OverlayPanel Overlay;
        internal string Status="就绪",Root;Harmony harmony;DrawModule lastModule;DrawableSurface lastSurface;int lastDrawingId;bool lastReady;float nextSave,nextBridge,nextOverlay;int overlayAttempts;
        internal readonly List<string> Hooks=new List<string>();readonly HashSet<Color32> sampled=new HashSet<Color32>();readonly CanvasColorPicker colorPicker=new CanvasColorPicker();bool picking;ulong pickR,pickG,pickB;
        internal readonly System.Collections.Concurrent.ConcurrentQueue<Action> MainQueue=new System.Collections.Concurrent.ConcurrentQueue<Action>();
        bool lastFastPicker;int nativePickFrame=-1;
        internal bool EditingBusy=>AdapterBusy||(Captures?.Replaying??false)||Work.Busy;
        internal void Notice(string value){Status=value;Logger.LogInfo(value);}
        internal void Run(Action action){try{action();}catch(Exception e){Status=e.GetBaseException().Message;Logger.LogWarning(e);}}
        void Awake()
        {try{Initialize();}catch(Exception error){Logger.LogError("助手初始化失败："+error);Status="初始化失败："+error.GetBaseException().Message;}}
        void Initialize()
        {
            Instance=this;Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"HuixingArtist");Directory.CreateDirectory(Root);
            try{if(File.Exists(Path.Combine(Root,"settings.json")))Settings=Storage.Read<Settings>(Path.Combine(Root,"settings.json"));Settings.Validate();}
            catch(Exception e){string file=Path.Combine(Root,"settings.json");if(File.Exists(file)){string backup=Path.Combine(Root,"backups","settings-invalid-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".json");Directory.CreateDirectory(Path.GetDirectoryName(backup));File.Copy(file,backup);}Settings=new Settings();Notice("配置读取失败，原文件已备份，使用默认值："+e.Message);}
            Captures=new SnapshotService(Root);colorPicker.MapScreen=View.MapScreen;
            using(var f=File.OpenRead(typeof(DrawModule).Assembly.Location))using(var hash=SHA256.Create())Compatible=BitConverter.ToString(hash.ComputeHash(f)).Replace("-","")=="8D2A8BCBD18E38E82A7D8B15FC68B13E0BF0FC8FDBBA509DD493A8CC09D2C77E";
            if(!Compatible){Notice("游戏版本尚未适配，增强功能已停用");return;}
            harmony=new Harmony("local.huixing.artist");
            try{InstallHooks();if(HookErrors>0)throw new InvalidOperationException("存在未成功挂接的接口");}
            catch(Exception error){harmony.UnpatchSelf();Compatible=false;Notice("助手接口未就绪，已撤销挂接："+error.GetBaseException().Message);return;}
            InputSystem.onEvent+=DrawingHooks.PenEvent;
            SceneManager.sceneLoaded+=OnSceneLoaded;
            KeyboardInput.Initialize();
            Notice("绘星画师助手已加载；右 Shift / F6 显示菜单");
        }
        internal void SaveSoon(){nextSave=Time.realtimeSinceStartup+.5f;}
        int tickCount;string tickError="";float nextProbe;
        void Update()
        {KeyboardInput.EnsureFrame();tickCount++;try{Tick();Overlay?.Update();Probe();tickError="";}catch(Exception error){if(tickError!=error.ToString())Logger.LogError(error);tickError=error.ToString();Status="助手暂停本帧处理："+error.GetBaseException().Message;}}
        void OnApplicationFocus(bool focused){KeyboardInput.FocusChanged();if(focused)GameAccess.RepairStaleInputSelection();picking=false;ClearPickSamples();colorPicker.Reset();CancelColorDrag();}
        void OnSceneLoaded(Scene scene,LoadSceneMode mode){KeyboardInput.FocusChanged();GameAccess.RepairStaleInputSelection();DrawingHooks.Reset();}
        void Probe()
        {
            if(Time.realtimeSinceStartup<nextProbe||!File.Exists(Path.Combine(Root,"diagnostics.enable")))return;nextProbe=Time.realtimeSinceStartup+1;
            try
            {
                var m=GameAccess.Module;
                Storage.Write(Path.Combine(Root,"runtime-diagnostics.json"),new{utc=DateTime.UtcNow,tickCount,tickError,inputEvents=KeyboardInput.Events,keyEvents=KeyboardInput.KeyEvents,lastKey=KeyboardInput.Last,inputFont=Overlay?.DebugFont,selectedUi=UnityEngine.EventSystems.EventSystem.current?.currentSelectedGameObject?.name,selectedUiActive=GameAccess.SelectedUiActive,typing=GameAccess.Typing,unconfirmedHeld=KeyboardInput.UnconfirmedHeld,focused=Application.isFocused,Menu,Status,screen=new[]{Screen.width,Screen.height},mouse=new{x=GameAccess.Pointer.x,y=GameAccess.Pointer.y},uiScale=UiScale,ready=GameAccess.Ready,mode=GameAccess.Mode,selected=m?.SelectedLayer,color=m==null?"":ColorUtility.ToHtmlStringRGBA(m.GetActiveColorToUse()),layers=m is LayerDrawModule layer?Enumerable.Range(0,layer.TotalLayers).Select(i=>new{layer=i,visible=GameAccess.Visible(i)}).ToArray():null,drawn=m==null?null:GameAccess.Owned(m).Where(d=>d!=null).Take(5).Select(d=>new{type=d.DrawType.ToString(),layer=d.Layer,deleted=d.IsMarkedAsDeleted,color=ColorUtility.ToHtmlStringRGBA(d.RGBColor),points=d.GetRawPoints().Take(3).Select(p=>new{x=p.x,y=p.y}).ToArray()}).ToArray()});
            }catch(Exception e){Logger.LogWarning("诊断写入："+e.Message);}
        }
        void Tick()
        {
            if(Compatible&&Overlay==null&&overlayAttempts<3&&Time.realtimeSinceStartup>=nextOverlay&&UnityEngine.EventSystems.EventSystem.current!=null)
            {
                // BepInEx starts before TMP settings/fonts in the game's scene.
                // Reuse a loaded native font as a read-only resource for our UI.
                var labels=UnityEngine.Object.FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None).Where(t=>t.font!=null).ToArray();
                var label=labels.FirstOrDefault(t=>t.text.Any(c=>c>=0x4e00&&c<=0x9fff))??labels.FirstOrDefault();
                if(label!=null){overlayAttempts++;nextOverlay=Time.realtimeSinceStartup+2;Overlay=new OverlayPanel(this,label.font);}
            }
            while(MainQueue.TryDequeue(out var action))Run(action);
            Captures?.TickReplay();
            if(nextSave>0&&Time.realtimeSinceStartup>=nextSave){nextSave=0;Run(()=>{Settings.Validate();Storage.Write(Path.Combine(Root,"settings.json"),Settings);});}
            if(!Compatible)return;
            if(Time.realtimeSinceStartup>nextBridge)
            {
                nextBridge=Time.realtimeSinceStartup+.5f;AdapterBusy=false;
                string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Huixing","bridge","heartbeat.json");
                try{if(File.Exists(path)&&DateTime.UtcNow-File.GetLastWriteTimeUtc(path)<TimeSpan.FromSeconds(5)){var obj=Storage.Read<Newtonsoft.Json.Linq.JObject>(path);string state=(string)obj["state"];AdapterBusy=state=="drawing"||state=="paused"||(bool?)obj["foreground_palette_busy"]==true;}}catch(IOException){}catch(Newtonsoft.Json.JsonException){}
            }
            Work.Tick();nativePalette.Tick(Settings.PopupPalette&&!EditingBusy&&!View.FullScreen);
            if(!Application.isFocused)return;
            if(ProcessShortcutRecording())return;
            // F6 is the backup menu key unless remapped to a native action.
            // Right Shift is also always available when closing the assistant.
            if(ProcessMenuShortcut(GameAccess.Typing))Logger.LogInfo("助手菜单"+(Menu?"打开":"关闭")+"；按键="+KeyboardInput.Last+"；键盘事件="+KeyboardInput.Events);
            var module=GameAccess.Module;int drawingId=0;
            bool ready=GameAccess.Ready&&GameAccess.TryDrawingId(module,out drawingId);
            if(ready&&(!lastReady||lastModule!=module||lastSurface!=module.DrawSurface||lastDrawingId!=drawingId))
            {DrawingRevision++;picking=false;ClearPickSamples();colorPicker.Reset();DrawingHooks.Reset();Overlay?.RefreshTheme();}
            lastReady=ready;lastModule=module;lastSurface=ready?module.DrawSurface:null;lastDrawingId=drawingId;
            bool fast=Settings.Picker&&Settings.FastPicker&&Settings.UnlockPicker&&!View.FullScreen;
            if(ready&&GameAccess.Idle&&lastFastPicker!=fast){lastFastPicker=fast;GameAccess.Module.ActivateTool(GameAccess.Module.ActiveDrawTool,true,false);}
            View.Tick(Settings,OverUi||EditingBusy);
            RuntimePrivacy();
            ProcessLayerShortcuts();
            if(Settings.SkipPresentation&&!GameAccess.Typing&&!OverUi&&AssistantKeyDown("skip"))Run(Skip);
            TickColorDrop();
            BucketInput.Tick();
            if(!ready||GameAccess.Typing||EditingBusy||ColorDragActive){picking=false;ClearPickSamples();colorPicker.Reset();return;}
            bool brushRight=DrawingHooks.PressureButton(GameAccess.Module,true);
            if(brushRight)DrawingHooks.PressTip();
            if(brushRight&&picking){picking=false;ClearPickSamples();}
            if(Settings.RightMenu&&!brushRight&&!OverUi&&Mouse.current!=null&&Mouse.current.rightButton.wasReleasedThisFrame&&!MouseOverCanvas()&&!View.FullScreen)Menu=!Menu;
            ProcessDrawingShortcutActions();
            bool pickHeld=Settings.Picker&&!View.FullScreen&&((Settings.RightPicker&&!brushRight&&Mouse.current!=null&&Mouse.current.rightButton.isPressed)||(Settings.KeyboardPicker&&GameAccess.KeyHeld(Settings.Keys["picker"])&&ShortcutAllowed("picker")));
            if(picking&&!pickHeld)
            {
                picking=false;if(sampled.Count>0)GameAccess.Module.SetRGBColor(new Color(pickR/(255f*sampled.Count),pickG/(255f*sampled.Count),pickB/(255f*sampled.Count)),true,false,false,false);
            }
            if(OverUi||!GameAccess.Idle)return;
            ProcessBrushSlots();
            ProcessBrushWheel();
            if(Settings.Picker&&!View.FullScreen)
            {
                if(pickHeld){bool fresh=!picking;if(fresh)ClearPickSamples();picking=true;Pick(fresh);}

            }
        }
        internal void TogglePalette()
        {if(!Settings.PopupPalette||!GameAccess.Ready||EditingBusy)return;if(nativePalette.Toggle(GameAccess.Module,GameAccess.Pointer))PaletteOpen=false;else PaletteOpen=!PaletteOpen;}
        internal bool MouseOverCanvas()=>MouseOverCanvas(GameAccess.Pointer);
        internal bool MouseOverCanvas(Vector2 point)=>GameAccess.Ready&&GameAccess.Module.DrawSurface.ContainsPoint(point,Camera.main)&&colorPicker.OverSurface(GameAccess.Module,point);
        internal DrawableElement FindBucketTarget(DrawModule module,Vector2 point)=>colorPicker.FillTarget(module,DrawingRevision,point);
        internal void PickNative(DrawModule module)
        {
            if(nativePickFrame==Time.frameCount||!DrawInput.PointerPositionScreen(out var screen)||OverUi)return;
            if(!colorPicker.Pick(module,DrawingRevision,screen,true,Settings.WhiteBlank,out var color))return;
            nativePickFrame=Time.frameCount;module.SetRGBColor(color,true,false,false,false);module.ActivateDropper(DrawingToolTrigger.System);
        }
        void ClearPickSamples(){sampled.Clear();pickR=pickG=pickB=0;}
        void Pick(bool fresh)
        {
            if(!colorPicker.Pick(GameAccess.Module,DrawingRevision,GameAccess.Pointer,fresh,Settings.WhiteBlank,out var color))return;
            var value=(Color32)color;if(sampled.Add(value)){pickR+=value.r;pickG+=value.g;pickB+=value.b;}
            if(GameAccess.Module.GetActiveColorToUse()!=color)GameAccess.Module.SetRGBColor(color,true,false,true,false);
        }
        void OnDestroy()
        {
            InputSystem.onEvent-=DrawingHooks.PenEvent;SceneManager.sceneLoaded-=OnSceneLoaded;Captures?.CancelReplay();Work.Dispose();ModeLayers.Restore();nativePalette.Dispose();View.Reset();harmony?.UnpatchSelf();RestorePrivacy();DrawingHooks.Reset();BrushRange.Restore();
            KeyboardInput.Dispose();colorPicker.Reset();
            Overlay?.Dispose();
            if(hintFont!=null)UnityEngine.Object.Destroy(hintFont);
            if(Root!=null)try{Storage.Write(Path.Combine(Root,"settings.json"),Settings);}catch(IOException){}
            if(Instance==this)Instance=null;
        }
        internal static bool LoadPng(Texture2D texture,byte[] data)
        {
            var type=Type.GetType("UnityEngine.ImageConversion, UnityEngine.ImageConversionModule",true);
            var method=type.GetMethod("LoadImage",new[]{typeof(Texture2D),typeof(byte[]),typeof(bool)});
            return method!=null&&(bool)method.Invoke(null,new object[]{texture,data,false});
        }
    }
}
