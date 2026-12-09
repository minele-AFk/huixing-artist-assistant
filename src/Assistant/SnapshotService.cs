using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HarmonyLib;
using UnityEngine;
namespace Huixing.Artist
{
    [Serializable] internal sealed class Capture
    {
        public int Schema=1;public string Id,Title,Mode,Utc;
        public int Selected;public Dictionary<int,bool> Visible;public List<LineInformation> Lines;public Dictionary<int,int> Groups;
    }
    internal sealed class SnapshotService
    {
        internal readonly string Root;internal string[] Files=new string[0];
        readonly Dictionary<string,string> names=new Dictionary<string,string>();
        Capture replay;DrawModule bound;RectTransform[] layers;int position;string recovery;
        Task<Capture> preparing;CancellationTokenSource prepareCancel;Action<Capture> afterPrepare;DrawModule prepareModule;DrawableSurface prepareSurface;UndoSystem prepareHistory;int prepareDrawingId=-1;string prepareMode;float prepareWidth,prepareHeight;string prepareMessage;
        int replayGroup,prepareRevision,replayRevision;readonly List<DrawableElement> replayMembers=new List<DrawableElement>();
        internal bool Replaying=>replay!=null||preparing!=null;
        internal string ReplayProgress=>preparing!=null?prepareMessage:replay==null?"":"重放 "+position+" / "+replay.Lines.Count;
        internal SnapshotService(string root){Root=Path.Combine(root,"captures");Directory.CreateDirectory(Root);Refresh();}
        internal void Refresh(){names.Clear();Files=Directory.GetFiles(Root,"*.hxcap").OrderByDescending(File.GetLastWriteTimeUtc).Take(2000).ToArray();}
        internal string Name(string path)
        {
            if(names.TryGetValue(path,out var cached))return cached;string title=Path.GetFileNameWithoutExtension(path);
            try
            {
                CheckPath(path);using(var input=File.OpenText(path))using(var json=new Newtonsoft.Json.JsonTextReader(input))
                {
                    int tokens=0;while(tokens++<32&&json.Read())if(json.TokenType==Newtonsoft.Json.JsonToken.PropertyName&&(string)json.Value=="Title")
                    {json.Read();string text=json.Value as string;if(!string.IsNullOrWhiteSpace(text))title=text.Length>100?text.Substring(0,100):text;break;}
                }
            }catch(IOException){}catch(Newtonsoft.Json.JsonException){}
            names[path]=title;return title;
        }
        internal string Capture(string title)
        {
            if(!GameAccess.Idle)throw new InvalidOperationException("请在可编辑的非像素画布上结束当前笔画后采集");
            var m=GameAccess.Module;var rows=GameAccess.Lines(true);Validate(rows);
            string id=Guid.NewGuid().ToString("N"),path=Path.Combine(Root,DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+id+".hxcap");
            var capture=new Capture{Id=id,Title=title,Mode=GameAccess.Mode,Utc=DateTime.UtcNow.ToString("o"),Selected=m.SelectedLayer,Visible=CaptureVisibility(m),Lines=rows};
            Storage.Write(path,capture);
            try{File.WriteAllBytes(Path.ChangeExtension(path,".png"),PNGExport.CreateByteArray(rows.Where(l=>capture.Visible.ContainsKey(l.Layer)&&capture.Visible[l.Layer]).ToList(),PNGExport.ThumbnailConfig));}catch(Exception e){ArtistPlugin.Instance.Notice("快照已保存；缩略图生成失败："+e.Message);}
            Refresh();return path;
        }
        internal Capture Read(string path)
        {
            CheckPath(path);var value=Storage.Read<Capture>(path,128*1024*1024);
            if(value.Schema!=1||value.Visible==null||value.Visible.Count>3||value.Visible.Keys.Any(key=>key<0||key>2)||value.Selected<0||value.Selected>2)throw new InvalidDataException("快照结构无效");
            Validate(value.Lines);
            if(value.Groups!=null&&value.Groups.Count>0)
            {
                var ids=new HashSet<int>(value.Lines.Select(l=>l.Ident));
                if(ids.Count!=value.Lines.Count||value.Groups.Count>value.Lines.Count||value.Groups.Any(pair=>pair.Value<=0||!ids.Contains(pair.Key))||value.Lines.Where(l=>value.Groups.ContainsKey(l.Ident)).GroupBy(l=>value.Groups[l.Ident]).Any(group=>group.Select(l=>l.Layer).Distinct().Count()!=1||group.Select(l=>l.DrawElementType).Distinct().Count()!=1))throw new InvalidDataException("快照分组无效");
            }
            return value;
        }
        Capture Freeze(string title)
        {
            var m=GameAccess.Module;
            var frozen=new Capture{Id=Guid.NewGuid().ToString("N"),Title=title,Mode=GameAccess.Mode,Utc=DateTime.UtcNow.ToString("o"),Selected=m.SelectedLayer,Visible=CaptureVisibility(m),Lines=GameAccess.Lines(true)};
            Validate(frozen.Lines);var ids=new HashSet<int>(frozen.Lines.Select(l=>l.Ident));frozen.Groups=m is LobbyDrawModule?new Dictionary<int,int>():GameAccess.Owned(m).Where(e=>e!=null&&ids.Contains(e.Ident)&&ArtistPlugin.Instance.Work.GroupId(e)>0).ToDictionary(e=>e.Ident,e=>ArtistPlugin.Instance.Work.GroupId(e));return frozen;
        }
        static Dictionary<int,bool> CaptureVisibility(DrawModule module)=>GameAccess.LayerVisibility(module);
        Dictionary<int,int> Colors(Capture capture)
        {
            var colors=new Dictionary<int,int>();foreach(var row in capture.Lines)if(!colors.ContainsKey(row.Color))
            {var c=(Color32)ColorExt.FromHex(row.Color);colors[row.Color]=System.Drawing.Color.FromArgb(c.a,c.r,c.g,c.b).ToArgb();}return colors;
        }
        string NewFile(Capture capture)=>Path.Combine(Root,DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+capture.Id+".hxcap");
        void Prepare(Func<CancellationToken,Capture> work,Action<Capture> complete,string message)
        {
            prepareModule=GameAccess.Module;prepareSurface=prepareModule.DrawSurface;prepareHistory=prepareModule.UndoSystem;prepareMode=GameAccess.Mode;prepareWidth=prepareSurface.Width;prepareHeight=prepareSurface.Heigth;prepareDrawingId=-1;prepareRevision=ArtistPlugin.Instance.DrawingRevision;
            if(!GameAccess.TryDrawingId(prepareModule,out prepareDrawingId))throw new InvalidOperationException("当前回合不可用");
            prepareCancel=new CancellationTokenSource();var cancellation=prepareCancel.Token;afterPrepare=complete;prepareMessage=message;preparing=Task.Run(()=>work(cancellation),cancellation);
        }
        internal void BeginCapture(string title,Action completed=null)
        {
            if(!GameAccess.Idle)throw new InvalidOperationException("请先结束笔画或其他处理");var frozen=Freeze(title);var colors=Colors(frozen);string file=NewFile(frozen);
            Prepare(token=>{token.ThrowIfCancellationRequested();Storage.Write(file,frozen);token.ThrowIfCancellationRequested();try{SnapshotThumbnail.Write(Path.ChangeExtension(file,".png"),frozen,colors);}catch{}return frozen;},value=>{Refresh();ArtistPlugin.Instance.Notice("快照已保存");completed?.Invoke();},"正在后台保存快照");
        }
        void CheckPath(string path)
        {if(!Path.GetFullPath(path).StartsWith(Path.GetFullPath(Root)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)||Path.GetExtension(path)!=".hxcap"||(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("快照路径无效");}
        static void Validate(List<LineInformation> rows)
        {
            if(rows==null||rows.Count>120000)throw new InvalidDataException("笔画数量超限");long count=0;
            foreach(var row in rows)
            {
                if(row==null||row.Layer<0||row.Layer>2||row.DrawElementType>3||row.Points==null||row.Points.Length>100000||row.Points.Length<(row.DrawElementType==1?1:row.DrawElementType==0?2:3)||row.BrushSize<1||row.BrushSize>99)throw new InvalidDataException("快照笔画无效");
                if(float.IsNaN(row.AspectRatio)||float.IsInfinity(row.AspectRatio)||row.AspectRatio<=0||row.AspectRatio>1000||float.IsNaN(row.ScaleFactorWidth)||float.IsInfinity(row.ScaleFactorWidth)||row.ScaleFactorWidth<=0||row.ScaleFactorWidth>1000)throw new InvalidDataException("快照比例无效");
                foreach(var p in row.Points)if(float.IsNaN(p.x)||float.IsInfinity(p.x)||float.IsNaN(p.y)||float.IsInfinity(p.y)||Math.Abs(p.x)>10000||Math.Abs(p.y)>10000)throw new InvalidDataException("快照坐标无效");
                count+=row.Points.Length;if(count>2000000)throw new InvalidDataException("快照点数超限");
            }
        }
        internal void Replay(string path)
        {
            if(!GameAccess.Idle||!(GameAccess.Module is SketchbookDrawModule)&&!ModeLayers.Supported(GameAccess.Module))
                throw new InvalidOperationException("只能在同模式可编辑的普通接龙、竞猜、AI绘画或佳作画布重放，茶绘仅采集");
            var frozen=Freeze("重放前自动备份");string file=NewFile(frozen),mode=GameAccess.Mode;var colors=Colors(frozen);
            Prepare(token=>
            {var value=Read(path);if(value.Mode!=mode)throw new InvalidDataException("快照模式与当前画布不符");token.ThrowIfCancellationRequested();Storage.Write(file,frozen);token.ThrowIfCancellationRequested();try{SnapshotThumbnail.Write(Path.ChangeExtension(file,".png"),frozen,colors);}catch{}return value;},value=>{recovery=file;StartReplay(value);},"正在后台读取并保存恢复快照");
        }
        void StartReplay(Capture value)
        {
            var m=GameAccess.Module;
            if(value.Groups!=null&&value.Groups.Count>0)value.Lines=value.Lines.Select((line,index)=>new{line,key=value.Groups.TryGetValue(line.Ident,out int group)?group:-index-1}).GroupBy(e=>e.key).SelectMany(g=>g.Select(e=>e.line)).ToList();
            var transforms=m is LayerDrawModule?(RectTransform[])AccessTools.Field(typeof(LayerDrawModule),"Layers").GetValue(m):null;
            if(transforms!=null?value.Lines.Any(l=>l.Layer>=transforms.Length):!ModeLayers.Supported(m)&&value.Lines.Any(l=>l.Layer!=m.SelectedLayer))throw new InvalidDataException("目标画布不支持快照中的图层，原画布保留");
            ModeLayers.Tick();m.ExecuteClear(DrawingToolTrigger.System,true);m.ClearCanvas();
            // Sync owns a second index in addition to CreatedDrawablesByMe.
            // Its Configure path normally clears both; replay must do so too.
            if(m is SyncDrawModule)((System.Collections.IDictionary)AccessTools.Field(typeof(SyncDrawModule),"CurrentLines").GetValue(m)).Clear();
            m.UndoSystem.Reset();replay=value;bound=m;layers=transforms;position=0;replayRevision=ArtistPlugin.Instance.DrawingRevision;
        }
        internal void CancelReplay()
        {
            if(preparing!=null){var task=preparing;var cancel=prepareCancel;cancel.Cancel();task.ContinueWith(t=>{var ignored=t.Exception;cancel.Dispose();},TaskScheduler.Default);preparing=null;afterPrepare=null;Refresh();ArtistPlugin.Instance.Notice("快照处理已取消；已完整写出的本地文件保留");}
            if(replay!=null){EndReplayGroup();replay=null;bound=null;layers=null;ArtistPlugin.Instance.Notice("重放已取消，部分笔画保留。恢复备份："+recovery);}
        }
        internal void TickReplay()
        {
            if(preparing!=null)
            {
                if(GameAccess.Module!=prepareModule||GameAccess.Mode!=prepareMode||!GameAccess.Ready||GameAccess.Module.DrawSurface!=prepareSurface||GameAccess.Module.UndoSystem!=prepareHistory||prepareSurface.Width!=prepareWidth||prepareSurface.Heigth!=prepareHeight||ArtistPlugin.Instance.AdapterBusy||ArtistPlugin.Instance.DrawingRevision!=prepareRevision||!GameAccess.SameDrawing(prepareModule,prepareDrawingId)){CancelReplay();return;}
                if(!preparing.IsCompleted){ArtistPlugin.Instance.Status=prepareMessage;return;}
                var task=preparing;var completion=afterPrepare;preparing=null;afterPrepare=null;prepareCancel.Dispose();prepareCancel=null;
                if(task.IsFaulted||task.IsCanceled){ArtistPlugin.Instance.Notice("快照准备未完成，原画布保留："+(task.Exception?.GetBaseException().Message??"取消"));return;}
                try{completion(task.Result);}catch(Exception error){ArtistPlugin.Instance.Notice("快照准备失败，原画布保留："+error.GetBaseException().Message);}return;
            }
            if(replay==null)return;var m=bound;
            try
            {
                if(GameAccess.Module!=m||!GameAccess.Ready||GameAccess.Mode!=replay.Mode||m.DrawSurface!=prepareSurface||m.UndoSystem!=prepareHistory||ArtistPlugin.Instance.AdapterBusy||ArtistPlugin.Instance.DrawingRevision!=replayRevision||!GameAccess.SameDrawing(m,prepareDrawingId))throw new InvalidOperationException("画布、模式或权限已变化，或绘星自动绘画开始");
                var clock=System.Diagnostics.Stopwatch.StartNew();int count=0;
                while(position<replay.Lines.Count&&count++<24&&clock.ElapsedMilliseconds<8)
                {
                    var row=replay.Lines[position];
                    int group=replay.Groups!=null&&replay.Groups.TryGetValue(row.Ident,out int gid)?gid:0;
                    if(group!=replayGroup){EndReplayGroup();if(group>0){ArtistPlugin.Instance.Work.BeginGroup(m.UndoSystem);replayGroup=group;}}
                    GameAccess.SetLayerUnchecked(m,row.Layer);var info=row.Clone();info.Owner=(string)AccessTools.Property(typeof(DrawModule),"LocalPlayfabId").GetValue(m,null);
                    info.Ident=DrawableElement.LastIdentifier+1;DrawableElement.IncreaseIfHigher(info.Ident);
                    if(!DrawHelpers.SpawnDrawElement(out var spawned,m,info,layers==null?m.LineParent:layers[info.Layer]))throw new InvalidDataException("游戏未能创建快照中的笔画，已保留重放前备份");
                    GameAccess.Owned(m).Add(spawned);m.OnFinishDrawingCurrent(spawned);
                    replayRevision=ArtistPlugin.Instance.DrawingRevision;
                    if(replayGroup>0)replayMembers.Add(spawned);
                    if(m.SortOrder is LayerSortOrder sorted)sorted.SetStrokeCountForLayerIfHigher(info.Layer,info.SortingOrder+1,info.IsFill);
                    else m.SortOrder.SetStrokeCount(Math.Max(m.SortOrder.StrokeCount(info.IsFill),info.SortingOrder+1),info.IsFill);
                    position++;
                }
                if(position==replay.Lines.Count){EndReplayGroup();var done=replay;replay=null;bound=null;layers=null;if(GameAccess.SupportsLayersFor(m)){foreach(var pair in done.Visible)GameAccess.SetVisible(pair.Key,pair.Value);GameAccess.SelectLayer(done.Selected);}ArtistPlugin.Instance.Notice("快照重放完成");}
                else ArtistPlugin.Instance.Status=ReplayProgress;
            }
            catch(Exception error){EndReplayGroup();replay=null;bound=null;layers=null;ArtistPlugin.Instance.Notice("重放中止，可能已有部分笔画："+error.GetBaseException().Message+"；恢复备份："+recovery);}
        }
        void EndReplayGroup(){if(replayGroup>0)ArtistPlugin.Instance.Work.EndGroup(replayMembers);replayGroup=0;replayMembers.Clear();}
        internal void Delete(IEnumerable<string> paths)
        {foreach(string path in paths.ToArray()){CheckPath(path);GameAccess.Recycle(path);string image=Path.ChangeExtension(path,".png");if(File.Exists(image)&&(File.GetAttributes(image)&FileAttributes.ReparsePoint)==0)GameAccess.Recycle(image);}Refresh();}
    }
}
