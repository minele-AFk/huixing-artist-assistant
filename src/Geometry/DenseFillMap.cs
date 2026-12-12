using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Clipper2Lib;
namespace Huixing.Kernel
{
    // Bounded scan conversion for imported artwork with hundreds of thousands
    // of vertices. Output is native vector contours at <=1/4096 canvas extent.
    public static class DenseFillMap
    {
        const int Side=4096;
        public static Region Solve(IReadOnlyList<InkPath> paths,V2 seed,double x,double y,double xx,double yy,double gap,
            CancellationToken token,out double effectiveGap,out bool seedBlocked)
        {
            effectiveGap=gap;seedBlocked=false;
            if(xx<=x||yy<=y||gap<0||double.IsNaN(gap)||double.IsInfinity(gap))throw new ArgumentException("Invalid fill bounds");
            if(seed.X<=x||seed.X>=xx||seed.Y<=y||seed.Y>=yy)return null;
            double step=Math.Max(xx-x,yy-y)/Side;
            int cols=(int)Math.Ceiling((xx-x)/step),rows=(int)Math.Ceiling((yy-y)/step);
            int cx=(int)((seed.X-x)/step),cy=(int)((seed.Y-y)/step);
            int margin=4+(int)Math.Min(Side,Math.Ceiling(gap/step));
            // Keep the same global sample grid. Accept a local solve only
            // when its contour is separated from every artificial cut by
            // more than a full closing diameter.
            int radius=384+margin;
            if(margin<384)
            {
                int l=Math.Max(0,cx-radius),r=Math.Min(cols,cx+radius);
                int t=Math.Max(0,cy-radius),b=Math.Min(rows,cy+radius);
                var local=SolveTile(paths,seed,x+l*step,y+t*step,Math.Min(xx,x+r*step),Math.Min(yy,y+b*step),
                    gap,step,r-l+2,b-t+2,(cols+2)*(rows+2)/64,token,out effectiveGap,out seedBlocked);
                if(seedBlocked)return null;
                if(local!=null&&local.Rings.All(ring=>ring.All(v=>
                    (l==0||v.X>x+(l+margin)*step)&&(r==cols||v.X<x+(r-margin)*step)&&
                    (t==0||v.Y>y+(t+margin)*step)&&(b==rows||v.Y<y+(b-margin)*step))))return local;
            }
            return SolveTile(paths,seed,x,y,xx,yy,gap,step,cols+2,rows+2,(cols+2)*(rows+2)/64,token,out effectiveGap,out seedBlocked);
        }
        static Region SolveTile(IReadOnlyList<InkPath> paths,V2 seed,double x,double y,double xx,double yy,double gap,
            double step,int width,int height,int pocketLimit,CancellationToken token,out double effectiveGap,out bool seedBlocked)
        {
            effectiveGap=gap;seedBlocked=false;
            var raw=new byte[width*height];
            Action<V2,V2,double,double> segment=(a,b,ra,rb)=>
            {
                double reach=Math.Max(step,Math.Max(ra,rb));
                if(Math.Max(a.X,b.X)<x-reach||Math.Min(a.X,b.X)>xx+reach||
                    Math.Max(a.Y,b.Y)<y-reach||Math.Min(a.Y,b.Y)>yy+reach)return;
                a=new V2((a.X-x)/step+1,(a.Y-y)/step+1);b=new V2((b.X-x)/step+1,(b.Y-y)/step+1);
                double r=Math.Max(.75,Math.Max(ra,rb)/step),dx=b.X-a.X,dy=b.Y-a.Y,length=dx*dx+dy*dy;
                int firstY=Math.Max(1,(int)Math.Floor(Math.Min(a.Y,b.Y)-r)),lastY=Math.Min(height-2,(int)Math.Ceiling(Math.Max(a.Y,b.Y)+r));
                for(int row=firstY;row<=lastY;row++)
                {
                    token.ThrowIfCancellationRequested();
                    double t=dy==0?0:Math.Max(0,Math.Min(1,(row+.5-a.Y)/dy)),center=a.X+dx*t;
                    double span=r+(Math.Abs(dy)>1e-9?Math.Abs(dx/dy)*r:Math.Abs(dx));
                    int firstX=Math.Max(1,(int)Math.Floor(Math.Max(Math.Min(a.X,b.X)-r,center-span)));
                    int lastX=Math.Min(width-2,(int)Math.Ceiling(Math.Min(Math.Max(a.X,b.X)+r,center+span)));
                    for(int col=firstX;col<=lastX;col++)
                    {
                        double along=length>1e-20?Math.Max(0,Math.Min(1,((col+.5-a.X)*dx+(row+.5-a.Y)*dy)/length)):0;
                        double radius=Math.Max(.75,(ra+(rb-ra)*along)/step),px=col+.5-a.X-dx*along,py=row+.5-a.Y-dy*along;
                        if(px*px+py*py<=radius*radius)raw[row*width+col]=1;
                    }
                }
            };
            foreach(var path in paths)
            {
                token.ThrowIfCancellationRequested();
                if(path.Points==null||path.Radii==null||path.Points.Length!=path.Radii.Length||path.Radii.Any(r=>r<0||double.IsNaN(r)||double.IsInfinity(r)))throw new ArgumentException("Invalid stroke geometry");
                if(path.Points.Select(path.World).Concat(path.GroupBoundary?.SelectMany(r=>r)??Enumerable.Empty<V2>()).Any(p=>double.IsNaN(p.X+p.Y)||double.IsInfinity(p.X+p.Y)||Math.Abs(p.X)>100000||Math.Abs(p.Y)>100000))throw new ArgumentException("Invalid stroke point");
                if(path.GroupBoundary!=null)
                {
                    var contours=new Paths64(path.GroupBoundary.Select(r=>{var p=VectorGeometry.Encode(r);if(!Clipper.IsPositive(p))p.Reverse();return p;}));
                    foreach(var ring in Clipper.Union(contours,FillRule.NonZero))
                    {var points=VectorGeometry.Decode(ring);for(int i=0;i<points.Length;i++)segment(points[i],points[(i+1)%points.Length],0,0);}
                    continue;
                }
                for(int i=0;i<path.Points.Length;i++)
                {
                    int next=i+1;if(next==path.Points.Length){if(!path.Closed&&path.Points.Length>1)break;next=0;}
                    segment(path.World(path.Points[i]),path.World(path.Points[next]),path.Radii[i]*path.RadiusScale,path.Radii[next]*path.RadiusScale);
                }
            }
            int sx=Math.Min(width-2,Math.Max(1,(int)((seed.X-x)/step)+1)),sy=Math.Min(height-2,Math.Max(1,(int)((seed.Y-y)/step)+1)),at=sy*width+sx;
            if(raw[at]!=0){seedBlocked=true;return null;}
            // A rolling disk can slip through a missing right-angle corner
            // even when the endpoint is within tolerance. Link forward-facing
            // free ends as the vector solver does, at actual stroke width.
            if(gap>=step&&paths.Any(p=>!p.Closed&&p.Points.Length>=2))
            {
                foreach(var bridge in FillMap.Links(paths,gap,token))
                    segment(bridge.Points[0],bridge.Points[1],bridge.Radii[0],bridge.Radii[1]);
                if(raw[at]!=0){seedBlocked=true;return null;}
            }
            bool pocket=gap>=step&&paths.All(p=>p.Closed||p.GroupBoundary!=null)&&SmallPocket(raw,at,width,height,pocketLimit,token);
            if(pocket)effectiveGap=0;
            var work=Close(raw,width,height,effectiveGap/step/2,at,step,token,out effectiveGap);
            if(work[at]!=0){effectiveGap=0;work=(byte[])raw.Clone();}
            // Four-connected scanline flood. A stack holds spans, not every
            // pixel of a large background region.
            var pending=new Stack<int>();pending.Push(at);
            int first=height,lastRow=0,firstCol=width,lastCol=0;
            while(pending.Count>0)
            {
                token.ThrowIfCancellationRequested();int p=pending.Pop();if(work[p]!=0)continue;
                int row=p/width,col=p%width,left=col,right=col;
                while(left>1&&work[row*width+left-1]==0)left--;
                while(right<width-2&&work[row*width+right+1]==0)right++;
                for(int c=left;c<=right;c++)work[row*width+c]=2;
                first=Math.Min(first,row);lastRow=Math.Max(lastRow,row);
                firstCol=Math.Min(firstCol,left);lastCol=Math.Max(lastCol,right);
                for(int adjacent=row-1;adjacent<=row+1;adjacent+=2)
                {
                    if(adjacent<1||adjacent>height-2)continue;bool span=false;
                    for(int c=left;c<=right;c++){bool open=work[adjacent*width+c]==0;if(open&&!span)pending.Push(adjacent*width+c);span=open;}
                }
            }
            if(effectiveGap>=step)
            {
                RestoreTips(raw,work,width,height,token);
                first=firstCol=1;lastRow=height-2;lastCol=width-2;
            }
            var visited=new byte[work.Length];var rings=new List<V2[]>();
            Func<int,int,bool> filled=(c,r)=>c>=1&&c<=width-2&&r>=1&&r<=height-2&&work[r*width+c]==2;
            Func<int,int,int,bool> edge=(c,r,d)=>filled(c,r)&&!filled(c+(d==1?1:d==3?-1:0),r+(d==2?1:d==0?-1:0));
            int[] turns={1,0,3,2};
            for(int row=first;row<=lastRow;row++)
            {
                token.ThrowIfCancellationRequested();
                for(int col=firstCol;col<=lastCol;col++)
                {
                    int cell=row*width+col;
                    if(work[cell]!=2||work[cell-1]==2&&work[cell+1]==2&&work[cell-width]==2&&work[cell+width]==2)continue;
                    for(int side=0;side<4;side++)
                {
                    if(!edge(col,row,side)||(visited[row*width+col]&(1<<side))!=0)continue;
                    int c=col,r=row,d=side;var ring=new List<V2>();int last=-1;
                    do
                    {
                        visited[r*width+c]|=(byte)(1<<d);
                        int vx=c+(d==1||d==2?1:0),vy=r+(d>=2?1:0);
                        if(d!=last)ring.Add(new V2(Math.Min(xx,Math.Max(x,x+(vx-1)*step)),Math.Min(yy,Math.Max(y,y+(vy-1)*step))));
                        last=d;vx+=d==0?1:d==2?-1:0;vy+=d==1?1:d==3?-1:0;
                        bool found=false;
                        foreach(int turn in turns)
                        {
                            int next=(d+turn)%4,nc=vx-(next==1||next==2?1:0),nr=vy-(next>=2?1:0);
                            if(edge(nc,nr,next)){c=nc;r=nr;d=next;found=true;break;}
                        }
                        if(!found)throw new InvalidOperationException("Fill contour is open");
                    }while(c!=col||r!=row||d!=side);
                    if(ring.Count>=3)rings.Add(VectorGeometry.Decode(Clipper.SimplifyPath(VectorGeometry.Encode(ring),step*.35*VectorGeometry.Scale)));
                }
            }
            }
            return rings.Count==0?null:new Region{Rings=rings.ToArray()};
        }
        static bool SmallPocket(byte[] raw,int at,int width,int height,int limit,CancellationToken token)
        {
            // Probe at most 1/64 of the canvas. Never bypass repair for an
            // open background or for an unclosed freehand stroke.
            var cells=new List<int>{at};raw[at]=2;
            try
            {
                for(int j=0;j<cells.Count;j++)
                {
                    token.ThrowIfCancellationRequested();
                    int i=cells[j],c=i%width;
                    if(c<=1||c>=width-2||i<2*width||i>=width*(height-2)||cells.Count>limit)return false;
                    Add(i-1);Add(i+1);Add(i-width);Add(i+width);
                }
                return true;
            }
            finally{foreach(int i in cells)raw[i]=0;}
            void Add(int i){if(raw[i]==0){raw[i]=2;cells.Add(i);}}
        }
        // Closing is a connectivity test. Grow back into the original white
        // pixels from both sides at once. A blind alley belongs to its only
        // entrance, a repaired gap is split between its two neighbours.
        static void RestoreTips(byte[] raw,byte[] work,int width,int height,CancellationToken token)
        {
            var fronts=new Queue<int>();
            for(int row=1;row<height-1;row++)
            {
                token.ThrowIfCancellationRequested();
                for(int i=row*width+1,end=i+width-2;i<end;i++)
                {
                    if(work[i]!=1||raw[i]!=0)continue;
                    // Mark the next wave without letting it seed this pass.
                    bool outside=i%width>1&&work[i-1]==0||i%width<width-2&&work[i+1]==0||
                        row>1&&work[i-width]==0||row<height-2&&work[i+width]==0;
                    if(outside)work[i]=3;
                    else if(work[i-1]==2||work[i+1]==2||work[i-width]==2||work[i+width]==2)work[i]=4;
                    else continue;
                    fronts.Enqueue(i);
                }
            }
            while(fronts.Count!=0)
            {
                token.ThrowIfCancellationRequested();
                int i=fronts.Dequeue();
                byte owner=work[i];
                work[i]=(byte)(owner==4?2:0);
                Spread(i-1,owner);Spread(i+1,owner);Spread(i-width,owner);Spread(i+width,owner);
            }
            void Spread(int i,byte owner)
            {
                if(work[i]!=1||raw[i]!=0)return;
                work[i]=owner;fronts.Enqueue(i);
            }
        }
        static byte[] Close(byte[] raw,int width,int height,double radius,int at,double step,CancellationToken token,out double effectiveGap)
        {
            effectiveGap=radius*2*step;
            if(radius<.5)return (byte[])raw.Clone();
            var distances=Distances(raw,width,height,1,token);
            var expanded=new byte[raw.Length];
            ushort[] inverse=null;
            for(int attempt=0;attempt<2;attempt++)
            {
                int limit=(int)Math.Min(59999,Math.Round(radius*3));
                for(int i=0;i<raw.Length;i++)expanded[i]=(byte)(distances[i]<=limit?1:0);
                inverse=Distances(expanded,width,height,0,token,inverse);
                if(inverse[at]<=limit||attempt==1)
                {
                    for(int row=1;row<height-1;row++)
                        for(int i=row*width+1,end=i+width-2;i<end;i++)
                            expanded[i]=(byte)(raw[i]!=0||inverse[i]>limit?1:0);
                    break;
                }
                radius=Math.Min(radius*.5,Math.Max(0,distances[at]/3d-.75)*.9);
                effectiveGap=2*radius*step;
                if(radius<.5)return (byte[])raw.Clone();
            }
            for(int i=0;i<width;i++)expanded[i]=expanded[expanded.Length-1-i]=0;
            for(int i=0;i<expanded.Length;i+=width)expanded[i]=expanded[i+width-1]=0;
            return expanded;
        }
        static ushort[] Distances(byte[] mask,int width,int height,byte target,CancellationToken token,ushort[] reuse=null)
        {
            // Integer octile distances (3 axial, 4 diagonal) bound memory and
            // runtime independently of the requested closing radius.
            var d=reuse??new ushort[mask.Length];for(int i=0;i<d.Length;i++)d[i]=(ushort)(mask[i]==target?0:60000);
            for(int row=1;row<height-1;row++)
            {
                token.ThrowIfCancellationRequested();for(int col=1;col<width-1;col++)
                {int i=row*width+col;d[i]=(ushort)Math.Min(d[i],Math.Min(d[i-1]+3,Math.Min(d[i-width]+3,Math.Min(d[i-width-1]+4,d[i-width+1]+4))));}
            }
            for(int row=height-2;row>=1;row--)
            {
                token.ThrowIfCancellationRequested();for(int col=width-2;col>=1;col--)
                {int i=row*width+col;d[i]=(ushort)Math.Min(d[i],Math.Min(d[i+1]+3,Math.Min(d[i+width]+3,Math.Min(d[i+width-1]+4,d[i+width+1]+4))));}
            }
            return d;
        }
    }
}
