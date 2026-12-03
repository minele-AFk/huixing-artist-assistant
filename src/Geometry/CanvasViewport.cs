using System;
namespace Huixing.Kernel
{
    public sealed class CanvasViewport
    {
        public double Zoom{get;private set;}=1;public double Left{get;private set;}public double Bottom{get;private set;}
        public double Size=>1/Zoom;
        static double Clamp(double value,double a,double b)=>Math.Max(a,Math.Min(b,value));
        public V2 Map(V2 display)=>new V2(Left+display.X/Zoom,Bottom+display.Y/Zoom);
        public void Scale(double factor,V2 anchor){V2 before=Map(anchor);Zoom=Clamp(Zoom*factor,1,8);Left=Clamp(before.X-anchor.X/Zoom,0,1-Size);Bottom=Clamp(before.Y-anchor.Y/Zoom,0,1-Size);}
        public void Pan(V2 delta){Left=Clamp(Left-delta.X/Zoom,0,1-Size);Bottom=Clamp(Bottom-delta.Y/Zoom,0,1-Size);}
        public void Center(V2 point){Left=Clamp(point.X-Size/2,0,1-Size);Bottom=Clamp(point.Y-Size/2,0,1-Size);}
        public void Reset(){Zoom=1;Left=Bottom=0;}
    }
}
