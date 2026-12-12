using System;
using System.Collections.Generic;

namespace Huixing.Kernel
{
    // Arc length is measured in canvas units. A short moving tail is
    // visible while drawing, so release need not reconstruct the stroke.
    public sealed class BrushDynamics
    {
        readonly List<double> lengths=new List<double>(),body=new List<double>();
        V2 last,tangent;
        double width,turn,travel,taper,minimum,gamma;
        bool manual;
        public int FirstChanged{get;private set;}
        public void Begin(double extent,double radius,double min,double curve,bool keyMode)
        {
            lengths.Clear();body.Clear();travel=turn=0;tangent=new V2();
            minimum=min;gamma=curve;manual=keyMode;width=keyMode?0:.72;
            taper=Math.Max(extent*.007,Math.Min(extent*.024,radius*3.5));
            FirstChanged=0;
        }
        public void Append(V2 point,bool pressed,double angle,double response)
        {
            double step=body.Count==0?0:(point-last).Length;
            if(manual&&body.Count==0&&pressed)width=1;
            if(step>1e-10)
            {
                travel+=step;
                if(manual)
                    // A short squeeze must register even with a large brush.
                    width+=((pressed?1:0)-width)*Math.Max(.36,1-Math.Exp(-3.5*step/taper));
                else
                {
                    V2 axis=(point-last)*(1/step);
                    if(tangent.Length<1e-9)tangent=axis;
                    double follow=1-Math.Exp(-step*(.75+response*4)/taper);
                    turn=Math.Max(turn*Math.Exp(-step/taper),Math.Min(1,1-V2.Dot(tangent,axis)));
                    var next=tangent*(1-follow)+axis*follow;
                    tangent=next.Length<1e-8?axis:next*(1/next.Length);
                    double radians=angle*Math.PI/180;
                    double broad=Math.Abs(tangent.X*Math.Sin(radians)-tangent.Y*Math.Cos(radians));
                    double target=Math.Min(1,.49+.40*broad+.42*turn);
                    width+=(target-width)*(1-Math.Exp(-3*step/taper));
                }
            }
            last=point;
            lengths.Add(travel);body.Add(width);
            if(manual)FirstChanged=body.Count-1;
            else while(FirstChanged+1<body.Count&&travel-lengths[FirstChanged+1]>taper)FirstChanged++;
        }
        public double Thickness(int i)
        {
            double w=body[i];
            if(!manual)
            {
                // At low sampling rates keep a two-point stroke visible.
                double d=Math.Min(lengths[i],travel-lengths[i]);
                double ramp=Math.Min(1,d/Math.Min(taper,Math.Max(1e-9,travel*.45)));
                if(body.Count<3)ramp=.48;
                w*=ramp*(2-ramp);
            }
            return minimum+(1-minimum)*Math.Pow(Math.Max(0,Math.Min(1,w)),gamma);
        }
    }
}
