using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Huixing.ArtistLauncher
{
    internal static class Studio
    {
        internal static readonly Color Paper=Color.FromArgb(250,248,253),Rail=Color.FromArgb(241,236,248),Ink=Color.FromArgb(57,51,70),Muted=Color.FromArgb(117,107,134),Accent=Color.FromArgb(122,98,173),Soft=Color.FromArgb(237,230,247),Line=Color.FromArgb(230,223,237);
        internal static GraphicsPath Round(RectangleF r,float radius)
        {
            var path=new GraphicsPath();float d=Math.Min(radius*2,Math.Min(r.Width,r.Height));
            path.AddArc(r.X,r.Y,d,d,180,90);path.AddArc(r.Right-d,r.Y,d,d,270,90);path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);path.AddArc(r.X,r.Bottom-d,d,d,90,90);path.CloseFigure();return path;
        }
    }
    internal sealed class StarButton:Button
    {
        internal bool Primary;bool hovering,pressed;
        internal StarButton(){FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;Cursor=Cursors.Hand;SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);AccessibleRole=AccessibleRole.PushButton;}
        protected override void OnMouseEnter(EventArgs e){hovering=true;Invalidate();base.OnMouseEnter(e);}
        protected override void OnMouseLeave(EventArgs e){hovering=pressed=false;Invalidate();base.OnMouseLeave(e);}
        protected override void OnMouseDown(MouseEventArgs e){pressed=true;Invalidate();base.OnMouseDown(e);}
        protected override void OnMouseUp(MouseEventArgs e){pressed=false;Invalidate();base.OnMouseUp(e);}
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;float scale=DeviceDpi/96f;
            Color fill=!Enabled?Studio.Line:Primary?Studio.Accent:Studio.Soft;
            if(Enabled&&(hovering||pressed))fill=ControlPaint.Dark(fill,pressed?.12f:.04f);
            using(var shape=Studio.Round(new RectangleF(1,1,Width-2,Height-2),12*scale))using(var brush=new SolidBrush(fill))e.Graphics.FillPath(brush,shape);
            var bounds=ClientRectangle;bounds.Inflate(-(int)(12*scale),0);bounds.X+=Padding.Left;bounds.Width-=Padding.Left;
            var flags=TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix;
            flags|=TextAlign==ContentAlignment.MiddleLeft?TextFormatFlags.Left:TextFormatFlags.HorizontalCenter;
            TextRenderer.DrawText(e.Graphics,Text,Font,bounds,!Enabled?Studio.Muted:Primary?Color.White:Studio.Ink,flags);
            if(Focused&&ShowFocusCues){var focus=ClientRectangle;focus.Inflate(-5,-5);ControlPaint.DrawFocusRectangle(e.Graphics,focus,Primary?Color.White:Studio.Accent,fill);}
        }
    }
    internal sealed class StudioCard:Panel
    {
        internal StudioCard(){BackColor=Color.White;DoubleBuffered=true;}
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent?.BackColor??Studio.Paper);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            using(var shape=Studio.Round(new RectangleF(1,1,Width-2,Height-2),14*DeviceDpi/96f))
            using(var brush=new SolidBrush(Color.White))using(var pen=new Pen(Studio.Line)){e.Graphics.FillPath(brush,shape);e.Graphics.DrawPath(pen,shape);}
        }
    }
    internal sealed class StudioBanner:Control
    {
        readonly Image art;internal string Title,Subtitle;
        internal StudioBanner(Image image){art=image;DoubleBuffered=true;}
        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;float scale=DeviceDpi/96f;
            using(var shape=Studio.Round(new RectangleF(0,0,Width-1,Height-1),16*scale))
            {
                g.SetClip(shape);g.Clear(Studio.Soft);
                if(art!=null){float width=Width,height=width*art.Height/art.Width;g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.DrawImage(art,new RectangleF(0,0,width,height));}
                // Keep text readable over artwork at every supported width.
                using(var wash=new LinearGradientBrush(new Rectangle(0,0,Math.Max(1,Width*2/3),Height),Color.FromArgb(215,250,247,253),Color.FromArgb(0,250,247,253),0f))g.FillRectangle(wash,0,0,Width*2/3,Height);
                g.ResetClip();
            }
            using(var eyebrow=new Font("Microsoft YaHei UI",8))using(var title=new Font("Microsoft YaHei UI",22,FontStyle.Bold))using(var subtitle=new Font("Microsoft YaHei UI",10))
            {
                var flags=TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis;
                TextRenderer.DrawText(g,"H U I X I N G   /   A T E L I E R",eyebrow,new Rectangle((int)(24*scale),(int)(18*scale),(int)(400*scale),(int)(26*scale)),Studio.Accent,flags);
                TextRenderer.DrawText(g,Title,title,new Rectangle((int)(22*scale),(int)(54*scale),(int)(Width*.7),(int)(50*scale)),Studio.Ink,flags);
                TextRenderer.DrawText(g,Subtitle,subtitle,new Rectangle((int)(24*scale),(int)(110*scale),(int)(Width*.65),(int)(30*scale)),Studio.Muted,flags);
            }
        }
    }
}

