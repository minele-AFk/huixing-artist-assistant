using UnityEngine;
namespace Huixing.Artist
{
    public sealed partial class ArtistPlugin
    {
        int menuShortcutFrame=-1;
        internal bool ProcessMenuShortcut(bool typing)
        {
            if(!Compatible||!Application.isFocused||Recording!=null||menuShortcutFrame==Time.frameCount)return false;
            if(!MenuShortcut.ShouldToggle(KeyboardInput.Buffer,Settings.Keys["menu"],Menu,typing))return false;
            if(KeyboardInput.Buffer.Down("F6")&&NativeShortcutGuard.Collision("F6")!=null)
            {Notice("菜单备用键 F6 与原版改键冲突，请改回原版按键或使用菜单主键");return false;}
            if(!KeyboardInput.Buffer.Down("F6")&&!ShortcutAllowed("menu"))return false;
            menuShortcutFrame=Time.frameCount;
            Menu=!Menu;if(Menu)MouseThrough=false;Overlay?.MenuVisibilityChanged();return true;
        }
    }
}
