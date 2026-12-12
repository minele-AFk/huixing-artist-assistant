using System;
using System.Collections.Generic;
namespace Huixing.Kernel
{
    // Synthetic width from motion, not a hardware pressure measurement.
    public sealed class MousePressure
    {
        V2 previous,direction;double time,speed,filtered=.72;bool started;
        public double Current{get;private set;}=1;
        public void Reset(){started=false;direction=new V2();speed=0;filtered=.72;Current=1;}
        public double Add(V2 position,double seconds,double extent,double sensitivity,double minimum,bool natural=true,double nibAngle=35,double directionResponse=.55)
        {
            if(double.IsNaN(seconds)||double.IsInfinity(seconds)||extent<=0||double.IsNaN(extent))throw new ArgumentException("Invalid motion sample");
            minimum=Math.Max(.02,Math.Min(.9,minimum));sensitivity=Math.Max(.1,Math.Min(4,sensitivity));
            nibAngle=Math.Max(0,Math.Min(90,nibAngle));directionResponse=Math.Max(.08,Math.Min(1,directionResponse));
            if(!started){previous=position;time=seconds;started=true;filtered=Math.Max(minimum,.72);Current=filtered;return Current;}
            V2 delta=position-previous;double distance=delta.Length/extent,dt=seconds-time;
            // Native callbacks may repeat in the same frame. Do not turn these
            // into an infinite speed or make a stationary hold grow a blob.
            if(dt<=1e-6){previous=position;return Current;}
            previous=position;time=seconds;
            if(distance<=1e-10)return Current;
            double elapsed=Math.Min(dt,.1),target,blend;
            if(natural)
            {
                // Mouse-only ink angle: width follows the relationship between
                // travel direction and a fixed oblique nib. Time and speed do
                // not set thickness; they only reject same-frame callbacks.
                V2 unit=delta*(1/delta.Length),nib=new V2(Math.Cos(Math.PI*nibAngle/180),Math.Sin(Math.PI*nibAngle/180));
                if(direction.Length<1e-12)direction=unit;
                else
                {
                    double follow=Math.Max(.08,Math.Min(directionResponse,distance/.025));
                    direction=direction*(1-follow)+unit*follow;direction=direction.Length<1e-9?unit:direction*(1/direction.Length);
                }
                double cross=Math.Abs(direction.X*nib.Y-direction.Y*nib.X);
                target=minimum+(1-minimum)*(.35+.65*cross);
                blend=Math.Max(.12,Math.Min(.55,distance/.025));
            }
            else
            {
                double motion=distance/Math.Max(1d/1000,dt);
                speed+=(motion-speed)*(1-Math.Exp(-elapsed/.045));
                target=minimum+(1-minimum)/(1+speed*1.5*sensitivity);
                blend=1-Math.Exp(-elapsed/.045);
            }
            filtered+=(target-filtered)*blend;
            Current=Math.Max(minimum,Math.Min(1,filtered));return Current;
        }
        public static double[] Finish(IReadOnlyList<V2> points,IReadOnlyList<double> pressures,double extent,double minimum)
        {
            if(points.Count!=pressures.Count)throw new ArgumentException("Pressure sample mismatch");
            // A release must not redraw widths the user already saw. All width
            // changes happen while drawing, never via a retrospective taper.
            var result=new double[pressures.Count];for(int i=0;i<result.Length;i++)result[i]=pressures[i];
            return result;
        }
    }
}
