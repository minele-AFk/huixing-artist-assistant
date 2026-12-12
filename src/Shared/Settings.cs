using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Newtonsoft.Json;

namespace Huixing.Artist
{
    public sealed class Settings
    {
        public int Schema=1;
        public bool Layers=true,LayerWindow=true,LayerMinimized=false,DigitLayers=true,ReverseLayers=false;
        public int DefaultLayer=1;
        public bool BrushWheel=true,StraightLine=true,Stabilize=true,ContinuousErase=true,FreePolygon=false;
        public int[] BrushSlots={4,10,24};
        public float Smoothing=.35f;
        public bool Fill=true,VisibleLayerFill=true,FillPosition=true,DragFill=true;
        public float GapTolerance=.05f;
        public bool Pressure=false,RoundStart=true,RoundEnd=true,SharpCorners=true,CloseEndGap=true,IgnoreDots=false,HighRatePen=false;
        public float PressureGamma=1,PressureMin=.1f;
        public bool MousePressure=false;
        public string MousePressureMode="自动笔锋";
        public float MousePressureMin=.18f,MousePressureSensitivity=1,MousePressureNibAngle=35,MousePressureDirectionResponse=.55f,MousePressureGamma=1;
        public bool MousePressureNatural=true,MousePressureRoundStart=true,MousePressureRoundEnd=true,MousePressureSharpCorners=false,MousePressureCloseEndGap=true,MousePressureIgnoreDots=false;
        public bool Picker=true,RightPicker=true,KeyboardPicker=true,WhiteBlank=true,FastPicker=true,UnlockPicker=true,PopupPalette=true;
        public bool Zoom=true,Immersive=true,KeepToolbar=true,HideChat=true,HidePanels=true,KeepSavedLayers=true;
        public bool SoloStart=false,ReconnectDraw=false,SkipPresentation=false,AwardPerformance=false;
        public bool StyledChat=false,Bold=false,Italic=false,Strike=false,Underline=false,Highlight=false,CustomSize=false,Rotate=false,RandomRotate=false,StretchText=false;
        public string ChatPalette="rainbow",FixedColor="#C5B1FF",HighlightColor="#49366D80";
        public int TextSize=24,TextRotation=0,TextWidth=100;
        public bool RightMenu=true,HideRoom=false,HideNames=false,CrossTrust=false,FastButtons=false;
        public string Theme="星夜",UpdateFeed="",SkinFeed="",LastSeenVersion="";
        public float UiScale=1;
        public Dictionary<string,string> Keys=new Dictionary<string,string>{
            {"menu","RightShift"},{"straight","LeftShift"},{"pressure","Semicolon"},{"layers","Backquote"},
            {"brush1","J"},{"brush2","K"},{"brush3","L"},{"immersive","Space"},{"skip","Shift+RightArrow"},
            {"palette","I"},{"picker","G"}};
        public void Validate()
        {
            if(Schema!=1)throw new InvalidDataException("不支持的配置版本");
            DefaultLayer=Clamp(DefaultLayer,0,2);Smoothing=Bound(Smoothing,0,.95f);GapTolerance=Bound(GapTolerance,0,.5f);
            PressureGamma=Bound(PressureGamma,.2f,3);PressureMin=Bound(PressureMin,.01f,1);UiScale=Bound(UiScale,.75f,2);
            MousePressureMin=Bound(MousePressureMin,.02f,.9f);MousePressureSensitivity=Bound(MousePressureSensitivity,.1f,4);
            MousePressureNibAngle=Bound(MousePressureNibAngle,0,90);MousePressureDirectionResponse=Bound(MousePressureDirectionResponse,.08f,1);
            MousePressureGamma=Bound(MousePressureGamma,.2f,3);
            if(MousePressureMode!="按键加压"&&MousePressureMode!="经典")MousePressureMode="自动笔锋";
            TextSize=Clamp(TextSize,8,200);TextRotation=Clamp(TextRotation,-180,180);TextWidth=Clamp(TextWidth,25,300);
            if(BrushSlots==null||BrushSlots.Length!=3)BrushSlots=new[]{4,10,24};
            for(int i=0;i<3;i++)BrushSlots[i]=Clamp(BrushSlots[i],1,99);
            if(Keys==null)Keys=new Settings().Keys;
            var defaults=new Settings().Keys;
            foreach(var entry in defaults)
                if(!Keys.TryGetValue(entry.Key,out var binding)||!ValidAssistantBinding(entry.Key,binding))Keys[entry.Key]=entry.Value;
            foreach(var key in Keys.Keys.Where(k=>!defaults.ContainsKey(k)).ToArray())Keys.Remove(key);
            if(Theme!="星夜"&&Theme!="晨光"&&Theme!="海盐")Theme="星夜";
            if(!IsHex(FixedColor,6))FixedColor="#C5B1FF";if(!IsHex(HighlightColor,8))HighlightColor="#49366D80";
        }
        public static bool ValidAssistantBinding(string action,string value)
        {
            if(!ValidBinding(value))return false;
            string key=value.Split('+').Last();
            if(new[]{"None","Tab","Escape","LeftCtrl","RightCtrl","LeftAlt","RightAlt","LeftMeta","RightMeta","ContextMenu"}.Contains(key,StringComparer.OrdinalIgnoreCase)||key.StartsWith("Digit",StringComparison.OrdinalIgnoreCase))return false;
            if(key.Equals("F6",StringComparison.OrdinalIgnoreCase)&&action!="menu")return false;
            if(key.EndsWith("Shift",StringComparison.OrdinalIgnoreCase)&&action!="menu"&&action!="straight")return false;
            // Ctrl is the save operation for presets, never their recall key.
            return !(action.StartsWith("brush",StringComparison.Ordinal)&&value.StartsWith("Ctrl+",StringComparison.Ordinal));
        }
        static bool ValidBinding(string value)
        {
            if(string.IsNullOrWhiteSpace(value)||value.Length>40)return false;
            var parts=value.Split('+');if(parts.Length>2||parts.Length==2&&parts[0]!="Ctrl"&&parts[0]!="Shift")return false;
            var key=parts[parts.Length-1];return key.Length>0&&char.IsLetter(key[0])&&key.All(char.IsLetterOrDigit);
        }
        static bool IsHex(string value,int n)=>value!=null&&value.Length==n+1&&value[0]=='#'&&value.Skip(1).All(Uri.IsHexDigit);
        public static int Clamp(int v,int a,int b)=>Math.Max(a,Math.Min(b,v));
        static float Bound(float v,float a,float b)=>float.IsNaN(v)||float.IsInfinity(v)?a:Math.Max(a,Math.Min(b,v));
    }
    public static class Storage
    {
        public static readonly JsonSerializerSettings Json=new JsonSerializerSettings{TypeNameHandling=TypeNameHandling.None,MaxDepth=64,MissingMemberHandling=MissingMemberHandling.Ignore};
        public static T Read<T>(string path,int maximum=8*1024*1024)
        {
            if(new FileInfo(path).Length>maximum)throw new InvalidDataException("文件太大");
            using(var input=File.OpenText(path))using(var reader=new JsonTextReader(input){MaxDepth=64})
            return JsonSerializer.Create(Json).Deserialize<T>(reader)??throw new InvalidDataException("文件没有内容");
        }
        public static void Write(string path,object value)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            using(var output=File.CreateText(temp))using(var writer=new JsonTextWriter(output){Formatting=Formatting.Indented})JsonSerializer.Create(Json).Serialize(writer,value);
            if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
        }
    }
}
