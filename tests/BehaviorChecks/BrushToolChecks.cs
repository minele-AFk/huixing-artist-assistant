using System;
using System.Linq;
using Huixing.Artist;
using Huixing.Kernel;
using UnityEngine;
using UnityEngine.InputSystem;
partial class Program
{
 static void VerifyNewBrushTools()
 {
    var saved=ArtistPlugin.Instance;var old=GameAccess.Module;
    ArtistPlugin.Instance=new ArtistPlugin();
    try
    {
        var m=new SketchbookDrawModule();GameAccess.Module=m;
        P.Settings=new Settings{MousePressure=true};
        var line=Begin(m);
        for(int i=0;i<=100;i++)
        {
            Time.realtimeSinceStartup+=i%2==0?.002f:.05f;
            AddPoint(m,line,new Vector2(10+i*.1f,20));
        }
        var points=line.PolylineRenderer.points;
        Check(points.First().thickness<.21&&points.Last().thickness<.21&&points[50].thickness>.60,"auto tapers both ends on a straight line with irregular sample timing");
        var widths=points.Select(p=>p.thickness).ToArray();
        Check(!DrawingHooks.Finish(m,false)&&widths.SequenceEqual(points.Select(p=>p.thickness)),"auto never changes the final visible widths on release");
        DrainGeometry();
        Check(m.Owned.Any(e=>e.Info!=null)&&m.UndoSystem.Events.Count==1,"auto publishes native ink with one undo");
        P.Settings.MousePressureMode="按键加压";
        var mouse=Mouse.current;
        m.ActiveDrawTool=DrawModule.DrawTool.Brush;
        line=Begin(m);
        mouse.leftButton.isPressed=true;
        int picks=PickerShim.Picks;
        for(int i=0;i<90;i++)
        {
            Time.frameCount++;
            mouse.rightButton.isPressed=i>=10&&i<50;
            mouse.rightButton.wasPressedThisFrame=i==10;
            mouse.rightButton.wasReleasedThisFrame=i==50;
            if(i==10||i==50)P.TestPickerTick();
            AddPoint(m,line,new Vector2(10+i*.1f,20));
        }
        points=line.PolylineRenderer.points;
        Check(points[5].thickness<.2&&points[40].thickness>.9&&points[88].thickness<.24,"manual mode follows right mouse press and release without timing dependency");
        Check(PickerShim.Picks==picks&&points[12].thickness>.7,"short pressure chord registers and never samples a colour");
        mouse.rightButton.isPressed=true;Time.frameCount++;P.TestPickerTick();
        mouse.leftButton.isPressed=false;
        Check(!DrawingHooks.Finish(m,false),"manual mode commits");
        DrainGeometry();P.TestPickerTick();
        Check(PickerShim.Picks==picks,"held right after left release does not activate picker");
        DrawModule.Direct=false;Time.frameCount++;mouse.rightButton.isPressed=false;mouse.rightButton.wasReleasedThisFrame=true;
        P.TestPickerTick();Check(!P.Menu,"releasing pressure outside the canvas does not open the menu");
        mouse.rightButton.wasReleasedThisFrame=false;DrawModule.Direct=true;Time.frameCount++;
        mouse.rightButton.wasPressedThisFrame=mouse.rightButton.isPressed=true;P.TestPickerTick();
        Check(PickerShim.Picks>picks,"independent right click still picks colour");
        mouse.rightButton.wasPressedThisFrame=mouse.rightButton.isPressed=false;Time.frameCount++;P.TestPickerTick();
        foreach(string mode in new[]{"自动笔锋","按键加压","经典"})
        {
            P.Settings.MousePressureMode=mode;P.Settings.Stabilize=true;P.Settings.Smoothing=.1f;
            P.Settings.MousePressureMin=.145625f;
            m=new SketchbookDrawModule();GameAccess.Module=m;m.ActiveDrawTool=DrawModule.DrawTool.Brush;
            line=Begin(m);mouse.leftButton.isPressed=true;
            for(int i=0;i<96;i++)
            {
                Time.frameCount++;Time.realtimeSinceStartup+=.016f;
                mouse.rightButton.isPressed=i>=32&&i<64;
                mouse.rightButton.wasPressedThisFrame=i==32;
                mouse.rightButton.wasReleasedThisFrame=i==64;
                if(i==32)
                {
                    P.TestPickerTick();
                    DrawingHooks.PointAdded(m);
                    Check(line.PolylineRenderer.points.Last().thickness>1.45f,mode+" stationary pressure updates visible tip");
                }
                AddPoint(m,line,new Vector2(10+i*.1f,20));
            }
            points=line.PolylineRenderer.points;
            Check(points[48].thickness>1.5f&&points[16].thickness<=1&&points[80].thickness<=1,mode+" right squeeze and release in preview");
            mouse.leftButton.isPressed=false;
            Check(!DrawingHooks.Finish(m,false),mode+" pressure committed");
            Check(DrawingHooks.LastMousePressure.Contains("已识别右键")&&DrawingHooks.LastMousePressure.Contains("160%"),mode+" pressure feedback includes actual peak");
            DrainGeometry();
            var radius=line.PolylineRenderer.Thickness*.5f;
            var final=m.Owned.Where(e=>e.Info!=null).Select(e=>e.GetRawPoints()).ToArray();
            float WidthAt(float center)
            {
                float span=0;
                foreach(var ring in final)
                for(int j=0;j<ring.Length;j++)
                {
                    var a=ring[j];var b=ring[(j+1)%ring.Length];
                    if((a.x<center)==(b.x<center))continue;
                    span=Math.Max(span,Math.Abs(a.y+(b.y-a.y)*(center-a.x)/(b.x-a.x)-20));
                }
                return span;
            }
            Check(WidthAt(14.8f)>radius*1.45&&WidthAt(11.6f)<=radius*1.01&&WidthAt(18f)<=radius*1.01,mode+" native output retains added pressure");
        }
        foreach(bool tablet in new[]{true,false})
        {
            P.Settings.Pressure=true;P.Settings.Stabilize=true;P.Settings.Smoothing=.75f;
            P.Settings.PressureGamma=1.8f;P.Settings.HighRatePen=tablet;
            m.Pointer=new Vector2(10,20);
            line=Begin(m,false,tablet);
            for(int i=1;i<=80;i++)
            {
                if(tablet)Pen.current.pressure.Value=i<40?.3f:.85f;
                AddPoint(m,line,new Vector2(10+i*.13f,20+(i%2==0?.03f:-.03f)));
            }
            var accepted=line.PolylineRenderer.points;
            Check(accepted.Skip(8).Take(60).Average(v=>Math.Abs(v.point.y-20))<.025,"correction actually removes jitter while pressure is on "+tablet);
            if(tablet)
            {
                Check(Math.Abs(accepted[55].thickness-Math.Pow(.85,1.8))<1e-5,"pen pressure curve applied once in preview");
                int before=accepted.Count;
                Pen.current.pressure.Value=0;AddPoint(m,line,new Vector2(30,15));
                Check(accepted.Count==before,"pen hover after release cannot create a new thin spike");
            }
            var savedPoints=accepted.ToArray();
            Check(!DrawingHooks.Finish(m,false),"commit corrected stroke "+tablet);DrainGeometry();
            Check(savedPoints.SequenceEqual(accepted),"final pressure geometry preserves the corrected preview "+tablet);
        }
        // Feed two real production pen callbacks before one game sample.
        P.Settings.HighRatePen=true;P.Settings.Pressure=true;
        m.Pointer=new Vector2(10,20);line=Begin(m,false,true);
        var evt=new UnityEngine.InputSystem.LowLevel.InputEventPtr();
        foreach(float x in new[]{10.15f,10.3f,10.3f})
        {
            Pen.current.position.Value=new Vector2(x,20);Pen.current.pressure.Value=x<10.2f?.25f:.8f;
            DrawingHooks.PenEvent(evt,Pen.current);
        }
        AddPoint(m,line,new Vector2(10.3f,20));
        var penPoints=line.PolylineRenderer.points;
        Check(penPoints.Count==3&&penPoints[1].thickness<penPoints[2].thickness,"high-rate pressure samples appear in the preview once and in contact order");
        m.Pointer=new Vector2(75,70);Pen.current.pressure.Value=0;
        var beforeHover=m.Owned.Count;
        Check(!DrawingHooks.Finish(m,true),"tablet finishes after a hover jump");DrainGeometry();
        Check(m.Owned.Skip(beforeHover-1).SelectMany(e=>e.GetRawPoints()).All(p=>p.x<11&&p.y<21),"post-lift hover does not draw a spur");
        var b=new BrushDynamics();b.Begin(100,.25,.18,1,false);
        for(int i=0;i<60;i++)b.Append(new V2(Math.Min(30,i)*.1,Math.Max(0,i-30)*.1),false,0,.55);
        Check(b.Thickness(33)>b.Thickness(22)+.15,"a turn broadens auto ink without speed input");
    }
    finally
    {
        DrawInput.PrimaryDown=false;DrawingHooks.Reset();P.Work.Dispose();ArtistPlugin.Instance=saved;GameAccess.Module=old;
    }
 }
}
