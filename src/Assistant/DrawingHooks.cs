using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Shapes;
using Huixing.Kernel;
namespace Huixing.Artist
{
    internal static class DrawingHooks
    {
        static DrawableLine tracked;static Vector2 first;static bool straight,hasPoint,pressureStroke;static float radius;
        static readonly Queue<Sample> highRate=new Queue<Sample>();
        static Polyline projectedPolyline;static Vector3[] projectedPath;
        const int MaximumPressurePoints=100000;
        static bool mouseStroke,penStroke;
        static int mouseAccepted;
        static readonly BrushDynamics dynamics=new BrushDynamics();
        static bool classic,manual;
        // Keep the boost with its vertex. Recomputing the tapered tip must
        // not flatten earlier right-button samples when the button goes up.
        static readonly List<float> boosts=new List<float>();
        static float boost;
        internal static string LastMousePressure {get;private set;}="";
        static float Width(double normal,float squeeze)
        {
            // Manual ink ramps from the configured minimum. Automatic ink
            // can already reach full width, so give a squeeze real headroom.
            return (float)(normal+(1.6-normal)*squeeze);
        }
        internal static void PressTip()
        {
            if(!MousePreview||tracked==null||!rightOwned||Mouse.current==null||
                !Mouse.current.rightButton.isPressed||!Application.isFocused)return;
            var poly=tracked.PolylineRenderer;
            if(poly.points.Count==0||poly.points.Count!=mouseAccepted||boost>=.99f)return;
            // A stationary click may never pass the game's distance gate.
            boost=1;
            boosts[mouseAccepted-1]=1;
            poly.SetPointThickness(mouseAccepted-1,currentPressure=1.6f);
        }
        static readonly MousePressure mousePressure=new MousePressure();
        static float currentPressure=1;
        internal static float CurrentPressure=>currentPressure;
        internal static Settings S=>ArtistPlugin.Instance.Settings;
        internal static bool Active=>ArtistPlugin.Instance!=null&&ArtistPlugin.Instance.Compatible&&!ArtistPlugin.Instance.AdapterBusy&&!(ArtistPlugin.Instance.Captures?.Replaying??false)&&!ArtistPlugin.Instance.Work.BlocksDrawing&&
            !(GameAccess.Module is ComicDrawModule&&GameAccess.ComicTextTool(GameAccess.Module));
        internal static bool PressurePreview=>pressureStroke;
        internal static bool MousePreview=>mouseStroke&&pressureStroke;
        // A right-button chord belongs to the brush until the right button
        // itself is released, even when left goes up first outside the canvas.
        static bool rightOwned;
        static int releasedFrame=-1;
        internal static bool PressureButton(DrawModule module,bool starting=false)
        {
            var mouse=Mouse.current;
            if(mouse==null||!Application.isFocused){rightOwned=false;releasedFrame=-1;return false;}
            var button=mouse.rightButton;
            if(!button.isPressed)
            {
                if(rightOwned&&button.wasReleasedThisFrame)releasedFrame=Time.frameCount;
                rightOwned=false;return button.wasReleasedThisFrame&&releasedFrame==Time.frameCount;
            }
            if(rightOwned&&!button.wasPressedThisFrame)return true;
            rightOwned=false;
            var owner=ArtistPlugin.Instance;
            if(module!=null&&module.ActiveDrawTool==DrawModule.DrawTool.Brush&&owner.Recording==null&&
                !GamePause.Paused&&!GameAccess.Typing&&
                (MousePreview&&tracked!=null&&ReferenceEquals(GameAccess.LiveLine.GetValue(module),tracked)||
                 starting&&S.MousePressure&&!GameAccess.UsingPen&&
                 mouse.leftButton.isPressed&&!owner.OverUi&&owner.MouseOverCanvas(GameAccess.Pointer)))
                rightOwned=true;
            return rightOwned;
        }
        internal static void Reset(){tracked=null;highRate.Clear();hasPoint=pressureStroke=straight=mouseStroke=penStroke=false;mouseAccepted=0;boost=0;boosts.Clear();currentPressure=1;mousePressure.Reset();projectedPolyline=null;projectedPath=null;StrokeSmoothing.Reset();}
        internal static void Begin(DrawModule m)
        {
            Reset();if(!Active||!GameAccess.Ready)return;tracked=(DrawableLine)GameAccess.LiveLine.GetValue(m);
            if(tracked==null)return;
            if(m.GetWorldCoordsIfOverDrawSurface(out var start)){first=start;hasPoint=true;}
            radius=tracked.PolylineRenderer.Thickness/2;
            UpdateStraight();
            StrokeSmoothing.Begin(m,tracked,straight);
            pressureStroke=penStroke=S.Pressure&&MenuGameSettings_D.UsePenPressure.Value&&Pen.current!=null&&GameAccess.UsingPen&&!straight;
            mouseStroke=S.MousePressure&&!GameAccess.UsingPen&&!straight;
            classic=S.MousePressureMode=="经典";manual=S.MousePressureMode=="按键加压";
            if(mouseStroke&&!classic)dynamics.Begin(Math.Max(m.DrawSurface.Width,m.DrawSurface.Heigth),radius,S.MousePressureMin,S.MousePressureGamma,manual);
            pressureStroke|=mouseStroke;
            if(pressureStroke||straight){var component=tracked.GetComponent<LinePressure>();if(component!=null)component.enabled=false;}
            if(penStroke&&hasPoint)AppendPen(m,first,Pen.current.pressure.ReadValue());
        }
        static void UpdateStraight()
        {
            var owner=ArtistPlugin.Instance;
            // Window KeyDown can arrive after CreateNewLine/Begin. Check the
            // held binding while drawing as well, retaining the original anchor.
            // Once activated, keep this stroke straight through the native tail
            // even if Shift is released before the pointer is released.
            if(straight||!S.StraightLine||!Application.isFocused||owner.Recording!=null||GameAccess.Typing||owner.OverUi||GamePause.Paused||
                !GameAccess.KeyHeld(S.Keys["straight"])||!owner.ShortcutAllowed("straight"))return;
            straight=true;penStroke=pressureStroke=mouseStroke=false;highRate.Clear();StrokeSmoothing.Reset();
            var component=tracked.GetComponent<LinePressure>();if(component!=null)component.enabled=false;
            // FinishLine(false) need not append a final point. Collapse an
            // already started freehand stroke immediately in that case too.
            if(hasPoint)ProjectStraight();
        }
        static void ProjectStraight()
        {
            var poly=tracked?.PolylineRenderer;if(poly==null||poly.points==null)return;
            int count=poly.points.Count;if(count<2)return;
            // Native freehand input can update the newest sample without
            // changing the point count while the pointer is pulled back and
            // forth. A count-only cache leaves that moved tail on the old
            // curve and makes the active preview appear broken. Compare the
            // complete native path before deciding that no reprojection is
            // needed; identical callbacks still avoid a full path rewrite.
            if(ReferenceEquals(projectedPolyline,poly)&&PathEquals(projectedPath,poly.points))return;
            var start=new Vector2(first.x,first.y);var end=(Vector2)poly.points[count-1].point;
            float dx=end.x-start.x,dy=end.y-start.y,lengthSquared=dx*dx+dy*dy;
            for(int i=1;i<count-1;i++)
            {
                var point=(Vector2)poly.points[i].point;float t=lengthSquared<=1e-12f?0:((point.x-start.x)*dx+(point.y-start.y)*dy)/lengthSquared;
                t=Mathf.Clamp01(t);poly.SetPointPosition(i,new Vector3(start.x+dx*t,start.y+dy*t,poly.points[i].point.z));
            }
            poly.SetPointPosition(0,new Vector3(start.x,start.y,poly.points[0].point.z));
            poly.SetPointPosition(count-1,new Vector3(end.x,end.y,poly.points[count-1].point.z));
            projectedPath=ProjectedPath(count);
            projectedPolyline=poly;
        }
        static Vector3[] ProjectedPath(int count)
        {
            var path=new Vector3[count];var poly=tracked.PolylineRenderer;
            for(int i=0;i<count;i++)path[i]=poly.points[i].point;
            return path;
        }
        static bool PathEquals(Vector3[] cached,List<Shapes.PolylinePoint> points)
        {
            if(cached==null||points==null||cached.Length!=points.Count)return false;
            for(int i=0;i<cached.Length;i++)
            {
                var a=cached[i];var b=points[i].point;
                if(a.x!=b.x||a.y!=b.y||a.z!=b.z)return false;
            }
            return true;
        }
        // Tablet events, regular samples and release all use the same
        // corrected preview. Rejected or zero-pressure events never create
        // a second, invisible release path.
        static void AppendPen(DrawModule m,Vector2 point,float value)
        {
            var poly=tracked.PolylineRenderer;
            if(poly.points.Count>=MaximumPressurePoints||float.IsNaN(value)||float.IsInfinity(value))return;
            if(poly.points.Count>0)
            {
                var last=poly.points[poly.points.Count-1].point;
                double dx=point.x-last.x,dy=point.y-last.y;
                double spacing=Math.Max(m.DrawSurface.Width,m.DrawSurface.Heigth)*(S.HighRatePen?.00016:.00045);
                if(dx*dx+dy*dy<spacing*spacing||value<=.01f)return;
            }
            currentPressure=Math.Max(.01f,Math.Min(1,value));
            poly.AddPoint(point);
            StrokeSmoothing.Added(m);
        }
        static void DrainPressure()
        {
            var m=GameAccess.Module;
            while(highRate.Count>0)
            {
                var sample=highRate.Dequeue();
                var screen=new Vector2((float)sample.X,(float)sample.Y);
                if(!penStroke||m?.DrawSurface==null||!m.DrawSurface.ContainsPoint(screen,Camera.main))continue;
                AppendPen(m,ArtistPlugin.Instance.View.ToWorld(screen),(float)sample.Pressure);
            }
        }
        internal static bool Point(DrawModule m,ref Vector2 p)
        {
            if(!Active||tracked==null||(DrawableLine)GameAccess.LiveLine.GetValue(m)!=tracked)return true;
            if(!hasPoint){first=p;hasPoint=true;}
            UpdateStraight();
            if(straight)return true;
            if(penStroke)
            {
                DrainPressure();
                AppendPen(m,p,Pen.current?.pressure.ReadValue()??currentPressure);
                return false;
            }
            return true;
        }
        internal static void PointAdded(DrawModule m)
        {
            if(!Active||tracked==null||(DrawableLine)GameAccess.LiveLine.GetValue(m)!=tracked)return;
            UpdateStraight();
            if(straight)ProjectStraight();
            else if(mouseStroke)
            {
                // Only accepted native vertices own width samples. Rejected
                // distance-check callbacks cannot invent a second final path.
                var poly=tracked.PolylineRenderer;
                bool pressed=PressureButton(m)&&Mouse.current.rightButton.isPressed;
                if(mouseAccepted==poly.points.Count){if(pressed)PressTip();return;}
                if(mouseAccepted>poly.points.Count)
                {
                    mouseAccepted=0;boost=0;boosts.Clear();mousePressure.Reset();
                    dynamics.Begin(Math.Max(m.DrawSurface.Width,m.DrawSurface.Heigth),radius,S.MousePressureMin,S.MousePressureGamma,manual);
                }
                for(int i=mouseAccepted;i<poly.points.Count;i++)
                {
                    boost=pressed?Math.Min(1f,boost+.75f):boost*.43f;
                    if(boost<.005f)boost=0;
                    boosts.Add(boost);
                }
                if(!classic)
                {
                    int from=manual?mouseAccepted:dynamics.FirstChanged;
                    for(int i=mouseAccepted;i<poly.points.Count;i++)
                    {
                        var at=poly.points[i].point;
                        dynamics.Append(new V2(at.x,at.y),pressed,S.MousePressureNibAngle,S.MousePressureDirectionResponse);
                    }
                    // Only the moving tip changes. Already-drawn body and
                    // every accepted position stay untouched.
                    for(int i=from;i<poly.points.Count;i++)
                        poly.SetPointThickness(i,currentPressure=Width(dynamics.Thickness(i),boosts[i]));
                    mouseAccepted=poly.points.Count;
                    return;
                }
                for(int i=mouseAccepted;i<poly.points.Count;i++)
                {
                    var point=poly.points[i].point;
                    currentPressure=(float)mousePressure.Add(new V2(point.x,point.y),Time.realtimeSinceStartup,
                        Math.Max(m.DrawSurface.Width,m.DrawSurface.Heigth),S.MousePressureSensitivity,S.MousePressureMin,S.MousePressureNatural,S.MousePressureNibAngle,S.MousePressureDirectionResponse);
                    poly.SetPointThickness(i,currentPressure=Width(Math.Max(S.MousePressureMin,Math.Pow(Math.Max(0,currentPressure),S.MousePressureGamma)),boosts[i]));
                }
                mouseAccepted=poly.points.Count;
            }
        }
        internal static void PenEvent(InputEventPtr input,InputDevice device)
        {
            var pen=device as Pen;if(!Active||!penStroke||pen==null||pen!=Pen.current||!S.Pressure||!MenuGameSettings_D.UsePenPressure.Value||!S.HighRatePen||!pressureStroke||mouseStroke||tracked==null||straight)return;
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
            UpdateStraight();
            // Project the existing samples before a finish without an appended
            // point. The AddPoint postfix handles the native finishing point.
            if(straight)ProjectStraight();
            if(pressureStroke)DrainPressure();
            if((mouseStroke||penStroke)&&!straight)return FinishVisible(m,line,addFinishingPoint);
            return true;
        }
        static bool FinishVisible(DrawModule m,DrawableLine line,bool addFinishingPoint)
        {
            var visible=line.PolylineRenderer.points;
            if(visible.Count>MaximumPressurePoints){ArtistPlugin.Instance.Notice("压感笔画过长，保留原生路径");return true;}
            if((mouseStroke?S.MousePressureIgnoreDots:S.IgnoreDots)&&(visible.Count<2||visible.All(p=>Math.Abs(p.point.x-visible[0].point.x)+Math.Abs(p.point.y-visible[0].point.y)<1e-7)))
            {GameAccess.Owned(m).Remove(line);GameAccess.LiveLine.SetValue(m,null);UnityEngine.Object.Destroy(line.gameObject);Reset();return false;}
            // Freeze exactly the positions and widths rendered before release.
            // No path filter, resampling, retrospective taper or corner miter.
            var samples=visible.Select(p=>new Sample(p.point.x,p.point.y,p.thickness)).ToList();
            if(samples.Count==0&&hasPoint)samples.Add(new Sample(first.x,first.y,currentPressure));
            if(samples.Count==0)return true;
            if((mouseStroke?S.MousePressureCloseEndGap:S.CloseEndGap)&&addFinishingPoint&&m.GetWorldCoordsIfOverDrawSurface(out var end))
            {
                var last=samples[samples.Count-1];
                double distance=Math.Sqrt((last.X-end.x)*(last.X-end.x)+(last.Y-end.y)*(last.Y-end.y));
                // A released tablet can immediately report an unrelated hover
                // position. Only bridge a nearby sample after contact ended.
                if(distance>1e-8&&(!penStroke||distance<=Math.Max(radius*2,Math.Max(m.DrawSurface.Width,m.DrawSurface.Heigth)*.005)))
                    samples.Add(new Sample(end.x,end.y,last.Pressure));
            }
            // Visible widths already include the pressure curve. Final stroke
            // geometry uses those exact values, and a sharp corner remains a
            // miter instead of being rounded by the fixed preview assumption.
            if(mouseStroke)
            {
                double minimum=double.MaxValue,maximum=0;
                foreach(var sample in samples){minimum=Math.Min(minimum,sample.Pressure);maximum=Math.Max(maximum,sample.Pressure);}
                LastMousePressure="上次鼠标笔画 · "+(maximum>1?"已识别右键":"未加压")+
                    " · 粗细 "+Math.Round(minimum*100)+"%–"+Math.Round(maximum*100)+"%";
            }
            if(!ArtistPlugin.Instance.Work.Pressure(m,line,samples,radius,1,mouseStroke?S.MousePressureMin:S.PressureMin,true,
                mouseStroke?S.MousePressureRoundStart:S.RoundStart,
                mouseStroke?S.MousePressureRoundEnd:S.RoundEnd,
                mouseStroke?S.MousePressureSharpCorners:S.SharpCorners))return true;
            Reset();return false;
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
