namespace Huixing.Artist
{
    public sealed partial class ArtistPlugin
    {
        internal bool ProcessMenuShortcut(bool typing)
        {
            if(!MenuShortcut.ShouldToggle(KeyboardInput.Buffer,Settings.Keys["menu"],Menu,typing))return false;
            if(!KeyboardInput.Buffer.Down("F6")&&!ShortcutAllowed("menu"))return false;
            Menu=!Menu;if(Menu)MouseThrough=false;Overlay?.MenuVisibilityChanged();return true;
        }
    }
}
