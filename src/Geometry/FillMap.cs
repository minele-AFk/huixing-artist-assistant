using System;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using Clipper2Lib;
namespace Huixing.Kernel
{
    public sealed class FillMap
    {
        public const long CacheBudget=4*1024*1024;
        PolyTree64 cached;long key=long.MinValue;
        public long RetainedBytes{get;private set;}
        public bool CacheHit{get;private set;}
        public double BuildMilliseconds{get;private set;}
        public void Reset(){cached=null;key=long.MinValue;RetainedBytes=0;}
        public Region Solve(IReadOnlyList<InkPath> source,V2 seed,double minX,double minY,double maxX,double maxY,double gap,long revision,CancellationToken token)
        {
            if(maxX<=minX||maxY<=minY||gap<0||double.IsNaN(gap)||double.IsInfinity(gap))throw new ArgumentException("Invalid fill bounds");
            if(seed.X<=minX||seed.X>=maxX||seed.Y<=minY||seed.Y>=maxY)return null;
            long stamp=Fingerprint(source,minX,minY,maxX,maxY,gap,revision);var tree=cached;CacheHit=tree!=null&&stamp==key;
            if(!CacheHit)
            {
                var clock=Stopwatch.StartNew();double extent=Math.Max(maxX-minX,maxY-minY),error=Math.Max(1/VectorGeometry.Scale,extent*1e-6);
                var walls=new Paths64();
                foreach(var path in source){token.ThrowIfCancellationRequested();walls.AddRange(VectorGeometry.Outline(path,error,true,true,true,token));}
                if(gap>0)foreach(var link in Links(source,gap,token))walls.AddRange(VectorGeometry.Outline(link,error,true,true,true,token));
                if(gap>0&&source.Any(p=>p.Closed||p.GroupBoundary!=null))
                {
                    // Gap closing only needs subpixel arcs. Reusing the stroke
                    // outline precision here produces very dense offset curves.
                    double arcTolerance=Math.Max(error,Math.Min(gap/16,extent/4096))*VectorGeometry.Scale;
                    double simplify=Math.Min(gap/64,extent/8192)*VectorGeometry.Scale;
                    double offset=gap*VectorGeometry.Scale/2;
                    token.ThrowIfCancellationRequested();
                    var mergedWalls=SimplifyWalls(Clipper.Union(walls,FillRule.NonZero),simplify);
                    var expanded=Clipper.InflatePaths(mergedWalls,offset,JoinType.Round,EndType.Polygon,4,arcTolerance);
                    token.ThrowIfCancellationRequested();
                    walls=Clipper.InflatePaths(SimplifyWalls(expanded,simplify),-offset,JoinType.Round,EndType.Polygon,4,arcTolerance);
                }
                token.ThrowIfCancellationRequested();var boundary=VectorGeometry.Encode(new[]{new V2(minX,minY),new V2(maxX,minY),new V2(maxX,maxY),new V2(minX,maxY)});
                var clip=new Clipper64();clip.AddSubject(new Paths64{boundary});clip.AddClip(walls);tree=new PolyTree64();
                if(!clip.Execute(ClipType.Difference,FillRule.NonZero,tree))throw new InvalidOperationException("Fill geometry failed");
                BuildMilliseconds=clock.Elapsed.TotalMilliseconds;long bytes=Measure(tree);
                if(bytes<=CacheBudget){cached=tree;key=stamp;RetainedBytes=bytes;}else Reset();
            }
            else BuildMilliseconds=0;
            var point=new Point64(seed.X*VectorGeometry.Scale,seed.Y*VectorGeometry.Scale);PolyPath64 selected=null;
            Action<PolyPath64> visit=null;visit=node=>
            {
                token.ThrowIfCancellationRequested();if(node.Polygon!=null&&!node.IsHole&&Clipper.PointInPolygon(point,node.Polygon)==PointInPolygonResult.IsInside)
                {
                    bool hole=false;for(int i=0;i<node.Count;i++)if(Clipper.PointInPolygon(point,node[i].Polygon)!=PointInPolygonResult.IsOutside){hole=true;break;}
                    if(!hole)selected=node;
                }
                for(int i=0;i<node.Count;i++)visit(node[i]);
            };visit(tree);if(selected==null)return null;
            var rings=new List<V2[]>{VectorGeometry.Decode(selected.Polygon)};for(int i=0;i<selected.Count;i++)rings.Add(VectorGeometry.Decode(selected[i].Polygon));
            return new Region{Rings=rings.ToArray()};
        }
        static Paths64 SimplifyWalls(Paths64 walls,double tolerance)
        {
            var result=new Paths64(walls.Count);
            foreach(var wall in walls)
            {
                var simplified=Clipper.SimplifyPath(wall,tolerance);
                // Restore any thin contour that simplification would collapse.
                double area=Clipper.Area(simplified);
                result.Add(simplified.Count>=3&&area!=0&&Math.Sign(area)==Math.Sign(Clipper.Area(wall))?simplified:wall);
            }
            return result;
        }
        static long Measure(PolyPath64 p){long size=256+(p.Polygon?.Capacity??0)*32L;for(int i=0;i<p.Count;i++)size+=Measure(p[i]);return size;}
        static long Fingerprint(IReadOnlyList<InkPath> paths,params double[] values)
        {
            ulong hash=14695981039346656037;Action<double> add=v=>{hash=unchecked((hash^(ulong)BitConverter.DoubleToInt64Bits(v))*1099511628211);};
            foreach(double v in values)add(v);foreach(var p in paths){add(p.A);add(p.B);add(p.C);add(p.D);add(p.X);add(p.Y);if(p.GroupBoundary!=null){foreach(var ring in p.GroupBoundary){add(ring.Length);foreach(var v in ring){add(v.X);add(v.Y);}}}add(p.Closed?1:0);add(p.Points.Length);for(int i=0;i<p.Points.Length;i++){add(p.Points[i].X);add(p.Points[i].Y);add(p.Radii[i]);}}return unchecked((long)hash);
        }
        static long Fingerprint(IReadOnlyList<InkPath> paths,double x,double y,double xx,double yy,double gap,long revision)=>Fingerprint(paths,x,y,xx,yy,gap,(double)revision);
        struct Segment{internal int Owner,Index;internal V2 A,B;internal double Radius;}
        static IEnumerable<InkPath> Links(IReadOnlyList<InkPath> paths,double gap,CancellationToken token)
        {
            paths=paths.Select(p=>new InkPath(p.Points.Select(p.World).ToArray(),0,p.Closed,p.BoundaryOnly){Radii=p.Radii.Select(r=>r*p.RadiusScale).ToArray()}).ToArray();
            double maxRadius=0;foreach(var p in paths)if(p.Radii.Length>0)maxRadius=Math.Max(maxRadius,p.Radii.Max());
            double cell=Math.Max(1e-6,gap+maxRadius*2);var segments=new List<Segment>();var grid=new Dictionary<(int,int),List<int>>();
            for(int owner=0;owner<paths.Count;owner++)
            {
                var p=paths[owner];for(int i=0;i<p.Points.Length-1+(p.Closed?1:0);i++)
                {
                    token.ThrowIfCancellationRequested();var s=new Segment{Owner=owner,Index=i,A=p.Points[i],B=p.Points[(i+1)%p.Points.Length],Radius=Math.Max(p.Radii[i],p.Radii[(i+1)%p.Points.Length])};
                    int id=segments.Count;segments.Add(s);
                    int count=Math.Max(1,(int)Math.Ceiling((s.B-s.A).Length/cell));if(count>100000)throw new InvalidOperationException("Gap index too large");
                    var cells=new HashSet<(int,int)>();for(int j=0;j<=count;j++){var q=s.A+(s.B-s.A)*(j/(double)count);var k=((int)Math.Floor(q.X/cell),(int)Math.Floor(q.Y/cell));if(!cells.Add(k))continue;if(!grid.TryGetValue(k,out var list))grid[k]=list=new List<int>();list.Add(id);}
                }
            }
            for(int owner=0;owner<paths.Count;owner++)
            {
                var p=paths[owner];if(p.Closed||p.Points.Length<2)continue;
                foreach(int end in new[]{0,p.Points.Length-1})
                {
                    token.ThrowIfCancellationRequested();V2 a=p.Points[end],direction=a-p.Points[end==0?1:end-1],bestPoint=new V2();double best=double.PositiveInfinity,bestRadius=0;
                    int x=(int)Math.Floor(a.X/cell),y=(int)Math.Floor(a.Y/cell);var seen=new HashSet<int>();
                    for(int dx=-1;dx<=1;dx++)for(int dy=-1;dy<=1;dy++)if(grid.TryGetValue((x+dx,y+dy),out var list))foreach(int id in list)
                    {
                        if(!seen.Add(id))continue;var s=segments[id];if(s.Owner==owner&&(Math.Abs(s.Index-end)<2||end==0&&s.Index==p.Points.Length-2))continue;
                        V2 axis=s.B-s.A;double l2=V2.Dot(axis,axis);if(l2<1e-20)continue;double t=Math.Max(0,Math.Min(1,V2.Dot(a-s.A,axis)/l2));V2 q=s.A+axis*t,d=q-a;double distance=d.Length,free=distance-p.Radii[end]-s.Radius;
                        if(free<=0||free>gap||free>=best||V2.Dot(d,direction)<.35*distance*direction.Length)continue;
                        best=free;bestPoint=q;bestRadius=Math.Max(1/VectorGeometry.Scale,Math.Min(p.Radii[end],s.Radius));
                    }
                    if(!double.IsInfinity(best))yield return new InkPath(new[]{a,bestPoint},bestRadius);
                }
            }
        }
    }
}
