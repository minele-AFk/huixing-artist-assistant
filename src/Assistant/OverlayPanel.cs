using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using UnityEngine.InputSystem;
namespace Huixing.Artist
{
    // The entire UI belongs to this canvas; native game UI is never restyled.
    internal sealed class OverlayPanel:IDisposable
    {
        const string Version="0.2.8";
        readonly ArtistPlugin owner;readonly GameObject root,main,layerPanel,layerRestore,palettePanel;readonly GraphicRaycaster raycaster;readonly Text layerRestoreText,layerCollapseText;
        readonly RectTransform content;RectTransform layout;readonly Text status,pageTitle;readonly Font font;readonly TMP_FontAsset inputFont;readonly ScrollRect scroll;
        readonly Button[] navigation=new Button[7];readonly TMP_InputField finder;readonly OverlayVisuals visuals;
        readonly Text[] layerLabels=new Text[3];readonly Toggle[] layerVisible=new Toggle[3];
        readonly string[] names={"绘画工具","画布交互","对局辅助","画作快照","外观主题","偏好设置","关于绘星"};
        readonly List<RaycastResult> hits=new List<RaycastResult>();int page,snapshotPage,visibleRows,lastWidth,lastHeight;float y,lastScale;int blockUntil;string search="",appliedTheme="",previewPath="";Texture2D preview;GameObject helpBox;bool wasPalette,lastMenu;
        readonly HashSet<string> expanded=new HashSet<string>(),searchCollapsed=new HashSet<string>();bool lastCaptureBusy,lastWorkBusy;
        float RowWidth=>layout.sizeDelta.x-16;
        Color ink=new Color(.2f,.17f,.27f),paper=new Color(.98f,.97f,.99f),accent=new Color(.46f,.36f,.67f);
        Settings S=>owner.Settings;
        internal OverlayPanel(ArtistPlugin plugin,TMP_FontAsset nativeFont)
        {
            owner=plugin;font=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei","SimHei","Arial"},18);inputFont=nativeFont;
            try
            {
                visuals=new OverlayVisuals();
                root=new GameObject("HuixingArtist.IndependentOverlay",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
                UnityEngine.Object.DontDestroyOnLoad(root);var canvas=root.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=30000;
                var scaler=root.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ConstantPixelSize;
                raycaster=root.GetComponent<GraphicRaycaster>();
                var opener=Panel("助手入口",root.transform,new Vector2(-176,-16),160,36,Tone.Clear);opener.anchorMin=opener.anchorMax=new Vector2(1,1);
                Button(opener,"✦ 绘星助手 · F6",0,0,160,36,()=>{owner.MouseThrough=false;owner.Menu=!owner.Menu;main.SetActive(owner.Menu);},true);
                var frame=Panel("独立助手面板",root.transform,new Vector2(28,-60),1010,720);main=frame.gameObject;
                var shadow=frame.gameObject.AddComponent<Shadow>();shadow.effectColor=new Color(.14f,.1f,.23f,.22f);shadow.effectDistance=new Vector2(0,-5);
                var rail=Panel("侧边导航",frame,Vector2.zero,190,720,Tone.Rail);
                Label(rail,"✦",20,-24,36,44,32,Tone.Accent);Label(rail,"绘星",64,-22,100,36,27).fontStyle=FontStyle.Bold;
                Label(rail,"画 师 助 手",65,-59,110,24,12,Tone.Muted);

                for(int i=0;i<names.Length;i++)
                {
                    int n=i;navigation[i]=Button(rail,names[i],14,-150-i*54,162,44,()=>SelectPage(n));
                    var text=navigation[i].GetComponentInChildren<Text>();text.alignment=TextAnchor.MiddleLeft;((RectTransform)text.transform).anchoredPosition=new Vector2(24,0);
                    ((RectTransform)text.transform).sizeDelta=new Vector2(130,44);
                }
                Label(rail,"右 Shift / F6",24,-656,145,32,12,Tone.Muted);
                var hero=Panel("星光画室",frame,new Vector2(210,-18),782,140,Tone.Soft);hero.gameObject.AddComponent<RectMask2D>();
                if(visuals.Art!=null)
                {
                    var art=new GameObject("原创画师插画",typeof(RectTransform),typeof(RawImage));art.transform.SetParent(hero,false);var r=(RectTransform)art.transform;
                    r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);r.anchoredPosition=Vector2.zero;r.sizeDelta=new Vector2(782,261);
                    var picture=art.GetComponent<RawImage>();picture.texture=visuals.Art;picture.raycastTarget=false;
                }
                Label(hero,"H U I X I N G  /  A T E L I E R",22,-12,400,24,11,Tone.Accent);
                pageTitle=Label(hero,names[0],22,-43,445,43,29);pageTitle.fontStyle=FontStyle.Bold;

                DragHandle(frame,frame,198,-10,750,142);
                Button(frame,"×",949,-28,32,32,()=>{owner.Menu=false;main.SetActive(false);});
                finder=Entry(frame,214,-174,722,38,"","搜索",v=>ApplySearch(v));
                Button(frame,"×",944,-174,40,38,()=>ApplySearch(""));
                var viewport=Panel("滚动区",frame,new Vector2(210,-228),768,414,Tone.Clear);viewport.gameObject.AddComponent<RectMask2D>();
                content=Panel("设置内容",viewport,Vector2.zero,760,414,Tone.Clear);content.GetComponent<Image>().raycastTarget=false;
                scroll=viewport.gameObject.AddComponent<ScrollRect>();scroll.viewport=viewport;scroll.content=content;scroll.horizontal=false;scroll.vertical=true;scroll.scrollSensitivity=32;scroll.movementType=ScrollRect.MovementType.Clamped;
                var track=Panel("滚动条",frame,new Vector2(984,-228),6,414,Tone.Soft);var thumb=Panel("滚动条柄",track,Vector2.zero,6,80,Tone.Accent);thumb.sizeDelta=Vector2.zero;thumb.pivot=new Vector2(.5f,.5f);
                var bar=track.gameObject.AddComponent<Scrollbar>();bar.handleRect=thumb;bar.targetGraphic=thumb.GetComponent<Image>();bar.direction=Scrollbar.Direction.BottomToTop;scroll.verticalScrollbar=bar;scroll.verticalScrollbarVisibility=ScrollRect.ScrollbarVisibility.AutoHide;
                Panel("底部分隔",frame,new Vector2(226,-658),750,1,Tone.Line);
                status=Label(frame,"",228,-670,615,34,13,Tone.Muted);Label(frame,"v"+Version,872,-670,100,34,12,Tone.Muted);
                var layer=Panel("独立图层窗",root.transform,new Vector2(-330,-180),310,244);layer.anchorMin=layer.anchorMax=new Vector2(1,1);layerPanel=layer.gameObject;
                Label(layer,"图层",16,-9,180,30,18).fontStyle=FontStyle.Bold;DragHandle(layer,layer,0,0,250,42);
                layerCollapseText=Button(layer,"收起",232,-10,66,28,owner.ToggleLayerWindow).GetComponentInChildren<Text>();
                for(int i=0;i<3;i++)
                {
                    int index=2-i;float top=-48-i*54;
                    var b=Button(layer,LayerName(index),12,top,100,42,()=>owner.Run(()=>{GameAccess.SelectLayer(index);Update();}));layerLabels[index]=b.GetComponentInChildren<Text>();
                    layerVisible[index]=Toggle(layer,"显示",120,top,100,42,true,v=>owner.Run(()=>GameAccess.SetVisible(index,v)));
                    Button(layer,"清空",234,top,64,42,()=>Confirm("只清空 "+LayerName(index)+"？其他层保留。",()=>{GameAccess.ClearLayer(index);}));
                }
                Label(layer,"1–3 选层 · 左Alt + 1–3 换色",12,-211,286,24,12,Tone.Muted);
                var restore=Button(root.transform,"展开图层",0,0,150,38,owner.ToggleLayerWindow);
                layerRestore=restore.gameObject;layerRestore.name="收起后的图层入口";layerRestoreText=restore.GetComponentInChildren<Text>();
                var restoreRect=(RectTransform)restore.transform;restoreRect.anchorMin=restoreRect.anchorMax=new Vector2(1,1);
                restoreRect.anchoredPosition=layer.anchoredPosition;
                var compactDrag=restore.gameObject.AddComponent<OverlayDrag>();compactDrag.Target=layer;compactDrag.Surface=restoreRect;compactDrag.Canvas=root.GetComponent<Canvas>();
                var palette=Panel("独立调色盘",root.transform,new Vector2(650,-285),325,198);palettePanel=palette.gameObject;Label(palette,"随手调色",14,-8,245,30,18).fontStyle=FontStyle.Bold;
                DragHandle(palette,palette,0,0,260,40);Button(palette,"×",280,-8,30,30,()=>owner.PaletteOpen=false);
                string[] colors={"#222138","#FFFFFF","#D52338","#F2A65A","#F0D56D","#73AF75","#52B9B3","#578CE0","#8D73C5","#D884B6","#A98467","#AAB2C8"};
                for(int i=0;i<colors.Length;i++)
                {Color color;ColorUtility.TryParseHtmlString(colors[i],out color);var chip=Button(palette,"",12+(i%4)*77,-48-(i/4)*46,68,36,()=>{if(GameAccess.Ready)GameAccess.Module.SetRGBColor(color);});UnityEngine.Object.Destroy(chip.GetComponent<OverlayTone>());chip.GetComponent<Image>().color=color;var drag=chip.gameObject.AddComponent<ColorDrag>();drag.Owner=owner;drag.Color=color;}
                Build();Update();
            }
            catch{if(root!=null)UnityEngine.Object.Destroy(root);visuals?.Dispose();if(font!=null)UnityEngine.Object.Destroy(font);throw;}
        }
        void SelectPage(int n)
        {page=n;searchCollapsed.Clear();HideHelp();if(n==6){S.LastSeenVersion=Version;owner.SaveSoon();}search="";finder.SetTextWithoutNotify("");Build();}
        void DragHandle(RectTransform target,Transform parent,float x,float top,float width,float height)
        {var area=Panel("助手拖动标题",parent,new Vector2(x,top),width,height,Tone.Clear);var drag=area.gameObject.AddComponent<OverlayDrag>();drag.Target=target;drag.Canvas=root.GetComponent<Canvas>();}
        void Role(Component component,Tone role){var marker=component.GetComponent<OverlayTone>()??component.gameObject.AddComponent<OverlayTone>();marker.Role=role;}
        RectTransform Panel(string name,Transform parent,Vector2 position,float width,float height,Tone role=Tone.Paper)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(Image));go.transform.SetParent(parent,false);var rect=(RectTransform)go.transform;rect.anchorMin=rect.anchorMax=new Vector2(0,1);rect.pivot=new Vector2(0,1);rect.anchoredPosition=position;rect.sizeDelta=new Vector2(width,height);
            var image=go.GetComponent<Image>();image.sprite=visuals.Rounded;image.type=Image.Type.Sliced;image.color=role==Tone.Clear?Color.clear:paper;Role(image,role);return rect;
        }
        Text Label(Transform parent,string text,float x,float top,float width,float height,int size=16,Tone role=Tone.Ink)
        {
            var go=new GameObject("说明",typeof(RectTransform),typeof(Text));go.transform.SetParent(parent,false);var rect=(RectTransform)go.transform;rect.anchorMin=rect.anchorMax=new Vector2(0,1);rect.pivot=new Vector2(0,1);rect.anchoredPosition=new Vector2(x,top);rect.sizeDelta=new Vector2(width,height);
            var label=go.GetComponent<Text>();label.font=font;label.fontSize=size;label.text=text;label.color=ink;label.supportRichText=false;label.alignment=TextAnchor.MiddleLeft;label.raycastTarget=false;label.horizontalOverflow=HorizontalWrapMode.Wrap;Role(label,role);return label;
        }
        Button Button(Transform parent,string text,float x,float top,float width,float height,Action action,bool primary=false)
        {
            var rect=Panel("按钮-"+text,parent,new Vector2(x,top),width,height,primary?Tone.Accent:Tone.Soft);var button=rect.gameObject.AddComponent<Button>();
            var label=Label(rect,text,text.Length==1?0:12,0,text.Length==1?width:width-24,height,text.Length==1?20:15,primary?Tone.OnAccent:Tone.Ink);label.alignment=TextAnchor.MiddleCenter;
            button.onClick.AddListener(()=>{blockUntil=Time.frameCount+2;owner.Run(action);});return button;
        }
        Toggle Toggle(Transform parent,string text,float x,float top,float width,float height,bool value,Action<bool> changed)
        {
            var row=Panel("开关-"+text,parent,new Vector2(x,top),width,height,Tone.Clear);var toggle=row.gameObject.AddComponent<Toggle>();toggle.transition=Selectable.Transition.None;
            if(text!="")Label(row,text,0,0,width-62,height,15);
            var track=Panel("开关轨道",row,new Vector2(width-46,-(height-26)/2),46,26,Tone.Clear);
            var knob=Panel("开关圆点",track,new Vector2(value?23:3,-3),20,20,Tone.OnAccent);var check=Panel("状态标记",track,Vector2.zero,1,1,Tone.Clear);
            toggle.targetGraphic=track.GetComponent<Image>();toggle.graphic=check.GetComponent<Image>();toggle.SetIsOnWithoutNotify(value);
            var visual=row.gameObject.AddComponent<OverlaySwitch>();visual.Toggle=toggle;visual.Track=track.GetComponent<Image>();visual.Knob=knob;visual.Refresh(accent,Color.Lerp(paper,ink,.2f));
            toggle.onValueChanged.AddListener(v=>{visual.Refresh(accent,Color.Lerp(paper,ink,.2f));blockUntil=Time.frameCount+2;owner.Run(()=>changed(v));owner.SaveSoon();});return toggle;
        }
        bool Matches(string text)=>search==""||text.IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0;
        void Heading(string value){if(search!="")return;Label(layout,value,16,-y,RowWidth-24,30,13,Tone.Muted);y+=36;}
        void Note(string value,int height=52)
        {if(!Matches(value))return;visibleRows++;var row=Panel("提示卡片",layout,new Vector2(8,-y),RowWidth,height+12,Tone.Soft);Label(row,value,14,-4,RowWidth-28,height+4,13,Tone.Muted);y+=height+22;}
        void Command(string text,Action action)
        {
            if(!Matches(text))return;visibleRows++;var button=Button(layout,text,8,-y,RowWidth,44,action);
            var label=button.GetComponentInChildren<Text>();label.alignment=TextAnchor.MiddleLeft;((RectTransform)label.transform).sizeDelta=new Vector2(RowWidth-54,44);
            Label(button.transform,"›",RowWidth-33,0,20,44,23,Tone.Accent);y+=52;
        }
        void ApplySearch(string value)
        {
            value=value.Trim();if(search!=value)searchCollapsed.Clear();search=value;finder.SetTextWithoutNotify(value);Build();
        }
        void Feature(string field,string label,string help=null,string key=null,string title=null,Action configure=null)
        {
            if(configure==null){Setting(field,label,help);return;}
            bool matching=Matches(label+" "+help),open=search!=""?!searchCollapsed.Contains(key):expanded.Contains(key);
            if(!matching&&search=="")return;
            float start=y;int count=visibleRows;
            var row=Setting(field,label,help,true);
            var header=row.gameObject.AddComponent<Button>();header.targetGraphic=row.GetComponent<Image>();
            header.onClick.AddListener(()=>
            {
                blockUntil=Time.frameCount+2;
                if(search!=""){if(!searchCollapsed.Add(key))searchCollapsed.Remove(key);}
                else if(!expanded.Add(key))expanded.Remove(key);
                Build(false);
            });
            var fold=row.gameObject.AddComponent<OverlayFold>();fold.Key=key;fold.Expanded=open;
            Label(row,open?"∨":"›",RowWidth-116,0,38,48,20,Tone.Accent);
            if(open)Role(row,Tone.Soft);
            // Build search matches even when explicitly collapsed, so the parent
            // remains discoverable while the user's fold state is respected.
            if(open||search!="")
            {
                float below=y;int beforeChildren=visibleRows;var parent=layout;
                var group=Panel("展开配置-"+key,parent,new Vector2(24,-y-3),parent.sizeDelta.x-32,1,Tone.Soft);
                layout=group;y=8;string query=search;
                if(matching&&query!="")search="";
                configure();search=query;
                float bodyHeight=y+4;layout=parent;y=below;
                bool childMatch=visibleRows>beforeChildren;
                if(!matching&&!childMatch)
                {
                    row.gameObject.SetActive(false);UnityEngine.Object.Destroy(row.gameObject);
                    group.gameObject.SetActive(false);UnityEngine.Object.Destroy(group.gameObject);
                    visibleRows=count;y=start;return;
                }
                if(open&&childMatch){group.sizeDelta=new Vector2(group.sizeDelta.x,bodyHeight);y+=bodyHeight+9;}
                else{group.gameObject.SetActive(false);UnityEngine.Object.Destroy(group.gameObject);visibleRows=beforeChildren;}
            }
        }
        RectTransform Setting(string field,string label,string detail=null,bool force=false)
        {
            if(!force&&!Matches(label+" "+detail))return null;visibleRows++;var info=typeof(Settings).GetField(field);
            float width=RowWidth;var row=Panel("设置卡片-"+field,layout,new Vector2(8,-y),width,48,Tone.Surface);
            var title=Label(row,label,18,0,width-188,48,15);
            // Only this small child owns the toggle hit area. Clicking the parent
            // feature row expands settings without enabling/disabling the feature.
            var toggle=Toggle(row,"",width-66,0,48,48,(bool)info.GetValue(S),v=>{info.SetValue(S,v);if(field=="ReverseLayers")Build(false);});
            toggle.gameObject.name="开关-"+label;
            if(detail!=null)
            {
                float left=Mathf.Min(width-162,24+title.preferredWidth);
                var hint=Button(row,"?",left,-13,22,22,()=>ShowHelp(detail));Role(hint,Tone.Soft);hint.GetComponentInChildren<Text>().fontSize=14;hint.gameObject.name="说明入口-"+field;
                var hover=hint.gameObject.AddComponent<OverlayHint>();hover.Show=()=>ShowHelp(detail);hover.Hide=HideHelp;
            }
            var line=Panel("行分隔",row,new Vector2(18,-47),width-36,1,Tone.Line);line.GetComponent<Image>().raycastTarget=false;y+=49;return row;
        }
        void ShowHelp(string message)
        {
            HideHelp();var point=GameAccess.Pointer/root.GetComponent<Canvas>().scaleFactor;var size=((RectTransform)root.transform).rect.size;
            var panel=Panel("功能说明",root.transform,new Vector2(Mathf.Clamp(point.x+16,8,Mathf.Max(8,size.x-438)),-Mathf.Clamp(size.y-point.y+12,8,Mathf.Max(8,size.y-112))),430,100,Tone.Surface);
            helpBox=panel.gameObject;panel.GetComponent<Image>().raycastTarget=false;Label(panel,message,16,-8,398,84,15);
            appliedTheme="";
        }
        void HideHelp(){if(helpBox!=null){helpBox.SetActive(false);UnityEngine.Object.Destroy(helpBox);helpBox=null;}}
        void Number(string field,string label,float min,float max)
        {
            if(!Matches(label))return;visibleRows++;var info=typeof(Settings).GetField(field);float value=Convert.ToSingle(info.GetValue(S));
            float width=RowWidth;var card=Panel("数值卡片-"+field,layout,new Vector2(8,-y),width,58,Tone.Surface);Label(card,label,16,-2,230,54,15);
            var valueText=Label(card,value.ToString("0.##"),width-96,-2,76,54,15,Tone.Accent);valueText.alignment=TextAnchor.MiddleRight;
            float barWidth=width-404;var area=Panel("滑块操作区",card,new Vector2(286,-9),barWidth,40,Tone.Clear);
            var track=Panel("滑块轨道",area,new Vector2(10,-17),barWidth-20,6,Tone.Line);track.GetComponent<Image>().raycastTarget=false;
            var fill=Panel("进度",track,Vector2.zero,barWidth-20,6,Tone.Accent);fill.sizeDelta=Vector2.zero;fill.pivot=new Vector2(.5f,.5f);
            var handles=Panel("滑块范围",area,new Vector2(10,0),barWidth-20,40,Tone.Clear);handles.GetComponent<Image>().raycastTarget=false;
            var handle=Panel("拖柄",handles,Vector2.zero,20,20,Tone.Accent);handle.pivot=new Vector2(.5f,.5f);handle.anchorMin=handle.anchorMax=new Vector2(0,.5f);
            var slider=area.gameObject.AddComponent<Slider>();slider.fillRect=fill;slider.handleRect=handle;slider.targetGraphic=handle.GetComponent<Image>();slider.minValue=min;slider.maxValue=max;slider.wholeNumbers=info.FieldType==typeof(int);slider.SetValueWithoutNotify(value);
            slider.onValueChanged.AddListener(v=>{info.SetValue(S,info.FieldType==typeof(int)?(object)Mathf.RoundToInt(v):v);valueText.text=v.ToString("0.##");owner.SaveSoon();});y+=65;
        }
        void Input(string label,string value,Action<string> change)
        {if(!Matches(label))return;visibleRows++;Label(layout,label,12,-y,RowWidth-20,26,13,Tone.Muted);y+=30;Entry(layout,8,-y,RowWidth,40,value,"",change);y+=51;}
        TMP_InputField Entry(Transform parent,float x,float top,float width,float height,string value,string hint,Action<string> change)
        {
            var rect=Panel("输入框",parent,new Vector2(x,top),width,height,Tone.Surface);rect.gameObject.AddComponent<RectMask2D>();
            var textGo=new GameObject("输入文字",typeof(RectTransform),typeof(TextMeshProUGUI));textGo.transform.SetParent(rect,false);var textRect=(RectTransform)textGo.transform;textRect.anchorMin=Vector2.zero;textRect.anchorMax=Vector2.one;textRect.offsetMin=new Vector2(14,3);textRect.offsetMax=new Vector2(-14,-3);
            var text=textGo.GetComponent<TextMeshProUGUI>();text.font=inputFont;text.fontSize=15;text.color=ink;text.raycastTarget=false;text.textWrappingMode=TextWrappingModes.NoWrap;text.alignment=TextAlignmentOptions.MidlineLeft;
            var input=rect.gameObject.AddComponent<TMP_InputField>();input.targetGraphic=rect.GetComponent<Image>();input.textViewport=rect;input.textComponent=text;input.text=value??"";input.characterLimit=2048;input.richText=false;
            var placeholder=Label(rect,hint,14,0,width-28,height,14,Tone.Muted);input.placeholder=placeholder;
            input.onEndEdit.AddListener(v=>{owner.Run(()=>change(v));owner.SaveSoon();});return input;
        }
        void Build(bool reset=true)
        {
            HideHelp();float offset=(1-scroll.verticalNormalizedPosition)*Mathf.Max(0,content.sizeDelta.y-414);foreach(Transform child in content){child.gameObject.SetActive(false);UnityEngine.Object.Destroy(child.gameObject);}y=0;visibleRows=0;layout=content;
            if(page==0)Drawing();else if(page==1)Canvas();else if(page==2)Gameplay();else if(page==3)Snapshots();else if(page==4)Appearance();else if(page==5)Preferences();else About();
            if(visibleRows==0)Note("没有找到「"+search+"」，试试更短的关键词，或清除搜索。",68);
            content.sizeDelta=new Vector2(760,Mathf.Max(414,y+8));float overflow=Mathf.Max(0,content.sizeDelta.y-414);scroll.verticalNormalizedPosition=reset||overflow==0?1:1-Mathf.Clamp(offset,0,overflow)/overflow;
            pageTitle.text=names[page];
            for(int i=0;i<navigation.Length;i++)
            {Role(navigation[i],i==page?Tone.Accent:Tone.Clear);var label=navigation[i].GetComponentInChildren<Text>();Role(label,i==page?Tone.OnAccent:Tone.Ink);label.text=(i==6&&S.LastSeenVersion!=Version?"· ":"")+names[i];}
            appliedTheme="";
        }
        void Drawing()
        {
            if(owner.Work.Busy){Note(owner.Work.Progress);Command("取消几何处理",()=>owner.Work.AbortAll());}
            Feature("Layers","原生图层控制","选择、显示或清空原生三图层。默认层在下次进入画布时生效。","layers","图层设置",()=>
            {Setting("LayerWindow","显示图层窗");Setting("LayerMinimized","收起图层窗");Setting("DigitLayers","展开时 1 / 2 / 3 选层，左Alt + 数字换色");Setting("ReverseLayers","倒序选择图层");Command("默认图层："+LayerName(S.DefaultLayer),()=>{S.DefaultLayer=(S.DefaultLayer+1)%3;owner.SaveSoon();Build(false);});});
            Feature("Pressure","数位板压感增强","实验功能；先开启 Windows Ink 和游戏压感。实际压力效果需使用数位笔确认。","pressure","压感设置",()=>
            {Setting("RoundStart","起笔圆头");Setting("RoundEnd","收笔圆头");Setting("SharpCorners","保留折角");Setting("CloseEndGap","补齐抬笔位置");Setting("IgnoreDots","忽略单点圆点");Setting("HighRatePen","接收帧间数位笔数据");Number("PressureGamma","压力响应",.2f,3);Number("PressureMin","最小粗细比例",.01f,1);});
            Feature("MousePressure","鼠标模拟压感","当前模式 · "+S.MousePressureMode+"。左键画线时按住右键加粗，松开渐细。单独右键仍可取色。","mouse-pressure","模拟压感设置",()=>
            {
                Command("压感模式 · "+S.MousePressureMode+"（点击切换并启用）",()=>{
                    S.MousePressure=true;
                    S.MousePressureMode=S.MousePressureMode=="自动笔锋"?"按键加压":S.MousePressureMode=="按键加压"?"经典":"自动笔锋";
                    owner.SaveSoon();Build(false);
                });
                if(DrawingHooks.LastMousePressure!="")Note(DrawingHooks.LastMousePressure);
                Note("自动笔锋随笔程起收，按键加压从细线起笔。所有模式都能用右键加粗。");
                Setting("MousePressureNatural","经典模式用方向（关则用速度）");Number("MousePressureNibAngle","虚拟笔尖角度（度）",0,90);Number("MousePressureDirectionResponse","转向响应",.08f,1);Number("MousePressureMin","最细比例",.02f,.9f);Number("MousePressureGamma","压力响应",.2f,3);Number("MousePressureSensitivity","速度模式灵敏度",.1f,4);Setting("MousePressureRoundStart","起笔圆头");Setting("MousePressureRoundEnd","收笔圆头");Setting("MousePressureSharpCorners","保留折角");Setting("MousePressureCloseEndGap","补齐抬笔位置");Setting("MousePressureIgnoreDots","忽略单点圆点");});
            Feature("Fill","油漆桶填色优化","可使用可见层共同围成的边界，辅助连接小缺口，并支持颜色拖放。","fill","填色设置",()=>
            {
                Setting("VisibleLayerFill","可见图层作为填色边界");Setting("FillPosition","按点击位置填色");
                Setting("DragFill","拖入颜色填色");
                Note("用鼠标左键按住游戏左侧的快捷色块，拖到画布中的目标区域再松手。松手后用拖来的颜色填色，无需先选油漆桶。",60);
                Number("GapTolerance","缺口连接容差",0,.5f);
            });
            Feature("Stabilize","抑制线条抖动","平滑自由笔画的轨迹。强度越高，平滑越明显。","brush","防抖设置",()=>Number("Smoothing","平滑强度",0,.9f));
            Feature("BrushWheel","快速切换画笔粗细","滚轮调节 1–99；J / K / L 取用预设，Ctrl + J / K / L 保存粗细。");
            Feature("StraightLine","快速绘制直线","按住左 Shift 落笔绘制直线。");
            Feature("ContinuousErase","橡皮连续擦线","连续擦除命中的整条笔画。");
            Feature("FreePolygon","解除多边形限制","放宽多边形加点和交叉限制。");
        }
        void Canvas()
        {
            Feature("Picker","快捷取色与混色","右键或按住 G 取色，多种颜色可混合。","picker","取色设置",()=>
            {Setting("RightPicker","右键取色");Setting("KeyboardPicker","按住 G 取色");Setting("WhiteBlank","空白处吸取白色");Setting("UnlockPicker","增强游戏吸管");Setting("FastPicker","关闭逐笔悬停");});
            Feature("PopupPalette","随手调色盘","按 I 在光标旁打开助手调色盘。","palette","调色盘",()=>Command("打开 / 收起调色盘",()=>{owner.TogglePalette();Update();}));
            Feature("Zoom","画布缩放与平移","Ctrl + 滚轮缩放；Ctrl + 左键平移。","zoom","画布视野",()=>
            {Command("放大",()=>{if(S.Zoom)owner.View.ZoomAt(1.5f,new Vector2(Screen.width/2f,Screen.height/2f));owner.Menu=false;});Command("缩小",()=>{if(S.Zoom)owner.View.ZoomAt(1/1.5f,new Vector2(Screen.width/2f,Screen.height/2f));owner.Menu=false;});Command("恢复完整画布",()=>owner.View.Reset());});
            Feature("Immersive","沉浸绘画","在接龙中按空格切换沉浸模式。","immersive","沉浸设置",()=>
            {Setting("KeepToolbar","保留原工具栏");Setting("HideChat","隐藏聊天");Setting("HidePanels","收起助手浮层");});
            Feature("KeepSavedLayers","保存佳作时保留分层","从比赛记录保存非像素画佳作时保留图层信息。");
            Command(owner.View.FullScreen?"关闭茶绘全屏":"茶绘全屏",()=>{if(owner.View.FullScreen){owner.View.FullScreen=false;owner.View.FullScreenWanted=false;Build();}else Confirm("仅茶绘使用，画板外内容可能被预览和导出裁掉。临时暂停缩放、增强取色和矢量填色，确认开启？",()=>{if(!(GameAccess.Module is LobbyDrawModule))throw new InvalidOperationException("当前不是茶绘画布");owner.View.Reset();owner.View.FullScreenWanted=true;owner.View.FullScreen=true;Build();});});
        }
        void Gameplay()
        {
            Feature("StyledChat","聊天样式",null,"chat","聊天样式",()=>
            {
                string[] names={"default","fixed","rotate","rainbow","north","sakura","sun","candy","retro","neon","cycle","random"};
                string[] labels={"默认","固定颜色","轮换","彩虹","北境","樱花","暖阳","糖果","复古","霓虹","循环","随机"};int selected=Array.IndexOf(names,S.ChatPalette);
                Command("配色："+(selected<0?S.ChatPalette:labels[selected]),()=>{S.ChatPalette=names[(Array.IndexOf(names,S.ChatPalette)+1)%names.Length];owner.SaveSoon();Build(false);});
                Input("固定颜色 #RRGGBB",S.FixedColor,v=>S.FixedColor=v);Input("高亮颜色 #RRGGBBAA",S.HighlightColor,v=>S.HighlightColor=v);
                foreach(var row in new[]{"Bold|粗体","Italic|斜体","Strike|删除线","Underline|下划线","Highlight|高亮底色","CustomSize|自定义字号","Rotate|字符旋转","RandomRotate|随机旋转","StretchText|横向拉伸"}){var p=row.Split('|');Setting(p[0],p[1]);}
                Number("TextSize","字号",8,200);Number("TextRotation","角度",-180,180);Number("TextWidth","横向比例",25,300);Note("当前格式约可输入 "+ChatStyle.MaximumCharacters(S)+" 个普通字；正确竞猜答案按游戏原本规则提交。");
                Command("恢复默认样式",()=>{bool enabled=S.StyledChat;var defaults=new Settings();foreach(var name in new[]{"ChatPalette","FixedColor","HighlightColor","Bold","Italic","Strike","Underline","Highlight","CustomSize","Rotate","RandomRotate","StretchText","TextSize","TextRotation","TextWidth"}){var field=typeof(Settings).GetField(name);field.SetValue(S,field.GetValue(defaults));}S.StyledChat=enabled;owner.SaveSoon();Build();});
            });
            Feature("SoloStart","少人数开局","房主可用。");Feature("SkipPresentation","跳过接龙展示","房主按 Shift + → 跳过展示。");
            Feature("ReconnectDraw","重连等待时继续绘画","仅非房主等待他人重连时可用；自身掉线和手动暂停仍按原有规则处理。");
            Feature("AwardPerformance","颁奖性能优化","开启后省略部分原生小画作卡片，默认关闭。");
            Feature("CrossTrust","跨等级创建房间","公开房间房主可自己选择信任等级要求。");Feature("FastButtons","减少按钮冷却","减少准备与列表刷新冷却，未完成的网络请求仍需等待。");
        }
        void Snapshots()
        {
            Heading("画作快照");if(owner.Captures.Replaying){Note(owner.Captures.ReplayProgress);Command("取消当前快照操作",()=>{owner.Captures.CancelReplay();Build();});return;}
            Input("画作名称",owner.title,v=>owner.title=v);Command("采集当前临时 / 可编辑画作",()=>{owner.Captures.BeginCapture(owner.title);owner.Notice("正在保存快照");Build();});
            Command("刷新记录",()=>{owner.Captures.Refresh();Build();});Command("打开快照文件夹",()=>System.Diagnostics.Process.Start(owner.Captures.Root));
            Command("全选 "+owner.Captures.Files.Length+" 项",()=>{owner.selected.Clear();foreach(var file in owner.Captures.Files)owner.selected.Add(file);Build(false);});Command("取消选择",()=>{owner.selected.Clear();Build(false);});
            if(owner.selected.Count>0)Command("将所选 "+owner.selected.Count+" 项送入回收站…",()=>Confirm("将所选本地快照及缩略图送入回收站？不会清空当前画布。",()=>{owner.Captures.Delete(owner.selected);owner.selected.Clear();Build();}));
            if(owner.selected.Count==1)
            {
                string image=Path.ChangeExtension(owner.selected.First(),".png");
                if(previewPath!=image){if(preview!=null)UnityEngine.Object.Destroy(preview);preview=null;previewPath=image;if(File.Exists(image)&&new FileInfo(image).Length<5*1024*1024){preview=new Texture2D(2,2);ArtistPlugin.LoadPng(preview,File.ReadAllBytes(image));}}
                if(preview!=null){visibleRows++;var go=new GameObject("快照预览",typeof(RectTransform),typeof(RawImage));go.transform.SetParent(content,false);var rect=(RectTransform)go.transform;rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(0,1);rect.anchoredPosition=new Vector2(16,-y);rect.sizeDelta=new Vector2(256,144);var picture=go.GetComponent<RawImage>();picture.texture=preview;picture.raycastTarget=false;y+=154;}
            }
            var files=owner.Captures.Files.Where(file=>search==""||owner.Captures.Name(file).IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0).ToArray();int pages=Math.Max(1,(files.Length+39)/40);snapshotPage=Math.Min(snapshotPage,pages-1);
            if(pages>1){Command("上一页 · "+(snapshotPage+1)+" / "+pages,()=>{snapshotPage=Math.Max(0,snapshotPage-1);Build(false);});Command("下一页",()=>{snapshotPage=Math.Min(pages-1,snapshotPage+1);Build(false);});}
            foreach(string path in files.Skip(snapshotPage*40).Take(40))
            {
                visibleRows++;string file=path;var selector=Toggle(content,owner.Captures.Name(file),16,-y,562,42,owner.selected.Contains(file),v=>{if(v)owner.selected.Add(file);else owner.selected.Remove(file);Build(false);});selector.GetComponentInChildren<Text>().supportRichText=false;
                Button(content,"重放…",590,-y,120,36,()=>Confirm("重放将替换当前画布，先自动保存恢复快照。确认重放？",()=>{owner.Captures.Replay(file);Build();}));y+=46;
            }
            Note("普通漫画、接龙、竞猜、机器眼、大逃杀和佳作可恢复同模式快照。漫画只替换当前格笔画并保留对白；茶绘只采集。取消后可用自动备份恢复。");
        }
        void Appearance()
        {
            Heading("助手浮层外观");Note("只改变助手自己的面板，不改变游戏按钮、调色盘或原有布局。");foreach(string name in new[]{"星夜","晨光","海盐"}){string n=name;Command(n,()=>{S.Theme=n;owner.SaveSoon();});}
        }
        void Preferences()
        {
            Heading("设置");Setting("RightMenu","非绘画位置右键开关助手");Command("本次开启鼠标穿透",()=>{owner.MouseThrough=true;owner.Menu=false;owner.Notice("鼠标穿透已开启；右 Shift / F6 打开菜单时恢复交互");});Setting("HideRoom","按游戏原有设置隐藏本机房间号");Setting("HideNames","本机用户名隐私别名");Number("UiScale","助手界面大小",.75f,2);Note("界面会自动限制到屏幕内；快捷键录入时按 Esc 取消，F6 保留为菜单备用键。");
            foreach(var pair in S.Keys.ToArray()){string key=pair.Key;Command(owner.KeyLabel(key)+"："+pair.Value+"（点击录入）",()=>{owner.Recording=key;owner.Notice("请按新快捷键，Esc 取消");});}
            Command("恢复默认快捷键",()=>{S.Keys=new Settings().Keys;owner.SaveSoon();Build();});Command("保存设置",()=>{S.Validate();Storage.Write(Path.Combine(owner.Root,"settings.json"),S);owner.Notice("已保存设置");});
        }
        void About()
        {
            Heading("绘星画师助手 0.2.8");Note("独立游戏内浮层。原有游戏界面不重排、不替换。请勿与融合插件叠装。",70);
            Note("本次更新：独立矢量填色与缓存、后台压感及整体编辑、窗口防抖、完整原生调色盘、画布独立缩放和后台快照。",80);
            Note("接口挂接："+owner.Hooks.Count+"；多人、数位笔与连续手绘的验收状态见发行目录中的功能说明。");
            Command("复制诊断信息",()=>GUIUtility.systemCopyBuffer="绘星画师助手 0.2.8\n"+owner.Status+"\n键盘事件="+KeyboardInput.Events+"；最近按键="+KeyboardInput.Last+"\n模式="+GameAccess.Mode+"\n接口="+string.Join(",",owner.Hooks));
            foreach(var hook in owner.Hooks)Note(hook,28);
        }
        void Confirm(string message,Action action)
        {
            var blocker=Panel("助手确认遮罩",root.transform,Vector2.zero,1,1);blocker.anchorMin=Vector2.zero;blocker.anchorMax=Vector2.one;blocker.offsetMin=blocker.offsetMax=Vector2.zero;UnityEngine.Object.Destroy(blocker.GetComponent<OverlayTone>());blocker.GetComponent<Image>().color=new Color(0,0,0,.35f);
            var dialog=Panel("助手确认",blocker,new Vector2(-370,105),740,210);dialog.anchorMin=dialog.anchorMax=new Vector2(.5f,.5f);Label(dialog,message,20,-18,700,100,18);
            Button(dialog,"确认",180,-145,160,40,()=>{UnityEngine.Object.Destroy(blocker.gameObject);action();});Button(dialog,"取消",390,-145,160,40,()=>UnityEngine.Object.Destroy(blocker.gameObject));appliedTheme="";
        }
        internal bool PointerOver()
        {
            if(Time.frameCount<=blockUntil)return true;if(EventSystem.current==null||Mouse.current==null)return false;
            var data=new PointerEventData(EventSystem.current){position=Mouse.current.position.ReadValue()};hits.Clear();raycaster.Raycast(data,hits);return hits.Count>0;
        }
        internal bool LayerShortcutBlocked=>root.GetComponentsInChildren<RectTransform>(false).Any(t=>t.gameObject.name=="助手确认遮罩");
        internal void Update()
        {
            bool captureBusy=owner.Captures.Replaying,workBusy=owner.Work.Busy;
            if(page==3&&captureBusy!=lastCaptureBusy||page==0&&workBusy!=lastWorkBusy)Build(false);lastCaptureBusy=captureBusy;lastWorkBusy=workBusy;
            var scaler=root.GetComponent<CanvasScaler>();
            float nominal=Mathf.Min(Screen.width/1600f,Screen.height/900f)*S.UiScale;
            scaler.scaleFactor=Mathf.Max(.1f,Mathf.Min(nominal,Mathf.Min(Screen.width/1074f,Screen.height/830f)));
            if(lastScale!=scaler.scaleFactor||lastWidth!=Screen.width||lastHeight!=Screen.height)
            {
                lastScale=scaler.scaleFactor;lastWidth=Screen.width;lastHeight=Screen.height;
                var canvas=root.GetComponent<Canvas>();canvas.scaleFactor=lastScale;UnityEngine.Canvas.ForceUpdateCanvases();
                OverlayDrag.ClampToCanvas(canvas,(RectTransform)main.transform);
                OverlayDrag.ClampToCanvas(canvas,(RectTransform)layerPanel.transform,S.LayerWindow&&!S.LayerMinimized?null:(RectTransform)layerRestore.transform);
                OverlayDrag.ClampToCanvas(canvas,(RectTransform)palettePanel.transform);
            }
            raycaster.enabled=!owner.MouseThrough;
            if(lastMenu!=owner.Menu){lastMenu=owner.Menu;MenuVisibilityChanged();}
            if(S.Theme!=appliedTheme)ApplyTheme();
            if(owner.PaletteOpen&&!wasPalette)
            {var rect=(RectTransform)palettePanel.transform;var size=((RectTransform)root.transform).rect.size;var point=GameAccess.Pointer/root.GetComponent<Canvas>().scaleFactor;rect.anchoredPosition=new Vector2(Mathf.Clamp(point.x,0,size.x-325),-Mathf.Clamp(size.y-point.y,0,size.y-190));}wasPalette=owner.PaletteOpen;
            main.SetActive(owner.Menu&&!(owner.View.Immersed&&S.HidePanels));palettePanel.SetActive(owner.PaletteOpen&&S.PopupPalette&&GameAccess.Ready&&!owner.EditingBusy);
            bool layerEnabled=GameAccess.Ready&&GameAccess.SupportsLayers&&S.Layers&&!(owner.View.Immersed&&S.HidePanels);
            bool layers=layerEnabled&&owner.LayerWindowExpanded;
            if(layers&&!layerPanel.activeSelf)OverlayDrag.ClampToCanvas(root.GetComponent<Canvas>(),(RectTransform)layerPanel.transform);
            layerPanel.SetActive(layers);layerRestore.SetActive(layerEnabled&&!layers);
            ((RectTransform)layerRestore.transform).anchoredPosition=((RectTransform)layerPanel.transform).anchoredPosition;
            layerRestoreText.text="展开图层 · "+owner.LayerWindowBindingLabel;layerCollapseText.text="收起";
            status.text=owner.Recording==null?(owner.Status=="就绪"||owner.Status.StartsWith("绘星画师助手已加载")?"":owner.Status):"请按新快捷键；Esc 取消";
            if(layers)for(int i=0;i<3;i++){layerLabels[i].text=(GameAccess.Module.SelectedLayer==i?"● ":"")+LayerName(i);layerVisible[i].SetIsOnWithoutNotify(GameAccess.Visible(i));var v=layerVisible[i].GetComponent<OverlaySwitch>();v.Refresh(accent,Color.Lerp(paper,ink,.2f));}
        }
        string LayerName(int index)=>(S.ReverseLayers?index+1:3-index)+" · "+(index==2?"上层":index==1?"中层":"下层");
        Color ColorFor(Tone role)
        {
            switch(role)
            {
                case Tone.Rail:return Color.Lerp(paper,accent,.07f);
                case Tone.Surface:return Color.Lerp(paper,Color.white,paper.grayscale>.5f?.65f:.06f);
                case Tone.Soft:return Color.Lerp(paper,accent,.09f);
                case Tone.Accent:return accent;
                case Tone.Ink:return ink;
                case Tone.Muted:return Color.Lerp(ink,paper,.28f);
                case Tone.OnAccent:return accent.grayscale>.6f?new Color(.16f,.12f,.22f):Color.white;
                case Tone.Line:return Color.Lerp(paper,ink,.12f);
                case Tone.Clear:return Color.clear;
                default:return paper;
            }
        }
        void ApplyTheme()
        {
            appliedTheme=S.Theme;var theme=new Theme{Background="#FAF8FD",Text="#393346",Accent="#7A62AD"};
            if(S.Theme=="晨光")theme=new Theme{Background="#FCF8F0",Text="#4B3A37",Accent="#A06849"};
            if(S.Theme=="海盐")theme=new Theme{Background="#F2FAF9",Text="#244C50",Accent="#387D80"};
            ColorUtility.TryParseHtmlString(theme.Background,out paper);ColorUtility.TryParseHtmlString(theme.Text,out ink);ColorUtility.TryParseHtmlString(theme.Accent,out accent);
            foreach(var marker in root.GetComponentsInChildren<OverlayTone>(true))
            {var graphic=marker.GetComponent<Graphic>();if(graphic==null||marker.GetComponent<ColorDrag>()!=null)continue;graphic.color=ColorFor(marker.Role);}
            // Banner remains a light illustration in dark custom skins as well.
            pageTitle.color=new Color(.22f,.17f,.3f);
            foreach(var control in root.GetComponentsInChildren<OverlaySwitch>(true))control.Refresh(accent,Color.Lerp(paper,ink,.2f));
            foreach(var button in root.GetComponentsInChildren<Button>(true))
            {if(button.GetComponent<ColorDrag>()!=null)continue;var colors=button.colors;colors.normalColor=Color.white;colors.highlightedColor=new Color(.92f,.9f,.97f);colors.pressedColor=new Color(.83f,.8f,.9f);colors.selectedColor=Color.white;button.colors=colors;}
            foreach(var field in root.GetComponentsInChildren<TMP_InputField>(true)){field.textComponent.color=ink;field.caretColor=ink;}
        }
        internal void MenuVisibilityChanged()
        {
            HideHelp();if(owner.Menu)return;
            var selected=EventSystem.current?.currentSelectedGameObject;
            if(selected!=null&&selected.transform.IsChildOf(main.transform))EventSystem.current.SetSelectedGameObject(null);
            foreach(var modal in root.GetComponentsInChildren<RectTransform>(true).Where(t=>t.gameObject.name=="助手确认遮罩").ToArray())UnityEngine.Object.Destroy(modal.gameObject);
        }
        internal void RefreshTheme(){appliedTheme="";}
        internal void RefreshPage(){Build(false);}
        internal string DebugFont=>inputFont==null?"none":inputFont.name+" / "+inputFont.faceInfo.familyName;
        public void Dispose(){if(root!=null)UnityEngine.Object.Destroy(root);if(preview!=null)UnityEngine.Object.Destroy(preview);if(font!=null)UnityEngine.Object.Destroy(font);visuals.Dispose();}
    }
    internal sealed class OverlayDrag:MonoBehaviour,IBeginDragHandler,IDragHandler,IEndDragHandler
    {
        internal RectTransform Target,Surface;internal Canvas Canvas;
        public void OnBeginDrag(PointerEventData e){e.eligibleForClick=false;}
        public void OnDrag(PointerEventData e){e.eligibleForClick=false;Target.anchoredPosition+=e.delta/Canvas.scaleFactor;if(Surface!=null)Surface.anchoredPosition=Target.anchoredPosition;}
        public void OnEndDrag(PointerEventData e)
        {e.eligibleForClick=false;ClampToCanvas(Canvas,Target,Surface);if(Surface!=null)Surface.anchoredPosition=Target.anchoredPosition;}
        internal static void ClampToCanvas(Canvas canvas,RectTransform target,RectTransform footprint=null)
        {
            // These floating windows are direct children, with fixed top anchors.
            // Clamp the window itself: clipped scroll content must not enlarge its bounds.
            var size=((RectTransform)canvas.transform).rect.size;var panel=(footprint??target).rect.size;
            float left=target.anchoredPosition.x+size.x*target.anchorMin.x;
            float top=-target.anchoredPosition.y;
            target.anchoredPosition=new Vector2(Mathf.Clamp(left,0,Mathf.Max(0,size.x-panel.x))-size.x*target.anchorMin.x,-Mathf.Clamp(top,0,Mathf.Max(0,size.y-panel.y)));
        }
    }
    internal sealed class ColorDrag:MonoBehaviour,IBeginDragHandler,IDragHandler,IEndDragHandler
    {
        internal ArtistPlugin Owner;internal Color Color;internal PaletteButton NativeSwatch;
        public void OnBeginDrag(PointerEventData e)
        {
            var owner=Owner??ArtistPlugin.Instance;
            var color=NativeSwatch==null?Color:NativeSwatch.PaletteColor.AsUnityColor();
            if(e.button==PointerEventData.InputButton.Left&&owner!=null&&owner.BeginColorDrag(this,color))e.eligibleForClick=false;
        }
        public void OnDrag(PointerEventData e){}
        public void OnEndDrag(PointerEventData e)
        {if(e.button==PointerEventData.InputButton.Left)(Owner??ArtistPlugin.Instance)?.EndColorDrag(this,e.position);}
    }
}
