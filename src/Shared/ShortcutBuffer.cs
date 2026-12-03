using System;
using System.Collections.Generic;
using System.Linq;
namespace Huixing.Artist
{
    // Keep key edges until a game frame consumes them. A press and release can
    // arrive in one InputSystem update; checking the final device state loses it.
    public sealed class ShortcutBuffer
    {
        public sealed class Press{public string Key;public bool Control,Shift,Alt;}
        readonly HashSet<string> held=new HashSet<string>();
        readonly Queue<Press> pending=new Queue<Press>();
        public Press[] Frame {get;private set;}=Array.Empty<Press>();
        public void Observe(string key,bool down,bool control,bool shift,bool alt=false)
        {
            if(!down){held.Remove(key);return;}
            if(held.Add(key)&&pending.Count<128)pending.Enqueue(new Press{Key=key,Control=control,Shift=shift,Alt=alt});
        }
        public void BeginFrame(){Frame=pending.ToArray();pending.Clear();}
        public bool Down(string binding)
        {
            var pieces=(binding??"").Split('+');string key=pieces.Last();
            return Frame.Any(p=>p.Key.Equals(key,StringComparison.OrdinalIgnoreCase)&&(pieces.Length==1||pieces[0]=="Ctrl"&&p.Control||pieces[0]=="Shift"&&p.Shift));
        }
        public bool ControlFor(string binding)
        {string key=(binding??"").Split('+').Last();return Frame.Any(p=>p.Control&&p.Key.Equals(key,StringComparison.OrdinalIgnoreCase));}
        public Press ForRecording(bool allowShift)
        {return Frame.FirstOrDefault(k=>!k.Key.EndsWith("Ctrl")&&!k.Key.EndsWith("Alt")&&!k.Key.EndsWith("Shift"))??(allowShift?Frame.FirstOrDefault(k=>k.Key.EndsWith("Shift")):null);}
        public void Clear(){pending.Clear();held.Clear();Frame=Array.Empty<Press>();}
    }
}
