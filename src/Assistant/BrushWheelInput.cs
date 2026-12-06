using UnityEngine;
using UnityEngine.InputSystem;
namespace Huixing.Artist
{
    public sealed partial class ArtistPlugin
    {
        int brushWheelFrame=-1;
        internal bool ProcessBrushWheel()
        {
            if(!Compatible||!Application.isFocused||Recording!=null||!Settings.BrushWheel||
                !GameAccess.Ready||!GameAccess.Idle||GameAccess.Typing||OverUi||GameAccess.Ctrl||Mouse.current==null)return false;
            float delta=Mouse.current.scroll.ReadValue().y;
            if(float.IsNaN(delta)||float.IsInfinity(delta)||delta==0||!MouseOverCanvas())return false;
            // The native size component and our Update may run in either order.
            // The same wheel sample must change the real preference only once.
            if(brushWheelFrame==Time.frameCount)return true;
            brushWheelFrame=Time.frameCount;
            GameAccess.SetBrush(DrawModule.BrushSize.Value+(delta>0?1:-1));
            return true;
        }
    }
}
