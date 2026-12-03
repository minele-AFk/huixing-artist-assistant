using System;
using System.Collections.Generic;
namespace Huixing.Artist
{
    // Keep collider geometry in its own coordinates. Inverse mapping preserves
    // circles and line widths under rotation and non-uniform canvas scaling.
    public struct ColorTransform
    {
        public double A,B,C,D,X,Y;
        public static ColorTransform Identity=>new ColorTransform{A=1,D=1};
        public Sample Forward(double x,double y)=>new Sample(A*x+B*y+X,C*x+D*y+Y);
        public bool Inverse(double x,double y,out double localX,out double localY)
        {
            double det=A*D-B*C;localX=localY=0;
            if(double.IsNaN(det)||double.IsInfinity(det)||Math.Abs(det)<1e-20)return false;
            x-=X;y-=Y;localX=(D*x-B*y)/det;localY=(A*y-C*x)/det;return true;
        }
    }
    public sealed class ColorPath
    {
        public int Id,LayerOrder,Order,Sequence;
        public double Depth;
        public bool Filled;
        public double Radius;
        public Sample[] Points;
        public Sample[][] Rings;
        public ColorTransform Transform=ColorTransform.Identity;
        internal double MinX,MinY,MaxX,MaxY;
        internal bool Contains(double x,double y)
        {
            if(x<MinX||x>MaxX||y<MinY||y>MaxY)return false;
            if(!Transform.Inverse(x,y,out x,out y))return false;
            var p=Points;
            if(!Filled)
            {
                double rr=Radius*Radius;
                if(p.Length==1)return Sq(x-p[0].X)+Sq(y-p[0].Y)<=rr;
                for(int i=1;i<p.Length;i++)if(SegmentDistanceSquared(x,y,p[i-1],p[i])<=rr)return true;
                return false;
            }
            bool inside=false;
            if(Rings!=null){foreach(var ring in Rings){if(OnBoundary(x,y,ring))return true;if(InPolygon(x,y,ring))inside=!inside;}return inside;}
            return OnBoundary(x,y,p)||InPolygon(x,y,p);
        }
        static bool OnBoundary(double x,double y,Sample[] p)
        {
            if(p==null||p.Length<2)return false;
            for(int i=0,j=p.Length-1;i<p.Length;j=i++)if(SegmentDistanceSquared(x,y,p[j],p[i])<=1e-8)return true;
            return false;
        }
        static bool InPolygon(double x,double y,Sample[] p)
        {
            if(p==null||p.Length<3)return false;bool inside=false;
            for(int i=0,j=p.Length-1;i<p.Length;j=i++)
            {
                if((p[i].Y>y)!=(p[j].Y>y)&&x<(p[j].X-p[i].X)*(y-p[i].Y)/(p[j].Y-p[i].Y)+p[i].X)inside=!inside;
            }
            return inside;
        }
        static double Sq(double x)=>x*x;
        static double SegmentDistanceSquared(double x,double y,Sample a,Sample b)
        {
            double dx=b.X-a.X,dy=b.Y-a.Y,length=dx*dx+dy*dy;
            double t=length<1e-24?0:Math.Max(0,Math.Min(1,((x-a.X)*dx+(y-a.Y)*dy)/length));
            return Sq(x-a.X-t*dx)+Sq(y-a.Y-t*dy);
        }
        internal static bool Above(ColorPath a,ColorPath b)=>b==null||a.LayerOrder>b.LayerOrder||a.LayerOrder==b.LayerOrder&&(a.Order>b.Order||a.Order==b.Order&&(a.Depth<b.Depth||a.Depth==b.Depth&&a.Sequence>b.Sequence));
        internal bool PrepareBounds()
        {
            if(!Filled&&(Points==null||Points.Length==0||Radius<0||double.IsNaN(Radius)||double.IsInfinity(Radius)))return false;
            double minX=double.PositiveInfinity,minY=double.PositiveInfinity,maxX=double.NegativeInfinity,maxY=double.NegativeInfinity;
            if(Filled&&Rings!=null){foreach(var ring in Rings)Include(ring,ref minX,ref minY,ref maxX,ref maxY);}else Include(Points,ref minX,ref minY,ref maxX,ref maxY);
            if(double.IsInfinity(minX)||double.IsNaN(minX+minY+maxX+maxY))return false;
            double r=Filled?.0001:Radius;minX-=r;minY-=r;maxX+=r;maxY+=r;
            MinX=MinY=double.PositiveInfinity;MaxX=MaxY=double.NegativeInfinity;
            ExtendWorld(Transform.Forward(minX,minY));ExtendWorld(Transform.Forward(minX,maxY));ExtendWorld(Transform.Forward(maxX,minY));ExtendWorld(Transform.Forward(maxX,maxY));
            return !double.IsNaN(MinX+MinY+MaxX+MaxY)&&!double.IsInfinity(MinX+MinY+MaxX+MaxY);
        }
        static void Include(Sample[] points,ref double minX,ref double minY,ref double maxX,ref double maxY)
        {if(points==null)return;foreach(var p in points){minX=Math.Min(minX,p.X);maxX=Math.Max(maxX,p.X);minY=Math.Min(minY,p.Y);maxY=Math.Max(maxY,p.Y);}}
        void ExtendWorld(Sample p){MinX=Math.Min(MinX,p.X);MinY=Math.Min(MinY,p.Y);MaxX=Math.Max(MaxX,p.X);MaxY=Math.Max(MaxY,p.Y);}
    }
    public sealed class ColorHitIndex
    {
        struct Node{internal double MinX,MinY,MaxX,MaxY;internal int Start,Count,Left,Right;}
        sealed class AxisComparer:IComparer<ColorPath>
        {internal bool Y;public int Compare(ColorPath a,ColorPath b)=>(Y?a.MinY+a.MaxY:a.MinX+a.MaxX).CompareTo(Y?b.MinY+b.MaxY:b.MinX+b.MaxX);}
        readonly ColorPath[] paths;readonly List<Node> nodes=new List<Node>();
        static readonly AxisComparer X=new AxisComparer(),Y=new AxisComparer{Y=true};
        public int Count=>paths.Length;
        public ColorHitIndex(IEnumerable<ColorPath> source)
        {
            var valid=new List<ColorPath>();
            foreach(var path in source)
            {
                if(path!=null&&path.PrepareBounds())valid.Add(path);
            }
            paths=valid.ToArray();if(paths.Length>0)Build(0,paths.Length);
        }
        int Build(int start,int count)
        {
            var node=new Node{Start=start,Count=count,MinX=double.PositiveInfinity,MinY=double.PositiveInfinity,MaxX=double.NegativeInfinity,MaxY=double.NegativeInfinity};
            for(int i=start;i<start+count;i++){var p=paths[i];node.MinX=Math.Min(node.MinX,p.MinX);node.MinY=Math.Min(node.MinY,p.MinY);node.MaxX=Math.Max(node.MaxX,p.MaxX);node.MaxY=Math.Max(node.MaxY,p.MaxY);}
            int index=nodes.Count;nodes.Add(node);
            if(count>8){Array.Sort(paths,start,count,node.MaxX-node.MinX>node.MaxY-node.MinY?X:Y);int half=count/2;node.Left=Build(start,half);node.Right=Build(start+half,count-half);node.Count=0;nodes[index]=node;}
            return index;
        }
        public bool TryPick(double x,double y,Func<int,bool> visible,out int id)
        {ColorPath best=null;if(nodes.Count>0)Query(0,x,y,visible,ref best);id=best?.Id??-1;return best!=null;}
        void Query(int index,double x,double y,Func<int,bool> visible,ref ColorPath best)
        {
            var n=nodes[index];if(x<n.MinX||x>n.MaxX||y<n.MinY||y>n.MaxY)return;
            if(n.Count==0){Query(n.Left,x,y,visible,ref best);Query(n.Right,x,y,visible,ref best);return;}
            for(int i=n.Start;i<n.Start+n.Count;i++)
            {var p=paths[i];if(ColorPath.Above(p,best)&&(visible==null||visible(p.Id))&&p.Contains(x,y))best=p;}
        }
    }
}
