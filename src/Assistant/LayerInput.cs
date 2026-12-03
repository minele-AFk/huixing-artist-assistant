using UnityEngine;
namespace Huixing.Artist
{
    public sealed partial class ArtistPlugin
    {
        readonly int[] layerDigitFrame={-1,-1,-1};readonly bool[] layerDigitClaimed=new bool[3];
        internal string LayerWindowBindingLabel=>Settings.Keys["layers"]=="Backquote"?"反引号":Settings.Keys["layers"];
        bool LayerControlsAvailable=>Compatible&&Application.isFocused&&Recording==null&&Settings.Layers&&GameAccess.Ready&&GameAccess.Module is LayerDrawModule&&!GameAccess.Typing;
        bool LayerDigitsOwned=>LayerControlsAvailable&&Settings.DigitLayers&&GameAccess.Idle&&!OverUi;
        bool PlainLayerKeys=>!GameAccess.Ctrl&&!GameAccess.Shift&&!GameAccess.KeyHeld("LeftAlt")&&!GameAccess.KeyHeld("RightAlt");
        internal bool SuppressLayerPaletteShortcut(int index)
        {
            if(index<0||index>=3)return false;
            if(layerDigitFrame[index]!=Time.frameCount)
            {layerDigitFrame[index]=Time.frameCount;layerDigitClaimed[index]=LayerDigitsOwned&&PlainLayerKeys&&NativeShortcutGuard.Collision("Digit"+(index+1))==null;}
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
            if(!LayerControlsAvailable)return;
            // Window visibility is UI state and can change while geometry works.
            if(AssistantKeyDown("layers"))ToggleLayerWindow();
            if(!LayerDigitsOwned||!PlainLayerKeys)return;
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
