using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Shapes;
namespace Huixing.Artist
{
    internal static class DrawingHooks
    {
        static DrawableLine tracked;static Vector2 previous,first;static bool straight,hasPoint,pressureStroke;static float radius;
        static readonly List<Sample> pressure=new List<Sample>();static readonly Queue<Sample> highRate=new Queue<Sample>();
        static readonly List<Vector2> straightPoints=new List<Vector2>{Vector2.zero,Vector2.zero};
        const int MaximumPressurePoints=100000;
        internal static Settings S=>ArtistPlugin.Instance.Settings;
        internal static bool Active=>ArtistPlugin.Instance!=null&&ArtistPlugin.Instance.Compatible&&!ArtistPlugin.Instance.AdapterBusy&&!(ArtistPlugin.Instance.Captures?.Replaying??false)&&!ArtistPlugin.Instance.Work.BlocksDrawing&&!(GameAccess.Module is ComicDrawModule&&GameAccess.ComicTextTool(GameAccess.Module));
        internal static bool PressurePreview=>pressureStroke;
        internal static void Reset(){tracked=null;pressure.Clear();highRate.Clear();hasPoint=pressureStroke=straight=false;StrokeSmoothing.Reset();}
        internal static void Begin(DrawModule m)
        {
            Reset();if(!Active||!GameAccess.Ready)return;tracked=(DrawableLine)GameAccess.LiveLine.GetValue(m);
            straight=S.StraightLine&&GameAccess.KeyHeld(S.Keys["straight"])&&ArtistPlugin.Instance.ShortcutAllowed("straight");
            if(tracked==null)return;
            if(m.GetWorldCoordsIfOverDrawSurface(out var start)){previous=first=start;hasPoint=true;}
            radius=tracked.PolylineRenderer.Thickness/2;
            StrokeSmoothing.Begin(m,tracked,straight);
            pressureStroke=S.Pressure&&MenuGameSettings_D.UsePenPressure.Value&&Pen.current!=null&&GameAccess.UsingPen&&!straight;
            if(pressureStroke||straight){var component=tracked.GetComponent<LinePressure>();if(component!=null)component.enabled=false;}
            if(pressureStroke&&hasPoint)AddPressure(first);
        }
        static void AddPressure(Vector2 p)
        {
            float value=Pen.current?.pressure.ReadValue()??1;if(value<=.01f)value=.01f;
            if(pressure.Count<MaximumPressurePoints)pressure.Add(new Sample(p.x,p.y,value));
        }
        static void DrainPressure()
        {while(highRate.Count>0){var sample=highRate.Dequeue();var screen=new Vector2((float)sample.X,(float)sample.Y);if(pressure.Count>=MaximumPressurePoints||GameAccess.Module?.DrawSurface==null||!GameAccess.Module.DrawSurface.ContainsPoint(screen,Camera.main))continue;var v=ArtistPlugin.Instance.View.ToWorld(screen);pressure.Add(new Sample(v.x,v.y,sample.Pressure));}}
        internal static bool Point(DrawModule m,ref Vector2 p)
        {
            if(!Active||tracked==null||(DrawableLine)GameAccess.LiveLine.GetValue(m)!=tracked)return true;
            if(!hasPoint){previous=first=p;hasPoint=true;}
            if(straight){straightPoints[0]=first;straightPoints[1]=p;tracked.PolylineRenderer.SetPoints(straightPoints);return false;}
            if(pressureStroke)
            {
                DrainPressure();
                AddPressure(p);
            }
            return true;
        }
        internal static void PenEvent(InputEventPtr input,InputDevice device)
        {
            var pen=device as Pen;if(!Active||pen==null||!S.HighRatePen||!pressureStroke||tracked==null||straight)return;
            if(!input.IsA<StateEvent>()&&!input.IsA<DeltaStateEvent>())return;
            Vector2 position;float value;
            if(pen.position.ReadValueFromEvent(input,out position)&&pen.pressure.ReadValueFromEvent(input,out value)&&value>.01f)
            {if(highRate.Count<2048)highRate.Enqueue(new Sample(position.x,position.y,value));}
        }
        internal static bool Finish(DrawModule m,bool addFinishingPoint)
        {
            if(ArtistPlugin.Instance.Work.Fallback)return true;
            if(!Active||tracked==null||(DrawableLine)GameAccess.LiveLine.GetValue(m)!=tracked)return true;
            var line=tracked;
            // The native FinishLine appends one more point. Keep the interception
            // active until its postfix so it cannot bend a straight line at release.
            if(pressureStroke)DrainPressure();
            if(pressureStroke&&S.IgnoreDots&&(pressure.Count<2||pressure.All(p=>Math.Abs(p.X-pressure[0].X)+Math.Abs(p.Y-pressure[0].Y)<1e-7))){GameAccess.Owned(m).Remove(line);GameAccess.LiveLine.SetValue(m,null);UnityEngine.Object.Destroy(line.gameObject);Reset();return false;}
            if(!pressureStroke||pressure.Count==0||straight)return true;
            if(S.CloseEndGap&&addFinishingPoint&&m.GetWorldCoordsIfOverDrawSurface(out var end))
            {var endpoint=new Sample(end.x,end.y,pressure[pressure.Count-1].Pressure);if(pressure.Count>=MaximumPressurePoints)pressure[pressure.Count-1]=endpoint;else pressure.Add(endpoint);}
            if(ArtistPlugin.Instance.Work.Pressure(m,line,pressure,radius)){Reset();return false;}
            var outline=StrokeGeometry.Outline(pressure,radius,S.PressureGamma,S.PressureMin,S.RoundStart,S.RoundEnd,S.SharpCorners);
            if(outline.Count<3)return true;
            // The native shape path owns undo and synchronization; no duplicate
            // completion of the temporary freehand line.
            GameAccess.SubmitShape(outline.Select(p=>new Vector2((float)p.X,(float)p.Y)).ToList(),line.RGBColor);
            GameAccess.Owned(m).Remove(line);GameAccess.LiveLine.SetValue(m,null);UnityEngine.Object.Destroy(line.gameObject);Reset();return false;
        }
        internal static List<LineInformation> Boundary(LayerDrawModule m)
        {
            var visible=new bool[m.TotalLayers];for(int i=0;i<visible.Length;i++)visible[i]=GameAccess.Visible(i);
            var lines=m.GetDrawingAsLineInfo(false,false,false).Where(l=>l.Layer>=0&&l.Layer<visible.Length&&visible[l.Layer]&&(S.VisibleLayerFill||l.Layer==m.SelectedLayer)).ToList();
            if(S.GapTolerance<=0||lines.Count>120000)return lines;
            var endpoints=new List<Sample>(lines.Count*2);var owners=new List<LineInformation>(lines.Count);
            foreach(var line in lines.Where(l=>l.DrawElementType==0&&l.Points!=null&&l.Points.Length>=2))
            {var a=line.Points[0];var b=line.Points[line.Points.Length-1];endpoints.Add(new Sample(a.x,a.y));endpoints.Add(new Sample(b.x,b.y));owners.Add(line);}
            foreach(var pair in StrokeGeometry.CloseGaps(endpoints,S.GapTolerance))
            {var a=endpoints[pair.Item1];var b=endpoints[pair.Item2];var source=owners[pair.Item1/2];lines.Add(new LineInformation{Points=new[]{new SerializableV2((float)a.X,(float)a.Y),new SerializableV2((float)b.X,(float)b.Y)},BrushSize=source.BrushSize,Color=source.Color,DrawElementType=0});}
            return lines;
        }
    }
}
