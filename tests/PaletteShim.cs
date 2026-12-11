// Palette API data only. RunUpdate represents the native poll/Click boundary;
// no Unity runtime or real input is loaded.
using System;
using System.Collections.Generic;
using System.Reflection;
public class PaletteButton
{public PaletteColorData PaletteColor;public int Clicks;public Action Selected;public void Click(){Clicks++;Selected?.Invoke();}}
public struct PaletteColorData {public UnityEngine.Color Value;public UnityEngine.Color AsUnityColor()=>Value;}
public class PaletteManager
{
 readonly DrawModule DrawModule;
 readonly List<PaletteButton> HostedButtons=new List<PaletteButton>();
 public PaletteManager(DrawModule module,int count=9){DrawModule=module;for(int i=0;i<count;i++)HostedButtons.Add(new PaletteButton());}
 public PaletteButton Slot(int i)=>HostedButtons[i];
 public void RunUpdate(int nativeIndex=-1)
 {
  var hooks=typeof(Huixing.Artist.ArtistPlugin).Assembly.GetType("Huixing.Artist.HookMethods");
  var prefix=hooks.GetMethod("PaletteUpdate",BindingFlags.Static|BindingFlags.NonPublic);
  if(prefix!=null&&!(bool)prefix.Invoke(null,new object[]{this}))return;
  bool result=nativeIndex>=0;var args=new object[]{result,nativeIndex};
  hooks.GetMethod("PaletteShortcut",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,args);
  if((bool)args[0]&&(int)args[1]>=0&&(int)args[1]<HostedButtons.Count)HostedButtons[(int)args[1]].Click();
 }
}
