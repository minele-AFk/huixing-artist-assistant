using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
namespace Huixing.Artist
{
    internal static class SnapshotThumbnail
    {
        // Background worker receives already-frozen data and ARGB values. All
        // drawing is CPU/GDI; Unity resources are neither read nor created here.
        internal static void Write(string file,Capture capture,Dictionary<int,int> colors)
        {
            const int width=320;double aspect=capture.Lines.Count==0?16d/9:capture.Lines[0].AspectRatio;int height=Math.Max(1,Math.Min(320,(int)Math.Round(width/aspect)));
            using(var bitmap=new Bitmap(width,height))using(var g=Graphics.FromImage(bitmap))
            {
                g.Clear(Color.White);g.SmoothingMode=SmoothingMode.AntiAlias;
                foreach(var line in capture.Lines.Where(l=>capture.Visible.TryGetValue(l.Layer,out bool v)&&v).OrderBy(l=>l.Layer).ThenBy(l=>l.DrawElementType==3?0:1).ThenBy(l=>l.SortingOrder))
                {
                    var points=line.Points.Select(p=>new PointF(p.x*width,(1-p.y)*height)).ToArray();if(points.Length==0)continue;
                    using(var brush=new SolidBrush(Color.FromArgb(colors[line.Color])))
                    {
                        float size=Math.Max(.1f,line.BrushSize*.01f*line.ScaleFactorWidth*width);
                        if(line.DrawElementType==1)g.FillEllipse(brush,points[0].X-size/2,points[0].Y-size/2,size,size);
                        else if(line.DrawElementType>=2&&points.Length>=3)g.FillPolygon(brush,points,FillMode.Winding);
                        else if(points.Length>=2)using(var pen=new Pen(brush,size){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round})g.DrawLines(pen,points);
                    }
                }
                bitmap.Save(file,ImageFormat.Png);
            }
        }
    }
}
