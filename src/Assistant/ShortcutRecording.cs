using System;
using System.Linq;
using UnityEngine;
namespace Huixing.Artist
{
    public sealed partial class ArtistPlugin
    {
        internal bool ProcessShortcutRecording()
        {
            if(Recording==null)return false;
            if(!Compatible||!Application.isFocused)return true;
            if(KeyboardInput.Buffer.Down("F6"))
            {
                Recording=null;
                if(NativeShortcutGuard.Collision("F6")!=null){Notice("已取消快捷键录入；F6与原版改键冲突，请使用菜单主键");return true;}
                Menu=true;MouseThrough=false;Overlay?.MenuVisibilityChanged();Notice("已取消快捷键录入；助手菜单已打开");return true;
            }
            var key=KeyboardInput.Buffer.ForRecording(Recording=="menu"||Recording=="straight");
            if(key==null)return true;
            if(key.Key=="Escape"){Recording=null;return true;}
            if(key.Alt||key.Meta){Notice("助手快捷键不使用Alt/Win；左Alt+数字保留游戏换色");return true;}
            string name=key.Key;
            if(key.Control&&!name.EndsWith("Ctrl"))name="Ctrl+"+name;
            else if(key.Shift&&!name.EndsWith("Shift"))name="Shift+"+name;
            if(key.Control&&key.Shift||!Settings.ValidAssistantBinding(Recording,name))
            {Notice("此组合不可用：Tab/数字/Esc/F6保留；画笔预设的Ctrl用于保存");return true;}
            if(Settings.Keys.Any(p=>p.Key!=Recording&&NativeShortcutGuard.SamePrimary(p.Value,name)))
            {Notice("此按键已被其他助手功能使用，请换一个主键");return true;}
            string conflict=NativeShortcutGuard.Collision(name);
            if(conflict!=null){Notice("该按键与原版“"+conflict+"”重叠，请换一个按键");return true;}
            Settings.Keys[Recording]=name;Recording=null;SaveSoon();Notice("快捷键已保存");return true;
        }
    }
}
