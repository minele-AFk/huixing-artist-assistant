using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using Clipper2Lib;
namespace Huixing.Kernel
{
    public sealed class InkPath
    {
        public V2[] Points;public double[] Radii;public bool Closed,BoundaryOnly;
        public V2[][] GroupBoundary;
        public double A=1,B,C,D=1,X,Y;
        public V2 World(V2 p)=>new V2(A*p.X+B*p.Y+X,C*p.X+D*p.Y+Y);
        public double RadiusScale=>Math.Max(Math.Sqrt(A*A+C*C),Math.Sqrt(B*B+D*D));
        public InkPath(V2[] points,double radius,bool closed=false,bool boundaryOnly=false){Points=points;Radii=Enumerable.Repeat(radius,points.Length).ToArray();Closed=closed;BoundaryOnly=boundaryOnly;}
    }
    public sealed class Region
    {
        public V2[][] Rings;
        public double Area=>Math.Abs(Rings.Sum(r=>SignedArea(r)));
        public static double SignedArea(V2[] r){double a=0;for(int i=0;i<r.Length;i++)a+=V2.Cross(r[i],r[(i+1)%r.Length]);return a/2;}
        public bool Contains(V2 p)
        {bool inside=false;foreach(var ring in Rings){bool cross=false;for(int i=0,j=ring.Length-1;i<ring.Length;j=i++)if((ring[i].Y>p.Y)!=(ring[j].Y>p.Y)&&p.X<(ring[j].X-ring[i].X)*(p.Y-ring[i].Y)/(ring[j].Y-ring[i].Y)+ring[i].X)cross=!cross;if(cross)inside=!inside;}return inside;}
    }
    public static class VectorGeometry
    {
        public const double Scale=10000000d;
        public static Path64 Encode(IEnumerable<V2> p)=>new Path64(p.Select(v=>new Point64(v.X*Scale,v.Y*Scale)));
        public static V2[] Decode(Path64 p)=>p.Select(v=>new V2(v.X/Scale,v.Y/Scale)).ToArray();
        static Path64 Positive(IEnumerable<V2> points){var p=Encode(points);if(!Clipper.IsPositive(p))p.Reverse();return p;}
        static Path64 Disc(V2 p,double radius,double error)
        {
            int n=Math.Max(12,(int)Math.Ceiling(Math.PI/Math.Acos(Math.Max(-1,1-Math.Min(radius,error)/radius))));n=Math.Min(1024,n);
            var result=new Path64(n);for(int i=0;i<n;i++){double t=i*Math.PI*2/n;result.Add(new Point64((p.X+radius*Math.Cos(t))*Scale,(p.Y+radius*Math.Sin(t))*Scale));}return result;
        }
        public static Paths64 Outline(InkPath stroke,double error,bool roundStart,bool roundEnd,bool roundJoins,CancellationToken token)
        {
            if(stroke.GroupBoundary!=null)
            {
                var walls=new Paths64();var joined=Clipper.Union(new Paths64(stroke.GroupBoundary.Select(p=>Positive(p))),FillRule.NonZero);
                foreach(var path in joined)walls.AddRange(Outline(new InkPath(Decode(path),Math.Max(1/Scale,error*.1),true,true),error,false,false,true,token));return Clipper.Union(walls,FillRule.NonZero);
            }
            if(stroke.Points==null||stroke.Radii==null||stroke.Points.Length!=stroke.Radii.Length)throw new ArgumentException("Invalid stroke geometry");
            bool repeated=false;for(int i=1;i<stroke.Points.Length;i++)if((stroke.Points[i]-stroke.Points[i-1]).Length<1e-9){repeated=true;break;}
            if(repeated)
            {
                var points=new List<V2>();var radii=new List<double>();for(int i=0;i<stroke.Points.Length;i++)
                {if(points.Count>0&&(points[points.Count-1]-stroke.Points[i]).Length<1e-9)radii[radii.Count-1]=Math.Max(radii[radii.Count-1],stroke.Radii[i]);else{points.Add(stroke.Points[i]);radii.Add(stroke.Radii[i]);}}
                var compact=new InkPath(points.ToArray(),0,stroke.Closed,stroke.BoundaryOnly){Radii=radii.ToArray(),A=stroke.A,B=stroke.B,C=stroke.C,D=stroke.D,X=stroke.X,Y=stroke.Y};return Outline(compact,error,roundStart,roundEnd,roundJoins,token);
            }
            var pieces=new Paths64();var batches=new Paths64();int n=stroke.Points.Length;
            for(int i=0;i<n;i++)
            {
                token.ThrowIfCancellationRequested();double r=stroke.Radii[i];if(r<0||double.IsNaN(r)||double.IsInfinity(r))throw new ArgumentException("Invalid stroke radius");
                if(r==0)r=1/Scale;
                V2 p=stroke.Points[i];if(double.IsNaN(p.X+p.Y)||double.IsInfinity(p.X+p.Y)||Math.Abs(p.X)>100000||Math.Abs(p.Y)>100000)throw new ArgumentException("Invalid stroke point");
                if(roundJoins&&(stroke.Closed||i>0&&i<n-1)||i==0&&roundStart||i==n-1&&roundEnd||n==1)pieces.Add(Disc(p,r,error));
                if(i<n-1||stroke.Closed)
                {
                    int j=(i+1)%n;V2 d=stroke.Points[j]-p;double length=d.Length;if(length>1e-12){V2 normal=new V2(-d.Y/length,d.X/length);pieces.Add(Positive(new[]{p+normal*r,stroke.Points[j]+normal*stroke.Radii[j],stroke.Points[j]-normal*stroke.Radii[j],p-normal*r}));}
                }
                if(!roundJoins&&(stroke.Closed||i>0&&i<n-1))
                {
                    V2 a=p-stroke.Points[(i+n-1)%n],b=stroke.Points[(i+1)%n]-p;if(a.Length>1e-12&&b.Length>1e-12)
                    {V2 na=new V2(-a.Y/a.Length,a.X/a.Length),nb=new V2(-b.Y/b.Length,b.X/b.Length),sum=na+nb;double denom=V2.Dot(sum,nb);V2 tip=Math.Abs(denom)>1e-8?sum*(r/denom):nb*r;if(tip.Length>r*4)tip=tip*(r*4/tip.Length);pieces.Add(Positive(new[]{p+na*r,p+tip,p+nb*r,p}));pieces.Add(Positive(new[]{p-na*r,p-tip,p-nb*r,p}));}
                }
                if(pieces.Count>=384){batches.AddRange(Clipper.Union(pieces,FillRule.NonZero));pieces.Clear();}
            }
            batches.AddRange(pieces);token.ThrowIfCancellationRequested();var local=Clipper.Union(batches,FillRule.NonZero);
            if(stroke.A==1&&stroke.B==0&&stroke.C==0&&stroke.D==1&&stroke.X==0&&stroke.Y==0)return local;
            var world=new Paths64(local.Select(p=>Encode(Decode(p).Select(stroke.World))));return Clipper.Union(world,FillRule.NonZero);
        }
        // Simple bounded partitions avoid weakly-simple hole bridges and keep
        // native mesh generation finite without requiring the plugin on peers.
        public static List<V2[]> Partition(Paths64 region,CancellationToken token)
        {
            var tree=new PolyTree64();var engine=new Clipper64();engine.AddSubject(region);engine.Execute(ClipType.Union,FillRule.NonZero,tree);
            var result=new List<V2[]>();
            Action<PolyPath64> visit=null;visit=node=>
            {
                token.ThrowIfCancellationRequested();if(node.Polygon!=null&&!node.IsHole)
                {
                    if(node.Count==0&&node.Polygon.Count<=256){result.Add(Decode(Clipper.TrimCollinear(node.Polygon)));}
                    else
                    {
                        var area=new Paths64{node.Polygon};for(int i=0;i<node.Count;i++)area.Add(node[i].Polygon);
                        var status=Clipper.Triangulate(area,out Paths64 triangles);if(status!=TriangulateResult.success)throw new InvalidOperationException("Polygon triangulation failed: "+status);
                        result.AddRange(MergePieces(triangles,token).Select(Decode));
                    }
                }
                for(int i=0;i<node.Count;i++)visit(node[i]);
            };visit(tree);return result;
        }
        // Native fills render below ink. Cover the half-cell contour error
        // and let adjacent opaque parts share the same antialiasing strip.
        // Offset each simple mesh once instead of clipping every triangle
        // against the whole drawing. Keep transparent coverage single-pass.
        public static List<V2[]> FillParts(Region region,double x,double y,double xx,double yy,bool opaque,CancellationToken token)
        {
            var paths=new Paths64(region.Rings.Select(Encode));
            if(!opaque)return Partition(paths,token);
            double pad=Math.Max(xx-x,yy-y)*Scale/2048;
            // Remove staircase chatter well inside the overlap allowance.
            foreach(var path in paths)
            {
                var clean=Clipper.SimplifyPath(path,pad*.55);
                if(clean.Count>=3&&Clipper.IsPositive(clean)==Clipper.IsPositive(path))
                {path.Clear();path.AddRange(clean);}
            }
            var exact=Partition(paths,token);
            var bounds=new Rect64((long)(x*Scale),(long)(y*Scale),(long)(xx*Scale),(long)(yy*Scale));
            var result=new List<V2[]>();
            foreach(var part in exact)
            {
                token.ThrowIfCancellationRequested();
                var grown=Clipper.InflatePaths(new Paths64{Encode(part)},pad,JoinType.Miter,EndType.Polygon,2,pad*.2);
                var clipped=Clipper.RectClip(bounds,grown);
                if(clipped.Count==1&&clipped[0].Count>256)
                    clipped[0]=Clipper.SimplifyPath(clipped[0],pad*.45);
                if(clipped.Count==0){result.Add(part);continue;}
                if(clipped.Count==1&&clipped[0].Count<=256)result.Add(Decode(clipped[0]));
                else result.AddRange(Partition(clipped,token));
            }
            return result;
        }
        // A long, thin, concave mesh can lose triangles in the native
        // renderer. Split opaque ink along its centerline, not across
        // it. One shared segment preserves even bevelled or sharp joins.
        public static List<V2[]> StrokeParts(InkPath ink,double extent,bool start,bool end,bool round,CancellationToken token)
        {
            var result=new List<V2[]>();
            int n=ink.Points.Length;
            if(n==0)return result;
            double error=Math.Max(1/Scale,Math.Min(extent/40000,ink.Radii.Max()*.001));
            for(int first=0;first<n;first+=15)
            {
                token.ThrowIfCancellationRequested();
                int count=Math.Min(17,n-first);
                var pts=new V2[count];var radii=new double[count];
                Array.Copy(ink.Points,first,pts,0,count);Array.Copy(ink.Radii,first,radii,0,count);
                bool last=first+count==n;
                var part=new InkPath(pts,0){Radii=radii};
                var paths=Outline(part,error,first==0?start:round,last?end:round,round,token);
                // Near-collinear chains can leave no usable ear for the game's
                // float triangulator. Allow at most 0.103 px at 4096 px and
                // protect fine tips by also bounding error by local radius.
                double tolerance=Math.Min(extent/40000, radii.Min()*.1);
                for(int i=0;i<paths.Count;i++)
                {
                    var path=Clipper.SimplifyPath(paths[i],Math.Max(1,tolerance*Scale));
                    if(path.Count>=3&&Clipper.IsPositive(paths[i])==Clipper.IsPositive(path))paths[i]=path;
                }
                if(paths.Count==1&&paths[0].Count<=192)result.Add(Decode(paths[0]));
                else result.AddRange(PressureParts(paths,extent/4096,token));
                if(last)break;
            }
            return result;
        }
        public static List<V2[]> PressureParts(Paths64 region,double overlap,CancellationToken token)
        {
            var exact=Partition(region,token);if(overlap<=0||exact.Count<2)return exact;
            // Adjacent opaque meshes need a small shared interior strip for
            // native antialiasing. Clip it to the exact footprint so endpoints,
            // outside edges and holes retain their original shape.
            var result=new List<V2[]>();
            foreach(var part in exact)
            {
                token.ThrowIfCancellationRequested();
                var expanded=Clipper.InflatePaths(new Paths64{Encode(part)},overlap*Scale,JoinType.Miter,EndType.Polygon);
                var clipped=Clipper.Intersect(expanded,region,FillRule.NonZero);
                result.AddRange(Partition(clipped,token));
            }
            return result;
        }
        static Paths64 MergePieces(Paths64 triangles,CancellationToken token)
        {
            // Merges adjacent faces only while their union is a simple polygon.
            // The coverage remains exact and every native mesh has <=256 points.
            var active=triangles.Select(t=>new Path64(t)).ToList();var edgeMap=new Dictionary<string,int>();
            for(int i=0;i<active.Count;i++)
            {
                token.ThrowIfCancellationRequested();var p=active[i];if(p==null)continue;bool merged=false;
                for(int k=0;k<p.Count;k++)
                {
                    string key=Edge(p[k],p[(k+1)%p.Count]);if(edgeMap.TryGetValue(key,out int j)&&j!=i&&active[j]!=null&&active[j].Count+p.Count<=258)
                    {
                        var union=Clipper.Union(new Paths64{p,active[j]},FillRule.NonZero);
                        if(union.Count==1&&union[0].Count<=256){active[j]=null;active[i]=Clipper.TrimCollinear(union[0]);i--;merged=true;break;}
                    }
                    edgeMap[key]=i;
                }
                if(merged)continue;
            }
            return new Paths64(active.Where(p=>p!=null));
        }
        static string Edge(Point64 a,Point64 b){bool reverse=a.X>b.X||a.X==b.X&&a.Y>b.Y;return reverse?b.X+","+b.Y+":"+a.X+","+a.Y:a.X+","+a.Y+":"+b.X+","+b.Y;}
    }
}
