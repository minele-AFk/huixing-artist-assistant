using System.Linq;
using System.Collections.Generic;
using UnityEngine;
namespace Huixing.Artist
{
    public sealed partial class ArtistPlugin
    {
        readonly int[] layerDigitFrame={-1,-1,-1};readonly bool[] layerDigitClaimed=new bool[3];
        int layerPressFrame=-1,palettePressFrame=-1;
        readonly Dictionary<ShortcutBuffer.Press,bool> layerPressClaims=new Dictionary<ShortcutBuffer.Press,bool>();
        readonly HashSet<ShortcutBuffer.Press> palettePresses=new HashSet<ShortcutBuffer.Press>();
        int layerWindowFrame=-1;
        DrawModule layerInputModule;bool layerInputReady;
        internal void PrepareLayerInput()
        {
            ModeLayers.Tick();
            bool ready=GameAccess.Ready;
            if(ready&&(!layerInputReady||layerInputModule!=GameAccess.Module)&&Settings.Layers&&GameAccess.SupportsLayers&&GameAccess.Idle)
                Run(()=>GameAccess.SelectLayer(Settings.DefaultLayer));
            layerInputReady=ready;layerInputModule=GameAccess.Module;
        }
        internal string LayerWindowBindingLabel=>Settings.Keys["layers"]=="Backquote"?"反引号":Settings.Keys["layers"];
        internal bool LayerWindowExpanded=>Settings.Layers&&Settings.LayerWindow&&!Settings.LayerMinimized&&!(View.Immersed&&Settings.HidePanels);
        bool LayerControlsAvailable=>Compatible&&Application.isFocused&&Recording==null&&Settings.Layers&&GameAccess.Ready&&GameAccess.SupportsLayers&&!GameAccess.Typing;
        internal bool LayerInputBlocked=>!Compatible||!Application.isFocused||Recording!=null||GameAccess.Typing||Menu||(Overlay?.LayerShortcutBlocked??false);
        bool LayerDigitsOwned=>LayerControlsAvailable&&LayerWindowExpanded&&Overlay!=null&&Settings.DigitLayers&&GameAccess.CanChangeLayer&&!LayerInputBlocked;
        static bool PlainDigit(ShortcutBuffer.Press press)=>!press.Control&&!press.Shift&&!press.Alt&&!press.Meta;
        bool PlainLayerKeys(int index)
        {
            var press=KeyboardInput.Buffer.Frame.LastOrDefault(p=>p.Key=="Digit"+(index+1));
            return press!=null?!press.Control&&!press.Shift&&!press.Alt&&!press.Meta:
                !GameAccess.Ctrl&&!GameAccess.Shift&&!GameAccess.Meta&&!GameAccess.KeyHeld("LeftAlt")&&!GameAccess.KeyHeld("RightAlt");
        }
        internal bool SuppressLayerPaletteShortcut(int index)
        {
            KeyboardInput.EnsureFrame();
            var press=KeyboardInput.Buffer.Frame.LastOrDefault(p=>p.Key=="Digit"+(index+1));
            return ClaimLayerDigit(index,press);
        }
        bool ClaimLayerDigit(int index,ShortcutBuffer.Press press)
        {
            if(layerPressFrame!=Time.frameCount){layerPressFrame=Time.frameCount;layerPressClaims.Clear();}
            if(press!=null&&layerPressClaims.TryGetValue(press,out bool claimed))return claimed;
            bool result=ClaimLayerDigitCore(index,press);
            if(press!=null)layerPressClaims[press]=result;
            return result;
        }
        bool ClaimLayerDigitCore(int index,ShortcutBuffer.Press press)
        {
            if(index<0||index>=3)return false;
            if(press!=null)
            {
                PrepareLayerInput();ProcessLayerWindowShortcut();
                if(!LayerDigitsOwned||!PlainDigit(press)||NativeShortcutGuard.Collision(press.Key)!=null)return false;
                try{GameAccess.SelectLayer(Settings.ReverseLayers?index:2-index);return true;}
                catch(System.Exception error){Notice("图层选择失败，数字键保留原版换色："+error.GetBaseException().Message);return false;}
            }
            PrepareLayerInput();
            ProcessLayerWindowShortcut();
            if(layerDigitFrame[index]!=Time.frameCount)
            {
                layerDigitFrame[index]=Time.frameCount;layerDigitClaimed[index]=false;
                if(LayerDigitsOwned&&PlainLayerKeys(index)&&NativeShortcutGuard.Collision("Digit"+(index+1))==null)
                {
                    // Claim and execute together. A native-first Update must
                    // not swallow the digit if our later Tick becomes busy.
                    try{GameAccess.SelectLayer(Settings.ReverseLayers?index:2-index);layerDigitClaimed[index]=true;}
                    catch(System.Exception error){Notice("图层选择失败，数字键保留原版换色："+error.GetBaseException().Message);}
                }
            }
            return layerDigitClaimed[index];
        }
        internal bool ProcessLayerPaletteInput(PaletteManager palette)
        {
            if(!Compatible||!GameAccess.Ready||!GameAccess.IsCurrentPalette(palette))return true;
            KeyboardInput.EnsureFrame();
            if(!Application.isFocused||Recording!=null||GameAccess.Typing||LayerInputBlocked)return false;
            if(palettePressFrame!=Time.frameCount){palettePressFrame=Time.frameCount;palettePresses.Clear();}
            bool hasDigits=false;
            foreach(var press in KeyboardInput.Buffer.Frame)
            {
                if(press.Key.Length!=6||!press.Key.StartsWith("Digit")||press.Key[5]<'1'||press.Key[5]>'9')continue;
                hasDigits=true;if(!palettePresses.Add(press))continue;
                int index=press.Key[5]-'1';
                if(!ClaimLayerDigit(index,press))Run(()=>GameAccess.ClickPaletteSlot(palette,index));
            }
            // A buffered edge has already run its one action. Do not also run
            // the native live-key poll, including a delayed second reader.
            return !hasDigits;
        }
        void ProcessLayerWindowShortcut()
        {
            if(layerWindowFrame==Time.frameCount)return;
            layerWindowFrame=Time.frameCount;
            if(LayerControlsAvailable&&AssistantKeyDown("layers"))ToggleLayerWindow();
        }
        internal void ToggleLayerWindow()
        {
            if(!Settings.Layers)return;
            if(Settings.LayerWindow&&!Settings.LayerMinimized)Settings.LayerMinimized=true;
            else{Settings.LayerWindow=true;Settings.LayerMinimized=false;}
            SaveSoon();Overlay?.RefreshPage();
        }
        internal void ProcessLayerShortcuts()
        {
            KeyboardInput.EnsureFrame();
            PrepareLayerInput();
            // Window visibility is UI state and can change while geometry works.
            ProcessLayerWindowShortcut();
            if(!LayerControlsAvailable)return;
            foreach(var press in KeyboardInput.Buffer.Frame)for(int i=0;i<3;i++)if(press.Key=="Digit"+(i+1))ClaimLayerDigit(i,press);
        }
    }
    internal static partial class HookMethods
    {
        static bool PaletteUpdate(PaletteManager __instance)=>P?.ProcessLayerPaletteInput(__instance)??true;
        // Native PaletteManager independently polls Digit1..9 in its own Update.
        // Intercept that result rather than globally disabling keyboard input or
        // undoing a color change after its palette selection has already run.
        static void PaletteShortcut(ref bool __result,ref int index)
        {if(__result&&(P?.SuppressLayerPaletteShortcut(index)??false)){__result=false;index=-1;}}
    }
    internal static partial class GameAccess
    {
        static readonly System.Reflection.FieldInfo PaletteModule=typeof(PaletteManager).GetField("DrawModule",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic),PaletteButtons=typeof(PaletteManager).GetField("HostedButtons",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
        internal static bool IsCurrentPalette(PaletteManager palette)=>ReferenceEquals(PaletteModule.GetValue(palette),Module);
        internal static void ClickPaletteSlot(PaletteManager palette,int index)
        {
            var buttons=(List<PaletteButton>)PaletteButtons.GetValue(palette);
            if(index>=0&&index<buttons.Count)buttons[index].Click();
        }
    }
}
