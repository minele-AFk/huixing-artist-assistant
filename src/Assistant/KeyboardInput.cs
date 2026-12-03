using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.Controls;
namespace Huixing.Artist
{
    internal static class KeyboardInput
    {
        internal static readonly ShortcutBuffer Buffer=new ShortcutBuffer();
        internal static int Events,KeyEvents;internal static string Last="";
        static Keyboard sampled;
        static bool initialized;static int inputFrame=-1;
        internal static void Initialize()
        {
            if(initialized)return;initialized=true;sampled=Keyboard.current;
            InputSystem.onEvent+=OnEvent;InputSystem.onAfterUpdate+=Sample;
        }
        static void Observe(KeyControl key,bool down,bool ctrl,bool shift,bool alt)
        {Buffer.Observe(key.keyCode.ToString(),down,ctrl,shift,alt);if(down)Last=key.keyCode.ToString();}
        static void OnEvent(InputEventPtr input,InputDevice device)
        {
            if(!(device is Keyboard keyboard)||!Application.isFocused)return;
            if(!input.IsA<StateEvent>()&&!input.IsA<DeltaStateEvent>())return;
            if(sampled!=keyboard){Buffer.Clear();sampled=keyboard;}
            Events++;
            bool Read(KeyControl key)=>key.ReadValueFromEvent(input,out float v)?v>.5f:key.isPressed;
            bool ctrl=Read(keyboard.leftCtrlKey)||Read(keyboard.rightCtrlKey),shift=Read(keyboard.leftShiftKey)||Read(keyboard.rightShiftKey);
            bool alt=Read(keyboard[Key.LeftAlt])||Read(keyboard[Key.RightAlt]);
            // Read the event payload before Unity replaces device state. This keeps
            // a complete press/release pair even within one native input update.
            foreach(var key in keyboard.allKeys)
                if(key.ReadValueFromEvent(input,out float value)){KeyEvents++;Observe(key,value>.5f,ctrl,shift,alt);}
        }
        static void Sample()
        {
            if(!Application.isFocused){Buffer.Clear();sampled=null;return;}
            var keyboard=Keyboard.current;if(keyboard!=sampled){Buffer.Clear();sampled=keyboard;}
            if(keyboard==null)return;
            bool ctrl=keyboard.leftCtrlKey.isPressed||keyboard.rightCtrlKey.isPressed,shift=keyboard.leftShiftKey.isPressed||keyboard.rightShiftKey.isPressed;
            bool alt=keyboard[Key.LeftAlt].isPressed||keyboard[Key.RightAlt].isPressed;
            foreach(var key in keyboard.allKeys)Observe(key,key.isPressed,ctrl,shift,alt);
        }
        internal static void BeginFrame(){Sample();Buffer.BeginFrame();inputFrame=Time.frameCount;}
        // PaletteManager may run before our Update. Both handlers must see the
        // same press snapshot, including Alt released within the input update.
        internal static void EnsureFrame(){if(inputFrame!=Time.frameCount)BeginFrame();}
        internal static void FocusChanged(){Buffer.Clear();sampled=Keyboard.current;inputFrame=-1;}
        internal static void Dispose()
        {if(initialized){InputSystem.onEvent-=OnEvent;InputSystem.onAfterUpdate-=Sample;}initialized=false;sampled=null;inputFrame=-1;Buffer.Clear();}
    }
}
