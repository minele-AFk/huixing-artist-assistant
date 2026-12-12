using System;
using System.Collections.Generic;
namespace Huixing.Kernel
{
    public struct V2
    {
        public double X,Y;
        public V2(double x,double y){X=x;Y=y;}
        public static V2 operator +(V2 a,V2 b)=>new V2(a.X+b.X,a.Y+b.Y);
        public static V2 operator -(V2 a,V2 b)=>new V2(a.X-b.X,a.Y-b.Y);
        public static V2 operator *(V2 a,double b)=>new V2(a.X*b,a.Y*b);
        public double Length=>Math.Sqrt(X*X+Y*Y);
        public static double Dot(V2 a,V2 b)=>a.X*b.X+a.Y*b.Y;
        public static double Cross(V2 a,V2 b)=>a.X*b.Y-a.Y*b.X;
    }
    // Local quadratic regression along arc length. Raw points stay immutable;
    // corners divide the fitting domain instead of being rounded by filtering.
    public sealed class StrokeFilter
    {
        const int Capacity=33;
        readonly V2[] raw=new V2[Capacity];readonly double[] arc=new double[Capacity];readonly bool[] corners=new bool[Capacity];readonly double[,] matrix=new double[3,5];
        int count;public int Count=>count;
        public void Reset(){count=0;}
        public void Append(V2 p)
        {if(count==Capacity){Array.Copy(raw,1,raw,0,Capacity-1);count--;}raw[count++]=p;arc[0]=0;for(int i=1;i<count;i++)arc[i]=arc[i-1]+(raw[i]-raw[i-1]).Length;for(int i=0;i<count;i++)corners[i]=IsCorner(i);}
        bool IsCorner(int i)
        {if(i<=0||i>=count-1)return true;V2 a=raw[i]-raw[Math.Max(0,i-3)],b=raw[Math.Min(count-1,i+3)]-raw[i];double n=a.Length*b.Length;return n<1e-14||V2.Dot(a,b)/n<.55;}
        public V2 Position(int index,double strength,double extent=1)
        {
            V2 original=raw[index];if(strength<=0||index<2||index>=count-1||corners[index])return original;
            double reach=Math.Max(1e-6,extent*(.004+.028*Math.Min(1,strength)));
            int from=index,to=index;
            while(from>0&&arc[index]-arc[from-1]<=reach){from--;if(corners[from])break;}
            while(to<count-1&&arc[to+1]-arc[index]<=reach){to++;if(corners[to])break;}
            if(to-from<3)return original;
            var m=matrix;Array.Clear(m,0,m.Length);
            for(int i=from;i<=to;i++)
            {
                double t=(arc[i]-arc[index])/reach,t2=t*t,weight=Math.Max(.01,1-t2);
                // Equal arc lengths carry equal influence even when input
                // events bunch up while the pointer slows down.
                double span=(arc[Math.Min(to,i+1)]-arc[Math.Max(from,i-1)])/reach;
                double w=weight*weight*Math.Max(1e-9,span);
                V2 relative=raw[i]-original;
                for(int r=0;r<3;r++)
                {double basis=r==0?1:r==1?t:t2,weighted=w*basis;m[r,0]+=weighted;m[r,1]+=weighted*t;m[r,2]+=weighted*t2;m[r,3]+=weighted*relative.X;m[r,4]+=weighted*relative.Y;}
            }
            for(int c=0;c<3;c++)
            {
                int pivot=c;for(int r=c+1;r<3;r++)if(Math.Abs(m[r,c])>Math.Abs(m[pivot,c]))pivot=r;
                if(Math.Abs(m[pivot,c])<1e-12)return original;
                for(int j=c;j<5;j++){double v=m[c,j];m[c,j]=m[pivot,j];m[pivot,j]=v;}
                double d=m[c,c];for(int j=c;j<5;j++)m[c,j]/=d;
                for(int r=0;r<3;r++)if(r!=c){double f=m[r,c];for(int j=c;j<5;j++)m[r,j]-=f*m[c,j];}
            }
            double blend=Math.Sqrt(Math.Min(1,strength));
            // Bound any displacement to the local arc radius (no overshooting a cusp).
            V2 delta=new V2(m[0,3],m[0,4]);
            // Move across the stroke, never along it. Tangential drift can
            // collapse a short segment and produce folded native joins.
            V2 tangent=raw[Math.Min(to,index+2)]-raw[Math.Max(from,index-2)];double squared=V2.Dot(tangent,tangent);
            if(squared>1e-18)delta=delta-tangent*(V2.Dot(delta,tangent)/squared);
            double length=delta.Length;if(length>reach*.35)delta=delta*(reach*.35/length);
            return original+delta*blend;
        }
        public static V2[] Apply(IReadOnlyList<V2> points,double strength,double extent)
        {
            var result=new V2[points.Count];var filter=new StrokeFilter();
            for(int n=0;n<points.Count;n++){filter.Append(points[n]);for(int i=Math.Max(0,filter.Count-17);i<filter.Count;i++)result[n-filter.Count+1+i]=filter.Position(i,strength,extent);}
            if(points.Count>0){result[0]=points[0];result[points.Count-1]=points[points.Count-1];}return result;
        }
    }
}
