using Huixing.Kernel;
using UnityEngine;
namespace Huixing.Artist
{
    internal static class StrokeSmoothing
    {
        static readonly StrokeFilter filter=new StrokeFilter();static DrawableLine line;static int accepted;static double extent,strength;
        internal static bool PreservePoints(DrawModule m)=>strength>0&&line!=null&&(DrawableLine)GameAccess.LiveLine.GetValue(m)==line;
        internal static void Begin(DrawModule m,DrawableLine source,bool straight)
        {Reset();if(straight)return;line=source;strength=ArtistPlugin.Instance.Settings.Stabilize?ArtistPlugin.Instance.Settings.Smoothing:0;extent=System.Math.Max(m.DrawSurface.MaxX-m.DrawSurface.MinX,m.DrawSurface.MaxY-m.DrawSurface.MinY);}
        internal static void Added(DrawModule m)
        {
            if(line==null||(DrawableLine)GameAccess.LiveLine.GetValue(m)!=line)return;
            var poly=line.PolylineRenderer;int n=poly.points.Count;
            if(n==accepted)return;
            if(n<accepted){filter.Reset();accepted=0;}
            if(strength>0)
            {
                // Keep raw input in the filter, never feed a corrected point
                // back into it. Refit only the short, still-moving tail.
                for(int i=accepted;i<n;i++)
                {
                    var raw=poly.points[i].point;
                    filter.Append(new V2(raw.x,raw.y));
                    for(int j=System.Math.Max(2,filter.Count-7);j<filter.Count-1;j++)
                    {
                        int index=i+1-filter.Count+j;
                        var original=poly.points[index].point;
                        var q=filter.Position(j,strength,extent);
                        float x=(float)q.X,y=(float)q.Y;
                        if(x!=original.x||y!=original.y)
                            poly.SetPointPosition(index,new Vector3(x,y,original.z));
                    }
                }
            }
            accepted=n;
            // Mouse widths are already assigned by DrawingHooks. The
            // positional correction above is shared by both devices.
            if(n>0&&DrawingHooks.PressurePreview&&!DrawingHooks.MousePreview)
            {
                var s=ArtistPlugin.Instance.Settings;
                poly.SetPointThickness(n-1,(float)System.Math.Max(s.PressureMin,System.Math.Pow(System.Math.Max(0,DrawingHooks.CurrentPressure),s.PressureGamma)));
            }
        }
        internal static void Reset(){line=null;accepted=0;filter.Reset();}
    }
}
