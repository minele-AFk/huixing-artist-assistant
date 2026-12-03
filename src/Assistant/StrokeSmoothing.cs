using Huixing.Kernel;
using UnityEngine;
namespace Huixing.Artist
{
    internal static class StrokeSmoothing
    {
        static readonly StrokeFilter filter=new StrokeFilter();static DrawableLine line;static int accepted;static double extent,strength;
        internal static void Begin(DrawModule m,DrawableLine source,bool straight)
        {Reset();if(straight)return;line=source;strength=ArtistPlugin.Instance.Settings.Stabilize?ArtistPlugin.Instance.Settings.Smoothing:0;extent=System.Math.Max(m.DrawSurface.MaxX-m.DrawSurface.MinX,m.DrawSurface.MaxY-m.DrawSurface.MinY);}
        internal static void Added(DrawModule m)
        {
            if(line==null||(DrawableLine)GameAccess.LiveLine.GetValue(m)!=line)return;var poly=line.PolylineRenderer;int n=poly.points.Count;if(n==accepted)return;
            if(n!=accepted+1){Reset();return;}var p=poly.points[n-1].point;filter.Append(new V2(p.x,p.y));
            for(int i=System.Math.Max(2,filter.Count-17);i<filter.Count-1;i++)
            {var q=filter.Position(i,strength,extent);int index=n-filter.Count+i;var original=poly.points[index].point;poly.SetPointPosition(index,new Vector3((float)q.X,(float)q.Y,original.z));}
            accepted=n;
            if(DrawingHooks.PressurePreview)
            {var s=ArtistPlugin.Instance.Settings;double pressure=UnityEngine.InputSystem.Pen.current?.pressure.ReadValue()??1;poly.SetPointThickness(n-1,(float)System.Math.Max(s.PressureMin,System.Math.Pow(System.Math.Max(0,pressure),s.PressureGamma)));}
        }
        internal static void Reset(){line=null;accepted=0;filter.Reset();}
    }
}
