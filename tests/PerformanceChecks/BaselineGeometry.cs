// 0.1.5 production geometry, retained only for an offline comparison.
using System;
using System.Collections.Generic;
using Huixing.Artist;
namespace Huixing.Baseline
{
    public static class StrokeGeometry
    {
        public static List<Sample> Outline(IList<Sample> points,double radius,double gamma,double minimum,bool roundStart,bool roundEnd,bool sharp)
        {
            var clean=new List<Sample>();foreach(var p in points)if(clean.Count==0||Distance(p,clean[clean.Count-1])>1e-7)clean.Add(p);
            if(clean.Count<2)return new List<Sample>();
            var left=new List<Sample>();var right=new List<Sample>();
            for(int i=0;i<clean.Count;i++)
            {
                var a=clean[Math.Max(0,i-1)];var b=clean[Math.Min(clean.Count-1,i+1)];double dx=b.X-a.X,dy=b.Y-a.Y;
                double length=Math.Max(1e-8,Math.Sqrt(dx*dx+dy*dy)),r=radius*Math.Max(minimum,Math.Pow(Math.Max(0,Math.Min(1,clean[i].Pressure)),gamma));
                double nx=-dy/length,ny=dx/length;
                if(sharp&&i>0&&i<clean.Count-1)
                {
                    double vx=clean[i+1].X-clean[i].X,vy=clean[i+1].Y-clean[i].Y,v=Math.Max(1e-8,Math.Sqrt(vx*vx+vy*vy));
                    r*=Math.Min(2,1/Math.Max(.5,Math.Abs(nx*(-vy/v)+ny*(vx/v))));
                }
                left.Add(new Sample(clean[i].X+nx*r,clean[i].Y+ny*r));right.Add(new Sample(clean[i].X-nx*r,clean[i].Y-ny*r));
            }
            var result=new List<Sample>(left);
            if(roundEnd)Cap(result,clean[clean.Count-1],left[left.Count-1],right[right.Count-1]);
            right.Reverse();result.AddRange(right);
            if(roundStart)Cap(result,clean[0],right[right.Count-1],left[0]);return result;
        }
        static void Cap(List<Sample> target,Sample center,Sample a,Sample b)
        {
            double angle=Math.Atan2(a.Y-center.Y,a.X-center.X),r=Distance(a,center);
            for(int i=1;i<8;i++){double t=angle-Math.PI*i/8;target.Add(new Sample(center.X+Math.Cos(t)*r,center.Y+Math.Sin(t)*r));}
        }
        public static double Distance(Sample a,Sample b)=>Math.Sqrt((a.X-b.X)*(a.X-b.X)+(a.Y-b.Y)*(a.Y-b.Y));
        public static List<Tuple<int,int>> CloseGaps(IList<Sample> endpoints,double tolerance)
        {
            var result=new List<Tuple<int,int>>();if(tolerance<=0)return result;
            // Grid neighborhood bounds work to local endpoints, not every stroke pair.
            var grid=new Dictionary<Tuple<int,int>,List<int>>();var used=new HashSet<int>();
            for(int i=0;i<endpoints.Count;i++)
            {
                int x=(int)Math.Floor(endpoints[i].X/tolerance),y=(int)Math.Floor(endpoints[i].Y/tolerance),best=-1;double distance=tolerance;
                for(int dx=-1;dx<=1;dx++)for(int dy=-1;dy<=1;dy++)
                {
                    List<int> list;if(!grid.TryGetValue(Tuple.Create(x+dx,y+dy),out list))continue;
                    foreach(int j in list){if(used.Contains(j)||j/2==i/2)continue;double d=Distance(endpoints[i],endpoints[j]);if(d>1e-7&&d<distance){best=j;distance=d;}}
                }
                if(best>=0){result.Add(Tuple.Create(best,i));used.Add(best);used.Add(i);}
                var key=Tuple.Create(x,y);if(!grid.ContainsKey(key))grid[key]=new List<int>();grid[key].Add(i);
            }
            return result;
        }
    }
}
