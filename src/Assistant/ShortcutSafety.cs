using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine.InputSystem;
namespace Huixing.Artist
{
    internal static class NativeShortcutGuard
    {
        static Dictionary<Key,string> bindings;
        internal static void Reset(){bindings=null;}
        static Key Primary(Key key)=>key==Key.NumpadEnter?Key.Enter:key==Key.NumpadMinus?Key.Minus:key;
        internal static bool SamePrimary(string a,string b)
        {string KeyName(string value){string key=(value??"").Split('+').Last();return Enum.TryParse(key,true,out Key parsed)?Primary(parsed).ToString():key;}return string.Equals(KeyName(a),KeyName(b),StringComparison.OrdinalIgnoreCase);}
        internal static string Collision(string binding)
        {
            if(!Enum.TryParse((binding??"").Split('+').Last(),true,out Key key)||!Enum.IsDefined(typeof(Key),key)||key==Key.None)return "无效按键";
            if(key==Key.Tab||key==Key.Escape)return "游戏保留按键";
            if(bindings==null)
            {
                var current=new Dictionary<Key,string>();
                foreach(KeyboardConfiguration.ShortcutType action in Enum.GetValues(typeof(KeyboardConfiguration.ShortcutType)))
                {
                    var input=KeyboardConfiguration.CurrentSetKey(action);
                    // Native simple keys accept extra modifiers as well.
                    if(input!=null&&!input.Empty&&!input.IsMouseInput)current[Primary(input.KeyCode)]=Name(action);
                }
                bindings=current;
            }
            return bindings.TryGetValue(Primary(key),out var conflict)?conflict:null;
        }
        static string Name(KeyboardConfiguration.ShortcutType action)
        {
            switch(action)
            {
                case KeyboardConfiguration.ShortcutType.Brush:return "画笔";
                case KeyboardConfiguration.ShortcutType.FillTool:return "油漆桶";
                case KeyboardConfiguration.ShortcutType.ShapeTool:return "多边形";
                case KeyboardConfiguration.ShortcutType.DropperTool:return "吸管";
                case KeyboardConfiguration.ShortcutType.Eraser:return "橡皮";
                case KeyboardConfiguration.ShortcutType.MultiEraser:return "连续橡皮";
                case KeyboardConfiguration.ShortcutType.EraseAll:return "清空";
                case KeyboardConfiguration.ShortcutType.SetBGColor:return "背景色";
                case KeyboardConfiguration.ShortcutType.Chat:return "聊天";
                case KeyboardConfiguration.ShortcutType.UndoStroke:return "撤销";
                case KeyboardConfiguration.ShortcutType.RedoStroke:return "重做";
                case KeyboardConfiguration.ShortcutType.IncreaseBrushSize:return "增大画笔";
                case KeyboardConfiguration.ShortcutType.DecreaseBrushSize:return "减小画笔";
                case KeyboardConfiguration.ShortcutType.PALineTool:return "像素直线";
                default:return "内容管理";
            }
        }
    }
    public sealed partial class ArtistPlugin
    {
        string lastShortcutConflict;
        internal bool ShortcutAllowed(string action)
        {
            string binding=Settings.Keys[action],conflict=!Settings.ValidAssistantBinding(action,binding)?"助手保留按键":
                Settings.Keys.Any(p=>p.Key!=action&&NativeShortcutGuard.SamePrimary(p.Value,binding))?"其他助手快捷键":NativeShortcutGuard.Collision(binding);
            if(conflict==null){lastShortcutConflict=null;return true;}
            string message=KeyLabel(action)+"的按键 "+binding+" 与原版“"+conflict+"”重叠，请在快捷键设置中换键";
            if(lastShortcutConflict!=message){lastShortcutConflict=message;Notice(message);}return false;
        }
        internal bool AssistantKeyDown(string action)=>Compatible&&UnityEngine.Application.isFocused&&Recording==null&&!GameAccess.Typing&&GameAccess.KeyDown(Settings.Keys[action])&&ShortcutAllowed(action);
        int brushSlotFrame=-1;
        internal void ProcessBrushSlots()
        {
            if(!Compatible||!UnityEngine.Application.isFocused||Recording!=null||!Settings.BrushWheel||!GameAccess.Idle||GameAccess.Typing||OverUi||brushSlotFrame==UnityEngine.Time.frameCount)return;
            brushSlotFrame=UnityEngine.Time.frameCount;
            // Keep ordered presses: J then Ctrl+J in one update means recall
            // and then save, not save an unrelated old width instead of recall.
            foreach(var press in KeyboardInput.Buffer.Frame)for(int i=0;i<3;i++)
            {string action="brush"+(i+1);if(!ShortcutBuffer.Matches(press,Settings.Keys[action],true)||!ShortcutAllowed(action))continue;
             if(press.Control){Settings.BrushSlots[i]=DrawModule.BrushSize.Value;SaveSoon();}else GameAccess.SetBrush(Settings.BrushSlots[i]);}
        }
    }
    internal static partial class HookMethods
    {
        static void BindingsChanged()=>NativeShortcutGuard.Reset();
    }
}
