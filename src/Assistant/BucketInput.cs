using UnityEngine;
namespace Huixing.Artist
{
    // Own a fill click before native hover/recolor and debounce can swallow it.
    internal static class BucketInput
    {
        static ArtistPlugin owner;static DrawModule module;static int frame=-1;
        static void Notice(DrawModule m,string message)=>ArtistPlugin.Instance.Notice(message);
        internal static bool Owns(DrawModule m)
        {
            var p=ArtistPlugin.Instance;
            return p!=null&&p.Compatible&&p.Settings.Fill&&!p.View.FullScreen&&m!=null&&
                m==GameAccess.Module&&m.ActiveDrawTool==DrawModule.DrawTool.Fill&&
                GameAccess.Ready&&GameAccess.SupportsLayersFor(m);
        }
        internal static void Tick()
        {
            var m=GameAccess.Module;
            if(Owns(m)&&HookMethods.NativePrimaryDown()&&m.GetWorldCoordsIfOverDrawSurface(out var point)&&DrawModule.IsDirectlyOverDrawSurface())Handle(m,point);
        }
        internal static bool Handle(DrawModule m,Vector2 point)
        {
            if(!Owns(m))return false;
            var p=ArtistPlugin.Instance;
            if(!HookMethods.NativePrimaryDown())return true;
            if(!Application.isFocused||p.Recording!=null||GameAccess.Typing||p.OverUi||p.ColorDragActive||GamePause.Paused)return true;
            if(owner==p&&module==m&&frame==Time.frameCount)return true;
            owner=p;module=m;frame=Time.frameCount;
            if(!GameAccess.CanRequestFill)
            {
                Notice(m,GameAccess.SupportsLayers&&!GameAccess.Visible(m.SelectedLayer)?"当前图层已隐藏，请先打开显示":
                    p.AdapterBusy?"自动绘画正在占用画布":p.Captures?.Replaying==true?"快照处理中，请稍候":"请先结束当前笔画或等待画布处理完成");
                return true;
            }
            p.Run(()=>
            {
                if(p.Work.FillPending){p.Work.Fill(m,point);return;}
                var target=p.Work.Busy?null:p.FindBucketTarget(m,point);
                var color=m.GetActiveColorToUse();
                if(target!=null)
                {
                    if(target.RGBColor==color){Notice(m,"该笔画已经是当前颜色");return;}
                    if(!p.Work.RecolorGroup(m,target,color))
                    {
                        var before=target.RGBColor;target.SetColor(color);m.TrackLineUpdateAndForward(target,before,color);
                        target.LineFillable?.AssignOriginalColor();
                    }
                    Notice(m,"笔画已改色");m.ToolSounds.PlayFillSound();
                }
                else if(!p.Work.Fill(m,point))Notice(m,"当前画布暂不支持增强填色");
            });
            return true;
        }
    }
}
