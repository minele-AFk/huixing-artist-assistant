using System;
using System.Collections.Generic;
namespace Huixing.Artist
{
    public struct Sample
    {
        public double X,Y,Pressure;
        public Sample(double x,double y,double pressure=1){X=x;Y=y;Pressure=pressure;}
    }
    public static class StrokeGeometry
    {
        public static List<Sample> Outline(IList<Sample> points,double radius,double gamma,double minimum,bool roundStart,bool roundEnd,bool sharp)
        {
            IList<Sample> clean=points;
            for(int i=1;i<points.Count;i++)if(Distance(points[i],points[i-1])<=1e-7)
            {
                var filtered=new List<Sample>(points.Count);foreach(var p in points)if(filtered.Count==0||Distance(p,filtered[filtered.Count-1])>1e-7)filtered.Add(p);
                clean=filtered;break;
            }
            if(clean.Count<2)return new List<Sample>();
            var result=new List<Sample>(clean.Count*2+(roundStart?7:0)+(roundEnd?7:0));var right=new Sample[clean.Count];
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
                result.Add(new Sample(clean[i].X+nx*r,clean[i].Y+ny*r));right[i]=new Sample(clean[i].X-nx*r,clean[i].Y-ny*r);
            }
            if(roundEnd)Cap(result,clean[clean.Count-1],result[clean.Count-1],right[right.Length-1]);
            for(int i=right.Length-1;i>=0;i--)result.Add(right[i]);
            if(roundStart)Cap(result,clean[0],right[0],result[0]);return result;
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
            // Remove paired endpoints immediately and group exact duplicates.
            // Coincident endpoints otherwise accumulate into quadratic scans.
            var grid=new Dictionary<Cell,Dictionary<Coordinate,LinkedList<int>>>();
            for(int i=0;i<endpoints.Count;i++)
            {
                int x=(int)Math.Floor(endpoints[i].X/tolerance),y=(int)Math.Floor(endpoints[i].Y/tolerance),best=-1;double distance=tolerance;
                LinkedListNode<int> bestNode=null;Dictionary<Coordinate,LinkedList<int>> bestBucket=null;int cellOrder=0,bestCell=-1;
                for(int dx=-1;dx<=1;dx++)for(int dy=-1;dy<=1;dy++)
                {
                    int order=cellOrder++;if(!grid.TryGetValue(new Cell(x+dx,y+dy),out var bucket))continue;
                    foreach(var group in bucket.Values)
                    {
                        var node=group.First;if(node.Value/2==i/2)node=node.Next;if(node==null)continue;int j=node.Value;
                        double d=Distance(endpoints[i],endpoints[j]);
                        if(d>1e-7&&(d<distance||best>=0&&d==distance&&order==bestCell&&j<best))
                        {best=j;distance=d;bestNode=node;bestBucket=bucket;bestCell=order;}
                    }
                }
                if(best>=0)
                {
                    result.Add(Tuple.Create(best,i));var group=bestNode.List;group.Remove(bestNode);
                    if(group.Count==0)bestBucket.Remove(new Coordinate(endpoints[best]));
                }
                else
                {
                    var key=new Cell(x,y);if(!grid.TryGetValue(key,out var bucket))grid[key]=bucket=new Dictionary<Coordinate,LinkedList<int>>();
                    var coord=new Coordinate(endpoints[i]);if(!bucket.TryGetValue(coord,out var group))bucket[coord]=group=new LinkedList<int>();group.AddLast(i);
                }
            }
            return result;
        }
        struct Cell:IEquatable<Cell>
        {readonly int x,y;internal Cell(int a,int b){x=a;y=b;}public bool Equals(Cell b)=>x==b.x&&y==b.y;public override bool Equals(object b)=>b is Cell c&&Equals(c);public override int GetHashCode()=>unchecked(x*397^y);}
        struct Coordinate:IEquatable<Coordinate>
        {readonly double x,y;internal Coordinate(Sample p){x=p.X;y=p.Y;}public bool Equals(Coordinate b)=>x.Equals(b.x)&&y.Equals(b.y);public override bool Equals(object b)=>b is Coordinate c&&Equals(c);public override int GetHashCode()=>unchecked(x.GetHashCode()*397^y.GetHashCode());}
    }
}
