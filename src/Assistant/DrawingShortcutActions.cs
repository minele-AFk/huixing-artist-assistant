using UnityEngine;
namespace Huixing.Artist
{
    public sealed partial class ArtistPlugin
    {
        int drawingShortcutFrame=-1;
        internal void ProcessDrawingShortcutActions()
        {
            if(!Compatible||!Application.isFocused||Recording!=null||!GameAccess.Idle||GameAccess.Typing||OverUi||EditingBusy||drawingShortcutFrame==Time.frameCount)return;
            drawingShortcutFrame=Time.frameCount;
            if(Settings.Pressure&&AssistantKeyDown("pressure"))
            {MenuGameSettings_D.UsePenPressure.Value=!MenuGameSettings_D.UsePenPressure.Value;Notice("游戏压感："+MenuGameSettings_D.UsePenPressure.Value);}
            if(Settings.PopupPalette&&AssistantKeyDown("palette"))TogglePalette();
            if(Settings.Immersive&&GameAccess.Module is ChainDrawModule&&AssistantKeyDown("immersive"))View.SetImmersive(!View.Immersed,Settings);
        }
    }
}
