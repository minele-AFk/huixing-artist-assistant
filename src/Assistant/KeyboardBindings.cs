using System;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
namespace Huixing.Artist
{
    internal static partial class GameAccess
    {
        internal static bool KeyHeld(string binding)
        {
            if(!Application.isFocused)return false;
            if(!Enum.TryParse((binding??"").Split('+').Last(),true,out Key key)||!Enum.IsDefined(typeof(Key),key)||key==Key.None)return false;
            if(key==Key.LeftAlt||key==Key.RightAlt)return KeyboardInput.Held(key);
            return KeyboardInput.Held(key)&&ShortcutBuffer.Matches(new ShortcutBuffer.Press{
                Key=key.ToString(),Control=Ctrl,Shift=Shift,
                Alt=KeyboardInput.Alt,Meta=KeyboardInput.Meta},binding);
        }
        internal static bool KeyDown(string binding)=>Application.isFocused&&KeyboardInput.Buffer.Down(binding);
        // A completed shortcut edge retains its own modifiers, not the current
        // held state. Reusing those edges here caused ghost zoom/pan input.
        internal static bool Ctrl=>KeyboardInput.Control;
        internal static bool Shift=>KeyboardInput.Shift;
        internal static bool Meta=>KeyboardInput.Meta;
    }
}
