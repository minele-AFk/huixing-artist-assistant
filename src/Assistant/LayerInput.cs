using System.Linq;
using UnityEngine;
namespace Huixing.Artist
{
    public sealed partial class ArtistPlugin
    {
        readonly int[] layerDigitFrame={-1,-1,-1};readonly bool[] layerDigitClaimed=new bool[3];
        internal string LayerWindowBindingLabel=>Settings.Keys["layers"]=="Backquote"?"反引号":Settings.Keys["layers"];
        internal bool LayerWindowExpanded=>Settings.Layers&&Settings.LayerWindow&&!Settings.LayerMinimized&&!(View.Immersed&&Settings.HidePanels);
        bool LayerControlsAvailable=>Compatible&&Application.isFocused&&Recording==null&&Settings.Layers&&GameAccess.Ready&&GameAccess.Module is LayerDrawModule&&!GameAccess.Typing;
        bool LayerDigitsOwned=>LayerControlsAvailable&&LayerWindowExpanded&&Overlay!=null&&Settings.DigitLayers&&GameAccess.Idle&&!OverUi;
        bool PlainLayerKeys(int index)
        {
            var press=KeyboardInput.Buffer.Frame.LastOrDefault(p=>p.Key=="Digit"+(index+1));
            return press!=null?!press.Control&&!press.Shift&&!press.Alt:
                !GameAccess.Ctrl&&!GameAccess.Shift&&!GameAccess.KeyHeld("LeftAlt")&&!GameAccess.KeyHeld("RightAlt");
        }
        internal bool SuppressLayerPaletteShortcut(int index)
        {
            if(index<0||index>=3)return false;
            KeyboardInput.EnsureFrame();
            if(layerDigitFrame[index]!=Time.frameCount)
            {layerDigitFrame[index]=Time.frameCount;layerDigitClaimed[index]=LayerDigitsOwned&&PlainLayerKeys(index)&&NativeShortcutGuard.Collision("Digit"+(index+1))==null;}
            return layerDigitClaimed[index];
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
            if(!LayerControlsAvailable)return;
            // Window visibility is UI state and can change while geometry works.
            if(AssistantKeyDown("layers"))ToggleLayerWindow();
            if(!LayerDigitsOwned)return;
            for(int i=0;i<3;i++)if(GameAccess.KeyDown("Digit"+(i+1))&&SuppressLayerPaletteShortcut(i))
            {int layer=Settings.ReverseLayers?i:2-i;Run(()=>GameAccess.SelectLayer(layer));}
        }
    }
    internal static partial class HookMethods
    {
        // Native PaletteManager independently polls Digit1..9 in its own Update.
        // Intercept that result rather than globally disabling keyboard input or
        // undoing a color change after its palette selection has already run.
        static void PaletteShortcut(ref bool __result,ref int index)
        {if(__result&&(P?.SuppressLayerPaletteShortcut(index)??false)){__result=false;index=-1;}}
    }
}
