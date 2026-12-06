using System;
using System.Collections.Generic;
using System.Linq;
namespace Huixing.Artist
{
    // Keep key edges until a game frame consumes them. A press and release can
    // arrive in one InputSystem update; checking the final device state loses it.
    public sealed class ShortcutBuffer
    {
        public sealed class Press{public string Key;public bool Control,Shift,Alt,Meta;}
        readonly HashSet<string> held=new HashSet<string>();
        readonly Queue<Press> pending=new Queue<Press>();
        public Press[] Frame {get;private set;}=Array.Empty<Press>();
        public void Observe(string key,bool down,bool control,bool shift,bool alt=false,bool meta=false)
        {
            if(!down){held.Remove(key);return;}
            if(held.Add(key)&&pending.Count<128)pending.Enqueue(new Press{Key=key,Control=control,Shift=shift,Alt=alt,Meta=meta});
        }
        public void BeginFrame(){Frame=pending.ToArray();pending.Clear();}
        public void Baseline(string key,bool down){if(down)held.Add(key);else held.Remove(key);}
        public static bool Matches(Press press,string binding,bool allowControlSave=false)
        {
            var pieces=(binding??"").Split('+');string key=pieces.Last();
            if(pieces.Length>2||!press.Key.Equals(key,StringComparison.OrdinalIgnoreCase)||press.Alt||press.Meta)return false;
            bool control=pieces.Length==2&&pieces[0]=="Ctrl",shift=pieces.Length==2&&pieces[0]=="Shift";
            if(pieces.Length==2&&!control&&!shift)return false;
            // Modifier keys used as the primary binding include themselves in
            // the event state. Other extra modifiers must never trigger it.
            control|=key.EndsWith("Ctrl",StringComparison.OrdinalIgnoreCase);
            shift|=key.EndsWith("Shift",StringComparison.OrdinalIgnoreCase);
            return press.Shift==shift&&(press.Control==control||allowControlSave&&!control);
        }
        public bool Down(string binding)
        {
            return Frame.Any(p=>Matches(p,binding));
        }
        public bool ControlFor(string binding)
        {return Frame.Any(p=>p.Control&&Matches(p,binding,true));}
        public Press ForRecording(bool allowShift)
        {return Frame.FirstOrDefault(k=>!k.Key.EndsWith("Ctrl")&&!k.Key.EndsWith("Alt")&&!k.Key.EndsWith("Meta")&&!k.Key.EndsWith("Shift"))??(allowShift?Frame.FirstOrDefault(k=>k.Key.EndsWith("Shift")):null);}
        public void Clear(){pending.Clear();held.Clear();Frame=Array.Empty<Press>();}
    }
}
