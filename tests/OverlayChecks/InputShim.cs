using System;
using System.Collections.Generic;
namespace UnityEngine.InputSystem
{
 public class Mouse{public static Mouse current;public Input position=new Input();}
 public class Input{public UnityEngine.Vector2 ReadValue()=>UnityEngine.Vector2.zero;}
 public enum Key{None,Tab,Escape,I,K,L,Space,Semicolon,RightArrow,F6,RightShift,LeftShift,LeftCtrl,RightCtrl,LeftAlt,RightAlt,LeftMeta,RightMeta,J,G,Backquote,Digit1,Digit2,Digit3,Digit4,B,F,S,D,A,E,R,Delete,Z,Y,X,M,Enter,NumpadEnter,Minus,NumpadMinus}
 public enum InputDeviceChange{Added,Removed,Disconnected,Reconfigured,Enabled,Disabled,UsageChanged,ConfigurationChanged,SoftReset,HardReset}
 public class InputDevice{public bool added=true,enabled=true;}
 public class Keyboard:InputDevice
 {
  public static Keyboard current;public Controls.KeyControl leftCtrlKey,rightCtrlKey,leftShiftKey,rightShiftKey;
  public readonly List<Controls.KeyControl> allKeys=new List<Controls.KeyControl>();
  public Keyboard()
  {foreach(Key key in Enum.GetValues(typeof(Key)))allKeys.Add(new Controls.KeyControl{keyCode=key});leftCtrlKey=this[Key.LeftCtrl];rightCtrlKey=this[Key.RightCtrl];leftShiftKey=this[Key.LeftShift];rightShiftKey=this[Key.RightShift];}
  public Controls.KeyControl this[Key key]=>allKeys.Find(c=>c.keyCode==key);
 }
 public static class InputControlExtensions
 {public static bool ReadValueFromEvent(this Controls.KeyControl key,LowLevel.InputEventPtr input,out float value)=>input.Values.TryGetValue(key.keyCode,out value);}
 public static class InputSystem
 {
  public static event Action<LowLevel.InputEventPtr,InputDevice> onEvent;public static event Action onAfterUpdate;public static event Action<InputDevice,InputDeviceChange> onDeviceChange;
  public static void Emit(Key key,bool down)
  {
   var input=new LowLevel.InputEventPtr{Values=new Dictionary<Key,float>{{key,down?1:0}},Type=typeof(LowLevel.DeltaStateEvent)};
   onEvent?.Invoke(input,Keyboard.current);Keyboard.current[key].isPressed=down;
  }
  public static void AfterUpdate(){onAfterUpdate?.Invoke();}
  public static void DeviceChanged(InputDevice device,InputDeviceChange change)=>onDeviceChange?.Invoke(device,change);
  public static void Snapshot(Dictionary<Key,bool> values)
  {
   var state=new Dictionary<Key,float>();foreach(var k in Keyboard.current.allKeys)state[k.keyCode]=values.TryGetValue(k.keyCode,out bool down)&&down?1:0;
   var input=new LowLevel.InputEventPtr{Values=state,Type=typeof(LowLevel.StateEvent)};
   onEvent?.Invoke(input,Keyboard.current);foreach(var k in Keyboard.current.allKeys)k.isPressed=state[k.keyCode]>.5f;
  }
 }
}
namespace UnityEngine.InputSystem.Controls{public class KeyControl{public UnityEngine.InputSystem.Key keyCode;public bool isPressed;}}
namespace UnityEngine.InputSystem.LowLevel
{
 public struct StateEvent{}public struct DeltaStateEvent{}
 public struct InputEventPtr{internal System.Type Type;internal System.Collections.Generic.Dictionary<UnityEngine.InputSystem.Key,float> Values;public bool IsA<T>()=>Type==typeof(T);}
}
