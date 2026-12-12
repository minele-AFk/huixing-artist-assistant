using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Huixing.Kernel;
using UnityEngine;
using Clipper2Lib;
namespace Huixing.Artist
{
    internal sealed class GeometryWork:IDisposable
    {
        sealed class Edit
        {
            internal DrawModule Module;internal DrawableSurface Surface;internal UndoSystem History;internal DrawableLine Preview;internal int Layer,Order,DrawingId=-1,Revision;
            internal GameSpecialMode Mode;internal Color Color;internal byte Brush;internal bool Fill;internal List<V2[]> Polygons;internal int Position;
            internal DrawHelpers.SortLayerType SortingLayerType;
            internal Vector2 FillPoint;
            internal Stopwatch FillTime;
            internal bool ReducedGap,SeedBlocked,Queued;
            internal CancellationTokenSource Cancel=new CancellationTokenSource();internal Task<List<V2[]>> Task;internal readonly List<IUndo> Undo=new List<IUndo>();internal readonly List<DrawableElement> Created=new List<DrawableElement>();
            internal bool Current()
            {
                if(Module==null||Module!=GameAccess.Module||Module.DrawSurface!=Surface||Module.UndoSystem!=History||Module.SpecialMode!=Mode||!GameAccess.Ready)return false;
                if(!Fill&&(Preview==null||!GameAccess.Owned(Module).Contains(Preview)||Preview.IsMarkedAsDeleted))return false;
                if(!GameAccess.SameDrawing(Module,DrawingId))return false;
                return true;
            }
        }
        sealed class CombinedUndo:IUndo
        {
            readonly IUndo[] events;internal CombinedUndo(IEnumerable<IUndo> list){events=list.ToArray();}
            public void Undo(){for(int i=events.Length-1;i>=0;i--)events[i].Undo();}public void Redo(){foreach(var e in events)e.Redo();}
        }
        readonly Queue<Edit> pending=new Queue<Edit>();readonly FillMap fillCache=new FillMap();readonly object cacheLock=new object();readonly SemaphoreSlim computeGate=new SemaphoreSlim(1);Edit publishing;
        sealed class Group{internal DrawableElement[] Members;internal int Id;}
        readonly ConditionalWeakTable<DrawableElement,Group> groups=new ConditionalWeakTable<DrawableElement,Group>();int nextGroup;bool groupOperation;UndoSystem manualHistory;readonly List<IUndo> manualUndo=new List<IUndo>();
        internal int GroupId(DrawableElement e)=>e!=null&&groups.TryGetValue(e,out var group)?group.Id:0;
        internal void BeginGroup(UndoSystem history){if(manualHistory!=null)throw new InvalidOperationException("绘画编辑正在进行");manualHistory=history;manualUndo.Clear();}
        internal void EndGroup(IEnumerable<DrawableElement> members,bool register=true)
        {
            var history=manualHistory;manualHistory=null;if(history!=null&&manualUndo.Count>0)history.AddEvent(new CombinedUndo(manualUndo));manualUndo.Clear();if(register)Register(members);
        }
        void Register(IEnumerable<DrawableElement> members)
        {var array=members.Where(e=>e!=null).ToArray();if(array.Length<2)return;var group=new Group{Id=++nextGroup,Members=array};foreach(var e in array){groups.Remove(e);groups.Add(e,group);}}
        internal bool DeleteGroup(DrawModule module,DrawableElement item)
        {
            if(item==null||groupOperation||manualHistory!=null||!groups.TryGetValue(item,out var group))return false;groupOperation=true;BeginGroup(module.UndoSystem);
            try{foreach(var e in group.Members)if(e!=null&&!e.IsMarkedAsDeleted)module.TrackLineDeleteAndForward(e);}finally{EndGroup(group.Members);groupOperation=false;}return true;
        }
        internal bool RecolorGroup(DrawModule module,DrawableElement item,Color color)
        {
            if(item==null||groupOperation||!groups.TryGetValue(item,out var group))return false;groupOperation=true;BeginGroup(module.UndoSystem);
            try{foreach(var e in group.Members)if(e!=null&&!e.IsMarkedAsDeleted){var old=e.RGBColor;e.SetColor(color);module.TrackLineUpdateAndForward(e,old,color);if(color==module.GetActiveColorToUse())e.LineFillable?.AssignOriginalColor();}}finally{EndGroup(group.Members);groupOperation=false;}return true;
        }
        internal bool Busy=>pending.Count>0;internal bool BlocksDrawing=>publishing!=null||pending.Count>=8||FillPending;internal bool Fallback;
        internal bool FillPending=>pending.Any(e=>e.Fill);
        internal bool LayerChangesBlocked=>publishing!=null||FillPending;
        internal string Progress=>FillPending?"正在填色"+(pending.Count>1?"（剩余 "+pending.Count+"）":"… ")+fillCache.BuildStage:!Busy?"":"几何处理 "+pending.Count+" 项";
        static readonly System.Reflection.MethodInfo FinishLine=AccessTools.Method(typeof(DrawModule),"FinishLine");
        internal bool CaptureUndo(UndoSystem history,IUndo value)
        {if(publishing!=null&&publishing.History==history){publishing.Undo.Add(value);return true;}if(manualHistory==history){manualUndo.Add(value);return true;}return false;}
        Edit Context(DrawModule module,bool fill,Color color)
        {
            var e=new Edit{Module=module,Surface=module.DrawSurface,History=module.UndoSystem,Mode=module.SpecialMode,Layer=module.SelectedLayer,Order=module.SortOrder.GetNextSortOrder(fill),Color=color,Brush=(byte)DrawModule.BrushSize.Value,Fill=fill,Revision=ArtistPlugin.Instance.DrawingRevision};
            e.SortingLayerType=(DrawHelpers.SortLayerType)AccessTools.Field(typeof(DrawModule),"SortingLayerForSpawnLines").GetValue(module);
            if(!GameAccess.TryDrawingId(module,out e.DrawingId))throw new InvalidOperationException("当前绘画回合不可用");
            return e;
        }
        internal bool Pressure(DrawModule module,DrawableLine preview,IReadOnlyList<Sample> points,double radius,double? gammaOverride=null,double? minimumOverride=null,bool exactPreview=false,bool? roundStartOverride=null,bool? roundEndOverride=null,bool? sharpCornersOverride=null)
        {
            if(pending.Count>=8)return false;var s=ArtistPlugin.Instance.Settings;var e=Context(module,false,preview.RGBColor);e.Preview=preview;e.Preview.Layer=e.Layer;e.Brush=preview.BrushSize;
            // DrawableLine thickness is already pressure-adjusted. For the
            // mouse path, exactPreview preserves the displayed widths instead
            // of applying the same response twice on release.
            double gamma=exactPreview?1:(gammaOverride??s.PressureGamma),minimum=minimumOverride??s.PressureMin;
            var positions=points.Select(p=>new V2(p.X,p.Y)).ToArray();var radii=points.Select(p=>radius*Math.Max(minimum,Math.Pow(Math.Max(0,Math.Min(exactPreview?1.6:1,p.Pressure)),gamma))).ToArray();
            double extent=Math.Max(module.DrawSurface.MaxX-module.DrawSurface.MinX,module.DrawSurface.MaxY-module.DrawSurface.MinY),smooth=exactPreview?0:s.Stabilize?s.Smoothing:0;bool start=roundStartOverride??s.RoundStart,end=roundEndOverride??s.RoundEnd,round=!(sharpCornersOverride??s.SharpCorners);
            e.Task=Task.Run(()=>{computeGate.Wait(e.Cancel.Token);try{var filtered=smooth>0?StrokeFilter.Apply(positions,smooth,extent):positions;var ink=new InkPath(filtered,0){Radii=radii};
                if(exactPreview&&e.Color.a>=.999f)
                    return VectorGeometry.StrokeParts(ink,extent,start,end,round,e.Cancel.Token);
                var region=VectorGeometry.Outline(ink,extent*1e-6,start,end,round,e.Cancel.Token);return VectorGeometry.PressureParts(region,e.Color.a>=.999f?extent/4096:0,e.Cancel.Token);}finally{computeGate.Release();}},e.Cancel.Token);
            pending.Enqueue(e);module.SortOrder.IncreaseStrokeCount(false);GameAccess.LiveLine.SetValue(module,null);return true;
        }
        internal bool Fill(DrawModule module,Vector2 point)
        {
            var p=ArtistPlugin.Instance;
            if(!p.Settings.Fill||p.View.FullScreen||!GameAccess.SupportsLayersFor(module))return false;
            if(FillPending)
            {
                var at=pending.Last();
                if(at.Module!=module||at.Layer!=module.SelectedLayer||pending.Count>=6||
                    Math.Abs(at.FillPoint.x-point.x)+Math.Abs(at.FillPoint.y-point.y)<1e-6)
                {p.Status="正在填色，请稍候；撤销可取消本次填色";return true;}
            }
            var e=Context(module,true,module.GetActiveColorToUse());
            e.Queued=FillPending;e.FillPoint=point;e.FillTime=Stopwatch.StartNew();pending.Enqueue(e);p.Status=Progress;
            return true;
        }
        void StartFill(Edit e)
        {
            // Freeze the real boundaries after preceding pressure strokes have
            // committed. The request still owns its original point and color.
            e.Order=e.Module.SortOrder.GetNextSortOrder(true);
            // Resolve queued taps against committed geometry.
            if(e.Queued)
            {
                var target=ArtistPlugin.Instance.FindBucketTarget(e.Module,e.FillPoint);
                if(target!=null)
                {
                    if(target.RGBColor!=e.Color&&!RecolorGroup(e.Module,target,e.Color))
                    {
                        var before=target.RGBColor;target.SetColor(e.Color);e.Module.TrackLineUpdateAndForward(target,before,e.Color);
                        target.LineFillable?.AssignOriginalColor();
                    }
                    Finish(e,true,"色块已更新");return;
                }
            }
            var strokes=FreezeBoundaries(e.Module,e.Layer);
            double x=e.Surface.MinX,y=e.Surface.MinY,xx=e.Surface.MaxX,yy=e.Surface.MaxY,gap=ArtistPlugin.Instance.Settings.GapTolerance;
            bool opaque=e.Color.a>=.999f;
            var point=e.FillPoint;e.Revision=ArtistPlugin.Instance.DrawingRevision;
            e.Task=Task.Run(()=>
            {
                computeGate.Wait(e.Cancel.Token);try{Region region;lock(cacheLock){region=fillCache.Solve(strokes,new V2(point.x,point.y),x,y,xx,yy,gap,e.Revision,e.Cancel.Token);e.ReducedGap=fillCache.EffectiveGap<gap;e.SeedBlocked=fillCache.SeedBlocked;}
                return region==null?new List<V2[]>():VectorGeometry.FillParts(region,x,y,xx,yy,opaque,e.Cancel.Token);}finally{computeGate.Release();}
            },e.Cancel.Token);
        }
        List<InkPath> FreezeBoundaries(DrawModule module,int layer)
        {
            var result=new List<InkPath>();var p=ArtistPlugin.Instance;
            IEnumerable<DrawableElement> elements;
            if(module is LobbyDrawModule lobby)elements=lobby.GetAllUnhiddenDrawablesFromMulti();
            else if(module is LayerDrawModule layered){var roots=(RectTransform[])AccessTools.Field(typeof(LayerDrawModule),"Layers").GetValue(layered);elements=roots.SelectMany(root=>root.GetComponentsInChildren<DrawableElement>(false));}
            else elements=GameAccess.Owned(module);
            var seenGroups=new HashSet<Group>();
            double extent=Math.Max(module.DrawSurface.MaxX-module.DrawSurface.MinX,module.DrawSurface.MaxY-module.DrawSurface.MinY),hair=Math.Max(1/VectorGeometry.Scale,extent*1e-7);
            foreach(var e in elements)
            {
                if(e==null||e.IsMarkedAsDeleted||e.RGBColor.a<=0||!e.gameObject.activeInHierarchy||!GameAccess.InkBelongsToCanvas(module,e)||!p.Settings.VisibleLayerFill&&e.Layer!=layer)continue;
                var renderer=e.GetGenericRenderer();if(renderer==null||!renderer.enabled)continue;
                if(groups.TryGetValue(e,out var group))
                {
                    if(!seenGroups.Add(group))continue;
                    var contours=group.Members.Where(member=>member!=null&&!member.IsMarkedAsDeleted&&member.gameObject.activeInHierarchy).Select(member=>member.GetRawPoints().Select(v=>member.GetGenericRenderer().transform.TransformPoint(v)).Select(v=>new V2(v.x,v.y)).ToArray()).ToArray();
                    result.Add(new InkPath(Array.Empty<V2>(),0,true,true){GroupBoundary=contours});continue;
                }
                var t=renderer.transform;
                if(e is DrawableLine line)
                {
                    var source=line.PolylineRenderer.points;var v=new V2[source.Count];var r=new double[source.Count];
                    for(int i=0;i<v.Length;i++){v[i]=new V2(source[i].point.x,source[i].point.y);r[i]=line.PolylineRenderer.Thickness*source[i].thickness/2;}
                    var matrix=t.localToWorldMatrix;result.Add(new InkPath(v,0,line.PolylineRenderer.Closed){Radii=r,A=matrix.m00,B=matrix.m01,C=matrix.m10,D=matrix.m11,X=matrix.m03,Y=matrix.m13});
                }
                else if(e is DrawableDisc disc){var matrix=t.localToWorldMatrix;result.Add(new InkPath(new[]{new V2(0,0)},disc.DiscRenderer.Radius){A=matrix.m00,B=matrix.m01,C=matrix.m10,D=matrix.m11,X=matrix.m03,Y=matrix.m13});}
                else if(e is DrawableShape shape)
                {
                    // One Unity transform read per polygon, not per vertex.
                    var matrix=t.localToWorldMatrix;var points=shape.Polygon.points;
                    var vertices=new V2[points.Count];
                    for(int i=0;i<vertices.Length;i++)
                    {
                        var v=points[i];
                        vertices[i]=new V2(matrix.m00*v.x+matrix.m01*v.y+matrix.m03,
                            matrix.m10*v.x+matrix.m11*v.y+matrix.m13);
                    }
                    result.Add(new InkPath(vertices,hair,true,true));
                }
            }
            return result;
        }
        internal bool UndoPending()
        {
            if(!Busy)return false;var all=pending.ToArray();var last=all[all.Length-1];last.Cancel.Cancel();
            if(publishing==last){publishing=null;Rollback(last);}
            RemovePreview(last);pending.Clear();foreach(var e in all.Take(all.Length-1))pending.Enqueue(e);Observe(last);return true;
        }
        static void Observe(Edit e){if(e.Task==null){e.Cancel.Dispose();return;}if(e.Task.IsCompleted){var ignored=e.Task.Exception;e.Cancel.Dispose();}else e.Task.ContinueWith(t=>{var ignored=t.Exception;e.Cancel.Dispose();},TaskScheduler.Default);}
        static void RemovePreview(Edit e){if(e.Preview!=null){if(e.Module!=null)GameAccess.Owned(e.Module).Remove(e.Preview);UnityEngine.Object.Destroy(e.Preview.gameObject);e.Preview=null;}}
        static void Rollback(Edit e)
        {foreach(var undo in e.Undo.AsEnumerable().Reverse())undo.Undo();foreach(var item in e.Created)if(item!=null){if(e.Module!=null)GameAccess.Owned(e.Module).Remove(item);UnityEngine.Object.Destroy(item.gameObject);}e.Created.Clear();e.Undo.Clear();}
        internal void Tick()
        {
            if(!Busy)return;var e=pending.Peek();var plugin=ArtistPlugin.Instance;
            if(!e.Current()||plugin.AdapterBusy){AbortAll();return;}
            if(publishing==e&&plugin.DrawingRevision!=e.Revision){AbortAll();plugin.Notice("画布在提交期间变化，已取消剩余几何");return;}
            if(GamePause.Paused&&!plugin.CanDrawWhileReconnect)return;
            if(e.Task!=null&&!e.Task.IsCompleted){plugin.Status=Progress;return;}
            if(GameAccess.LiveLine.GetValue(e.Module) is DrawableLine live&&live!=null)
            {
                if(!HookMethods.NativePrimaryHeld())
                {
                    // Pointer-up can be missed on focus loss or when native
                    // preparation exits early. Finish only the accepted path.
                    try
                    {
                        FinishLine.Invoke(e.Module,new object[]{false});
                        e.Module.HasHandledPointerUpEvent=true;
                    }
                    catch(Exception error)
                    {
                        plugin.Notice("当前笔画未能收尾："+error.GetBaseException().Message);
                        return;
                    }
                }
                return;
            }
            var shape=GameAccess.LiveShape.GetValue(e.Module) as DrawableShape;
            if(shape!=null&&shape.ShapeCreator!=null&&!shape.ShapeCreator.Finished)return;
            if(e.Task==null)
            {
                try{StartFill(e);}catch(Exception error){Fail(e,error.GetBaseException().Message);}
                return;
            }
            if(e.Fill&&e.Position==0&&plugin.DrawingRevision!=e.Revision){Finish(e,false,"画面已经变化，请重新填色");return;}
            if(e.Task.IsFaulted||e.Task.IsCanceled)
            {Fail(e,e.Task.Exception?.GetBaseException().Message??"任务取消");return;}
            if(e.Polygons==null)e.Polygons=e.Task.Result;
            var m=e.Module;int oldLayer=m.SelectedLayer;var state=m.GetState();var timer=Stopwatch.StartNew();e.Revision=plugin.DrawingRevision;publishing=e;
            try
            {
                if(m.SelectedLayer!=e.Layer)GameAccess.SetLayerUnchecked(m,e.Layer);
                int n=0;while(e.Position<e.Polygons.Count&&n++<16&&timer.ElapsedMilliseconds<4)
                {
                    var points=e.Polygons[e.Position];var info=new LineInformation{DrawElementType=(byte)(e.Fill?3:2),BrushSize=e.Brush,Color=e.Color.ToHex(),Layer=(sbyte)e.Layer,SortingOrder=(short)e.Order,Ident=DrawableElement.LastIdentifier+1,Owner=(string)AccessTools.Property(typeof(DrawModule),"LocalPlayfabId").GetValue(m,null),Points=points.Select(v=>new SerializableV2((float)v.X,(float)v.Y)).ToArray()};
                    DrawableElement.IncreaseIfHigher(info.Ident);if(!NativeGeometry.SpawnWorld(out var drawn,m,info,GameAccess.InkParent(m),e.SortingLayerType))throw new InvalidOperationException("游戏无法创建几何图元");
                    GameAccess.Owned(m).Add(drawn);e.Created.Add(drawn);m.CheckSpecialMode(drawn,true);m.OnFinishDrawingCurrent(drawn);e.Revision=plugin.DrawingRevision;e.Position++;
                }
                if(e.Position==e.Polygons.Count)
                {
                    publishing=null;if(e.Undo.Count>0)m.UndoSystem.AddEvent(new CombinedUndo(e.Undo));Register(e.Created);RemovePreview(e);Finish(e,true,e.Polygons.Count==0?(e.SeedBlocked?"点击位置在线条上，请点空白区域":"这里没有可填充的区域，请检查边界或补缝大小"):e.Fill?(e.ReducedGap?"填色完成，已自动减小补缝以保留细小空白":"填色完成"):"几何处理完成");
                }
            }
            catch(Exception error)
            {Fail(e,error.GetBaseException().Message);}
            finally
            {
                if(m!=null&&m==GameAccess.Module){if(m.SelectedLayer!=oldLayer)GameAccess.SetLayerUnchecked(m,oldLayer);if(m.ActiveDrawTool!=state.Tool)m.ActivateTool(state.Tool);if(m.GetState().RGBColor!=state.RGBColor)m.SetRGBColor(state.RGBColor,true,false,false,false,true);}
                if(pending.Count==0||pending.Peek()!=e)publishing=null;
            }
        }
        void Fail(Edit e,string error)
        {
            publishing=null;string message=e.Fill?"填色未完成：":"几何处理未完成：";
            try{Rollback(e);}catch(Exception rollback){message+="部分提交回滚失败："+rollback.GetBaseException().Message+"；";}
            try{NativeFallback(e);message+=e.Fill?"已保留当前画布；":"已回退原笔画；";}
            catch(Exception fallback)
            {
                // Preserve the local preview while releasing a failed native
                // completion. A fallback failure must never wedge the queue.
                if(e.Module!=null&&ReferenceEquals(GameAccess.LiveLine.GetValue(e.Module),e.Preview))GameAccess.LiveLine.SetValue(e.Module,null);
                message+="原生回退也失败，仅保留本地预览，请保存快照："+fallback.GetBaseException().Message+"；";
            }
            finally{Finish(e,false,message+error);}
        }
        void NativeFallback(Edit e)
        {
            if(e.Preview==null||!e.Current())return;
            Fallback=true;try{GameAccess.LiveLine.SetValue(e.Module,e.Preview);FinishLine.Invoke(e.Module,new object[]{false});e.Preview=null;}finally{Fallback=false;}
        }
        void Finish(Edit e,bool success,string message)
        {
            if(pending.Count>0&&pending.Peek()==e)pending.Dequeue();Observe(e);
            if(e.Fill&&success)message+="（"+e.FillTime.ElapsedMilliseconds+" 毫秒）";
            ArtistPlugin.Instance.Notice(message);
        }
        internal void AbortAll()
        {var current=publishing;publishing=null;foreach(var e in pending){e.Cancel.Cancel();if(current==e&&e.Current())Rollback(e);RemovePreview(e);Observe(e);}pending.Clear();}
        public void Dispose(){AbortAll();}
    }
}
