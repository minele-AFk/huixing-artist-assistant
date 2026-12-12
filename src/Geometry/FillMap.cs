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
        public double EffectiveGap{get;private set;}
        public bool SeedBlocked{get;private set;}
        public string BuildStage{get;private set;}="";
        public void Reset(){cached=null;key=long.MinValue;RetainedBytes=0;}
        public Region Solve(IReadOnlyList<InkPath> source,V2 seed,double minX,double minY,double maxX,double maxY,double gap,long revision,CancellationToken token)
        {
            EffectiveGap=gap;SeedBlocked=false;BuildMilliseconds=0;
            // Rejoining several variable-width meshes and closing their
            // contours can dominate even on a moderately sized drawing.
            int vertices=source.Sum(p=>p.GroupBoundary?.Sum(r=>r.Length)??p.Points.Length);
            if(vertices>20000||vertices>2400&&gap>0&&source.Any(p=>p.GroupBoundary!=null||p.BoundaryOnly))
            {
                Reset();CacheHit=false;BuildStage="计算密集线稿区域";var clock=Stopwatch.StartNew();
                var region=DenseFillMap.Solve(source,seed,minX,minY,maxX,maxY,gap,token,out double actual,out bool blocked);
                EffectiveGap=actual;SeedBlocked=blocked;BuildMilliseconds=clock.Elapsed.TotalMilliseconds;return region;
            }
            return SolveCore(source,seed,minX,minY,maxX,maxY,gap,revision,token,true,null);
        }
        Region SolveCore(IReadOnlyList<InkPath> source,V2 seed,double minX,double minY,double maxX,double maxY,double gap,long revision,CancellationToken token,bool retry,Paths64 rawWalls)
        {
            if(maxX<=minX||maxY<=minY||gap<0||double.IsNaN(gap)||double.IsInfinity(gap))throw new ArgumentException("Invalid fill bounds");
            if(seed.X<=minX||seed.X>=maxX||seed.Y<=minY||seed.Y>=maxY)return null;
            long stamp=Fingerprint(source,minX,minY,maxX,maxY,gap,revision);var tree=cached;CacheHit=tree!=null&&stamp==key;
            if(!CacheHit)
            {
                var clock=Stopwatch.StartNew();double extent=Math.Max(maxX-minX,maxY-minY),error=Math.Max(1/VectorGeometry.Scale,extent*1e-6);
                bool close=gap>0&&source.Any(p=>p.Closed||p.GroupBoundary!=null);
                double arcTolerance=Math.Max(error,Math.Min(gap/16,extent/4096))*VectorGeometry.Scale;
                Paths64 walls;
                if(close)
                {
                    BuildStage="闭合笔画缺口";
                    // Dilation distributes over a union. Expand each original
                    // stroke first, avoiding the pathological offset of a huge
                    // connected, almost-zero-width hair outline mesh.
                    walls=new Paths64();foreach(var path in source){token.ThrowIfCancellationRequested();walls.AddRange(OutlineWall(path,arcTolerance/VectorGeometry.Scale,token,gap/2));}
                }
                else{BuildStage="读取线稿边界";if(rawWalls==null)rawWalls=OutlineWalls(source,error,token);walls=new Paths64(rawWalls);}
                BuildStage="连接线稿端点";
                if(gap>0)foreach(var link in Links(source,gap,token))walls.AddRange(OutlineWall(link,close?arcTolerance/VectorGeometry.Scale:error,token,close?gap/2:0));
                // Geometry outside this rectangle cannot change its interior;
                // retain a two-gap halo for the closing operation.
                walls=Clipper.RectClip(new Rect64((long)((minX-gap*2)*VectorGeometry.Scale),(long)((minY-gap*2)*VectorGeometry.Scale),
                    (long)((maxX+gap*2)*VectorGeometry.Scale),(long)((maxY+gap*2)*VectorGeometry.Scale)),walls);
                if(close)
                {
                    BuildStage="合并填色边界";
                    // Gap closing only needs subpixel arcs. Reusing the stroke
                    // outline precision here produces very dense offset curves.
                    double simplify=Math.Min(gap/64,extent/8192)*VectorGeometry.Scale;
                    double offset=gap*VectorGeometry.Scale/2;
                    token.ThrowIfCancellationRequested();
                    var expanded=SimplifyWalls(Clipper.Union(walls,FillRule.NonZero),simplify);
                    token.ThrowIfCancellationRequested();
                    BuildStage="恢复笔画轮廓";
                    walls=Clipper.InflatePaths(SimplifyWalls(expanded,simplify),-offset,JoinType.Round,EndType.Polygon,4,arcTolerance);
                }
                BuildStage="查找封闭区域";token.ThrowIfCancellationRequested();var boundary=VectorGeometry.Encode(new[]{new V2(minX,minY),new V2(maxX,minY),new V2(maxX,maxY),new V2(minX,maxY)});
                var clip=new Clipper64();clip.AddSubject(new Paths64{boundary});clip.AddClip(walls);tree=new PolyTree64();
                if(!clip.Execute(ClipType.Difference,FillRule.NonZero,tree))throw new InvalidOperationException("Fill geometry failed");
                BuildMilliseconds+=clock.Elapsed.TotalMilliseconds;long bytes=Measure(tree);
                if(bytes<=CacheBudget){cached=tree;key=stamp;RetainedBytes=bytes;}else Reset();
            }
            var point=new Point64(seed.X*VectorGeometry.Scale,seed.Y*VectorGeometry.Scale);
            var selected=At(tree,point,token);
            if(selected==null&&retry&&gap>0)
            {
                // Closing a large gap can erase a genuinely empty, narrow hair
                // compartment. Retry once below the click's actual clearance.
                double extent=Math.Max(maxX-minX,maxY-minY),error=Math.Max(1/VectorGeometry.Scale,extent*1e-6);
                if(rawWalls==null)rawWalls=OutlineWalls(source,error,token);
                double clearance=Clearance(rawWalls,seed,out bool blocked,token);SeedBlocked=blocked;
                if(!blocked&&clearance>1/VectorGeometry.Scale)
                {
                    EffectiveGap=Math.Min(gap*.5,clearance*1.8);
                    return SolveCore(source,seed,minX,minY,maxX,maxY,EffectiveGap,revision,token,false,rawWalls);
                }
            }
            if(selected==null)return null;
            var face=Face(selected);
            if(gap>0&&source.Any(p=>p.Closed||p.GroupBoundary!=null))
            {
                // Restore original corners only where they cannot reach another
                // open region behind a repaired gap.
                BuildStage="恢复尖角";
                if(rawWalls==null)rawWalls=OutlineWalls(source,Math.Max(1/VectorGeometry.Scale,Math.Max(maxX-minX,maxY-minY)*1e-6),token);
                var boundary=VectorGeometry.Encode(new[]{new V2(minX,minY),new V2(maxX,minY),new V2(maxX,maxY),new V2(minX,maxY)});
                var rawTree=new PolyTree64();var cut=new Clipper64();
                cut.AddSubject(new Paths64{boundary});cut.AddClip(rawWalls);
                if(!cut.Execute(ClipType.Difference,FillRule.NonZero,rawTree))throw new InvalidOperationException("Raw fill geometry failed");
                var raw=At(rawTree,point,token);
                if(raw==null){SeedBlocked=true;return null;}
                var original=Face(raw);
                var bounds=Clipper.GetBounds(raw.Polygon);
                // Small enclosed cells (hair, folds, highlights) often have a
                // waist narrower than the requested repair. Preserve the whole
                // connected pocket if it cannot escape to the background.
                double unit=VectorGeometry.Scale;
                bool pocket=bounds.left>minX*unit&&bounds.top>minY*unit&&bounds.right<maxX*unit&&bounds.bottom<maxY*unit&&
                    Math.Abs(Clipper.Area(original))<(maxX-minX)*(maxY-minY)*unit*unit/64&&
                    source.All(p=>p.Closed||p.GroupBoundary!=null);
                var neighbours=pocket?new Paths64():Clipper.Intersect(original,OtherFaces(tree,selected),FillRule.NonZero);
                if(neighbours.Count==0)face=original;
                else
                {
                    var lobes=new PolyTree64();var difference=new Clipper64();
                    difference.AddSubject(original);difference.AddClip(face);
                    if(difference.Execute(ClipType.Difference,FillRule.NonZero,lobes))
                    {
                        for(int i=0;i<lobes.Count;i++)
                        {
                            token.ThrowIfCancellationRequested();
                            var lobe=Face(lobes[i]);
                            if(Clipper.Intersect(lobe,neighbours,FillRule.NonZero).Count==0)face.AddRange(lobe);
                        }
                        face=Clipper.Intersect(face,original,FillRule.NonZero);
                    }
                }
            }
            return new Region{Rings=face.Select(VectorGeometry.Decode).ToArray()};
        }
        static Paths64 Face(PolyPath64 node)
        {
            var face=new Paths64{node.Polygon};
            for(int i=0;i<node.Count;i++)face.Add(node[i].Polygon);
            return face;
        }
        static Paths64 OtherFaces(PolyPath64 tree,PolyPath64 except)
        {
            var result=new Paths64();
            void Collect(PolyPath64 node)
            {
                if(node.Polygon!=null&&!node.IsHole&&node!=except)result.AddRange(Face(node));
                for(int i=0;i<node.Count;i++)Collect(node[i]);
            }
            Collect(tree);return result;
        }
        static PolyPath64 At(PolyPath64 tree,Point64 point,CancellationToken token)
        {
            PolyPath64 selected=null;
            Action<PolyPath64> visit=null;visit=node=>
            {
                token.ThrowIfCancellationRequested();if(node.Polygon!=null&&!node.IsHole&&Clipper.PointInPolygon(point,node.Polygon)==PointInPolygonResult.IsInside)
                {
                    bool hole=false;for(int i=0;i<node.Count;i++)if(Clipper.PointInPolygon(point,node[i].Polygon)!=PointInPolygonResult.IsOutside){hole=true;break;}
                    if(!hole)selected=node;
                }
                for(int i=0;i<node.Count;i++)visit(node[i]);
            };visit(tree);
            return selected;
        }
        static Paths64 OutlineWalls(IReadOnlyList<InkPath> source,double error,CancellationToken token)
        {
            var result=new Paths64();foreach(var path in source){token.ThrowIfCancellationRequested();result.AddRange(OutlineWall(path,error,token));}return result;
        }
        static Paths64 OutlineWall(InkPath path,double error,CancellationToken token,double extra=0)
        {
            if(path.GroupBoundary!=null)
            {
                var contours=new Paths64(path.GroupBoundary.Select(r=>{var p=VectorGeometry.Encode(r);if(!Clipper.IsPositive(p))p.Reverse();return p;}));
                var result=new Paths64();foreach(var ring in Clipper.Union(contours,FillRule.NonZero))
                    result.AddRange(OutlineWall(new InkPath(VectorGeometry.Decode(ring),Math.Max(1/VectorGeometry.Scale,error*.1),true,true),error,token,extra));
                return result;
            }
            if(path.GroupBoundary==null&&path.Points!=null&&path.Points.Length>1&&path.Points.Any(p=>(p-path.Points[0]).Length>1e-9)&&path.Radii!=null&&path.Radii.Length==path.Points.Length&&
               path.A==1&&path.B==0&&path.C==0&&path.D==1&&path.X==0&&path.Y==0&&
               path.Radii[0]>=0&&!double.IsInfinity(path.Radii[0])&&path.Radii.All(r=>r==path.Radii[0]))
            {
                // Offset constant-width native paths directly; constructing and
                // unioning a disc at every vertex is costly on dense line art.
                token.ThrowIfCancellationRequested();
                if(path.Points.Any(p=>double.IsNaN(p.X+p.Y)||double.IsInfinity(p.X+p.Y)||Math.Abs(p.X)>100000||Math.Abs(p.Y)>100000))throw new ArgumentException("Invalid stroke point");
                return Clipper.InflatePaths(new Paths64{VectorGeometry.Encode(path.Points)},(Math.Max(1/VectorGeometry.Scale,path.Radii[0])+extra)*VectorGeometry.Scale,
                    JoinType.Round,path.Closed?EndType.Joined:EndType.Round,4,error*VectorGeometry.Scale);
            }
            var outline=VectorGeometry.Outline(path,error,true,true,true,token);
            return extra>0?Clipper.InflatePaths(outline,extra*VectorGeometry.Scale,JoinType.Round,EndType.Polygon,4,error*VectorGeometry.Scale):outline;
        }
        static double Clearance(Paths64 walls,V2 seed,out bool blocked,CancellationToken token)
        {
            var at=new Point64(seed.X*VectorGeometry.Scale,seed.Y*VectorGeometry.Scale);int winding=0;double distance=double.PositiveInfinity;
            foreach(var wall in walls)
            {
                token.ThrowIfCancellationRequested();var inside=Clipper.PointInPolygon(at,wall);
                if(inside==PointInPolygonResult.IsOn){blocked=true;return 0;}
                if(inside==PointInPolygonResult.IsInside)winding+=Math.Sign(Clipper.Area(wall));
                for(int i=0,j=wall.Count-1;i<wall.Count;j=i++)
                {
                    var a=new V2(wall[j].X/VectorGeometry.Scale,wall[j].Y/VectorGeometry.Scale);
                    var b=new V2(wall[i].X/VectorGeometry.Scale,wall[i].Y/VectorGeometry.Scale);var axis=b-a;double length=V2.Dot(axis,axis);
                    double t=length>0?Math.Max(0,Math.Min(1,V2.Dot(seed-a,axis)/length)):0;
                    distance=Math.Min(distance,(seed-(a+axis*t)).Length);
                }
            }
            blocked=winding!=0;return distance;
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
        internal static IEnumerable<InkPath> Links(IReadOnlyList<InkPath> paths,double gap,CancellationToken token)
        {
            if(!paths.Any(p=>!p.Closed&&p.GroupBoundary==null&&p.Points.Length>=2))yield break;
            paths=paths.Select(p=>new InkPath(p.Points.Select(p.World).ToArray(),0,p.Closed,p.BoundaryOnly){Radii=p.Radii.Select(r=>r*p.RadiusScale).ToArray()}).ToArray();
            double maxRadius=0;foreach(var p in paths)if(p.Radii.Length>0)maxRadius=Math.Max(maxRadius,p.Radii.Max());
            double cell=Math.Max(1e-6,gap+maxRadius*2);var segments=new List<Segment>();var grid=new Dictionary<(int,int),List<int>>();
            for(int owner=0;owner<paths.Count;owner++)
            {
                var p=paths[owner];if(p.Points.Length<2)continue;for(int i=0;i<p.Points.Length-1+(p.Closed?1:0);i++)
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
