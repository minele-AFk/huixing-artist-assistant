using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;

namespace Huixing.Artist
{
    internal static class KeyboardInput
    {
        internal static readonly ShortcutBuffer Buffer=new ShortcutBuffer();
        internal static int Events,KeyEvents;internal static string Last="";

        // Each keyboard keeps its own held state. The input queue remains
        // shared and ordered, so switching to a virtual device cannot clear a
        // physical keyboard's real held keys.
        static readonly Dictionary<Keyboard,HashSet<Key>> devices=new Dictionary<Keyboard,HashSet<Key>>();

        // A modifier can be released while the game window is unfocused. Its
        // release event is then unavailable, so a key still reported down on
        // focus return stays quarantined until a real release arrives. This
        // prevents stale Shift/Ctrl/Alt/Win from suppressing later shortcuts.
        static readonly HashSet<Key> unconfirmed=new HashSet<Key>();
        static bool initialized;static int inputFrame=-1;

        internal static void Initialize()
        {
            if(initialized)return;
            initialized=true;FocusChanged();
            InputSystem.onEvent+=OnEvent;
            InputSystem.onAfterUpdate+=Sample;
            InputSystem.onDeviceChange+=DeviceChanged;
        }

        static void DeviceChanged(InputDevice device,InputDeviceChange change)
        {
            if(!(device is Keyboard keyboard))return;
            if(change!=InputDeviceChange.Removed&&change!=InputDeviceChange.Disconnected&&
                change!=InputDeviceChange.Disabled&&change!=InputDeviceChange.SoftReset&&change!=InputDeviceChange.HardReset)return;
            if(devices.TryGetValue(keyboard,out var state))
            {
                foreach(var key in state)unconfirmed.Remove(key);
                devices.Remove(keyboard);
            }
        }

        static HashSet<Key> State(Keyboard keyboard)
        {
            if(devices.TryGetValue(keyboard,out var state))return state;
            state=new HashSet<Key>();
            foreach(var key in keyboard.allKeys)
                if(key!=null&&key.keyCode!=Key.None&&key.isPressed)state.Add(key.keyCode);
            devices[keyboard]=state;
            return state;
        }

        static void Observe(HashSet<Key> state,KeyControl key,bool down,bool ctrl,bool shift,bool alt,bool meta)
        {
            if(key==null||key.keyCode==Key.None)return;
            string name=key.keyCode.ToString();
            if(!down)
            {
                Buffer.Observe(name,false,ctrl,shift,alt,meta);
                state.Remove(key.keyCode);
                unconfirmed.Remove(key.keyCode);
                return;
            }
            if(unconfirmed.Contains(key.keyCode))return;
            if(state.Add(key.keyCode))
            {
                Last=name;
                Buffer.Observe(name,true,ctrl,shift,alt,meta);
            }
        }

        static void OnEvent(InputEventPtr input,InputDevice device)
        {
            if(!(device is Keyboard keyboard)||!Application.isFocused)return;
            if(!input.IsA<StateEvent>()&&!input.IsA<DeltaStateEvent>())return;
            Events++;

            bool Down(Key key)
            {
                var control=keyboard[key];
                if(control==null||unconfirmed.Contains(key))return false;
                return control.ReadValueFromEvent(input,out float value)?value>.5f:control.isPressed;
            }

            bool ctrl=Down(Key.LeftCtrl)||Down(Key.RightCtrl);
            bool shift=Down(Key.LeftShift)||Down(Key.RightShift);
            bool alt=Down(Key.LeftAlt)||Down(Key.RightAlt);
            bool meta=Down(Key.LeftMeta)||Down(Key.RightMeta);
            // Update each key in wire order. A complete press/release pair in
            // one update is observable even though it starts and ends up.
            var state=State(keyboard);
            // Read the payload before Unity replaces device state. This keeps
            // both a quick chord and its release in the same input update.
            foreach(var key in keyboard.allKeys)
                if(key!=null&&key.ReadValueFromEvent(input,out float value))
                {
                    KeyEvents++;
                    Observe(state,key,value>.5f,ctrl,shift,alt,meta);
                }
        }

        static void Sample()
        {
            if(!Application.isFocused)
            {
                Buffer.Clear();
                devices.Clear();
                unconfirmed.Clear();
                return;
            }
            var keyboard=Keyboard.current;
            if(keyboard==null||!keyboard.added||!keyboard.enabled)return;
            var state=State(keyboard);
            bool Down(Key key)=>!unconfirmed.Contains(key)&&keyboard[key]!=null&&keyboard[key].isPressed;
            bool ctrl=Down(Key.LeftCtrl)||Down(Key.RightCtrl);
            bool shift=Down(Key.LeftShift)||Down(Key.RightShift);
            bool alt=Down(Key.LeftAlt)||Down(Key.RightAlt);
            bool meta=Down(Key.LeftMeta)||Down(Key.RightMeta);
            foreach(var key in keyboard.allKeys)
                if(key!=null)
                {
                    if(!key.isPressed)unconfirmed.Remove(key.keyCode);
                    Observe(state,key,key.isPressed,ctrl,shift,alt,meta);
                }
        }

        internal static void BeginFrame()
        {
            Sample();
            Buffer.BeginFrame();
            inputFrame=Time.frameCount;
        }

        // Native game handlers may run before our Update. All readers must see
        // the same frame snapshot and never execute an ordered shortcut twice.
        internal static void EnsureFrame()
        {
            if(inputFrame!=Time.frameCount)BeginFrame();
        }

        internal static void FocusChanged()
        {
            Buffer.Clear();
            devices.Clear();
            unconfirmed.Clear();
            if(Keyboard.current!=null)
            {
                var state=State(Keyboard.current);
                foreach(var key in state)unconfirmed.Add(key);
            }
            inputFrame=-1;
        }

        internal static bool Held(Key key)
        {
            if(!Application.isFocused||key==Key.None||unconfirmed.Contains(key))return false;
            var keyboard=Keyboard.current;
            if(keyboard!=null&&keyboard.added&&keyboard.enabled&&keyboard[key]!=null&&keyboard[key].isPressed)return true;
            // A virtual keyboard can become current while a physical keyboard
            // still owns Shift/Ctrl. Keep every active device's held state.
            foreach(var entry in devices)
                if(entry.Key.added&&entry.Key.enabled&&entry.Value.Contains(key))return true;
            return false;
        }

        internal static bool Control=>Application.isFocused&&(Held(Key.LeftCtrl)||Held(Key.RightCtrl));
        internal static bool Shift=>Application.isFocused&&(Held(Key.LeftShift)||Held(Key.RightShift));
        internal static bool Alt=>Application.isFocused&&(Held(Key.LeftAlt)||Held(Key.RightAlt));
        internal static bool Meta=>Application.isFocused&&(Held(Key.LeftMeta)||Held(Key.RightMeta));
        internal static int UnconfirmedHeld=>unconfirmed.Count;

        internal static void Dispose()
        {
            if(initialized)
            {
                InputSystem.onEvent-=OnEvent;
                InputSystem.onAfterUpdate-=Sample;
                InputSystem.onDeviceChange-=DeviceChanged;
            }
            initialized=false;
            devices.Clear();
            unconfirmed.Clear();
            inputFrame=-1;
            Buffer.Clear();
        }
    }
}
