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
        internal static bool SamePrimary(string a,string b)=>string.Equals((a??"").Split('+').Last(),(b??"").Split('+').Last(),StringComparison.OrdinalIgnoreCase);
        internal static string Collision(string binding)
        {
            if(!Enum.TryParse((binding??"").Split('+').Last(),true,out Key key))return null;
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
            string binding=Settings.Keys[action],conflict=NativeShortcutGuard.Collision(binding);
            if(conflict==null){lastShortcutConflict=null;return true;}
            string message=KeyLabel(action)+"的按键 "+binding+" 与原版“"+conflict+"”重叠，请在快捷键设置中换键";
            if(lastShortcutConflict!=message){lastShortcutConflict=message;Notice(message);}return false;
        }
        internal bool AssistantKeyDown(string action)=>GameAccess.KeyDown(Settings.Keys[action])&&ShortcutAllowed(action);
        internal void ProcessBrushSlots()
        {
            if(!Settings.BrushWheel||!GameAccess.Idle||GameAccess.Typing||OverUi)return;
            for(int i=0;i<3;i++)if(AssistantKeyDown("brush"+(i+1)))
            {if(KeyboardInput.Buffer.ControlFor(Settings.Keys["brush"+(i+1)])){Settings.BrushSlots[i]=DrawModule.BrushSize.Value;SaveSoon();}else GameAccess.SetBrush(Settings.BrushSlots[i]);}
        }
    }
    internal static partial class HookMethods
    {
        static void BindingsChanged()=>NativeShortcutGuard.Reset();
    }
}
