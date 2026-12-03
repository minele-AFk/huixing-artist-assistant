namespace Huixing.Artist
{
    public static class MenuShortcut
    {
        public static bool ShouldToggle(ShortcutBuffer keys,string binding,bool menuOpen,bool typing)
        {return keys.Down("F6")||keys.Down(binding)&&(menuOpen||!typing);}
    }
}
