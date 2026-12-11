using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
namespace Huixing.Artist
{
    // These modules already render and transmit LineInformation.Layer. Supply
    // the missing controls without flattening, respawning or moving their ink.
    internal static class ModeLayers
    {
        static DrawModule bound;static DrawableSurface surface;static UndoSystem history;static int drawingId=-1;
        static readonly bool[] visible={true,true,true};
        static readonly HashSet<DrawableElement> hidden=new HashSet<DrawableElement>();
        static readonly HashSet<DrawableElement> owned=new HashSet<DrawableElement>();
        static int clearDepth;
        static readonly System.Reflection.PropertyInfo selected=typeof(DrawModule).GetProperty("SelectedLayer");
        static readonly System.Reflection.FieldInfo sorting=AccessTools.Field(typeof(DrawModule),"SortingLayerForSpawnLines");
        internal static bool Supported(DrawModule m)=>m!=null&&(m is ChainDrawModule||m is SyncDrawModule||m is MLDrawModule||m is ComicDrawModule||m is BattleRoyalDrawModule)&&m.SpecialMode==GameSpecialMode.Normal;
        static bool Enabled(DrawModule m)=>Supported(m)&&ArtistPlugin.Instance!=null&&ArtistPlugin.Instance.Compatible&&ArtistPlugin.Instance.Settings.Layers;
        internal static bool Ensure(DrawModule m)
        {
            if(m!=GameAccess.Module)return false;
            if(!Enabled(m)){Restore();return false;}
            if(!GameAccess.TryDrawingId(m,out int id)){Restore();return false;}
            if(bound!=m||surface!=m.DrawSurface||history!=m.UndoSystem||drawingId!=id)
            {
                Restore();if(!GameAccess.Ready)return false;
                bound=m;surface=m.DrawSurface;history=m.UndoSystem;drawingId=id;
                for(int i=0;i<3;i++)visible[i]=true;
                foreach(var e in GameAccess.Owned(m))if(e!=null&&GameAccess.InkBelongsToCanvas(m,e)){owned.Add(e);StampLayer(m,e);}
                SetLayer(m,ArtistPlugin.Instance.Settings.DefaultLayer);
            }
            // SubmitDrawing marks the module submitted before finishing/exporting
            // its last stroke. Keep visibility until that export has completed.
            return GameAccess.Ready;
        }
        internal static void Tick(){if(bound!=null||Supported(GameAccess.Module))Ensure(GameAccess.Module);}
        internal static void Restore()
        {
            foreach(var e in hidden)if(e!=null&&!e.IsMarkedAsDeleted)e.gameObject.SetActive(true);
            hidden.Clear();owned.Clear();bound=null;surface=null;history=null;drawingId=-1;
        }
        internal static void SetLayer(DrawModule m,int layer)
        {if(layer<0||layer>2)throw new ArgumentOutOfRangeException(nameof(layer));if(m.SelectedLayer==layer&&m is ComicDrawModule)return;selected.GetSetMethod(true).Invoke(m,new object[]{layer});if(!(m is ComicDrawModule))m.ActivateTool(m.ActiveDrawTool,true,false);}
        internal static void BeginClear()=>clearDepth++;
        internal static void EndClear(){if(clearDepth>0)clearDepth--;}
        internal static bool BeforeNativeClear(DrawModule m,DrawingToolTrigger trigger,out bool scope)
        {
            scope=false;if(!Ensure(m))return true;
            if(trigger!=DrawingToolTrigger.System)
            {
                if(ArtistPlugin.Instance.Work.Busy)ArtistPlugin.Instance.Work.AbortAll();
                if(GameAccess.Idle)Clear(m.SelectedLayer);return false;
            }
            BeginClear();scope=true;return true;
        }
        internal static List<DrawableElement> Editable(DrawModule m,List<DrawableElement> elements)=>clearDepth==0&&Ensure(m)?elements.Where(e=>e!=null&&GameAccess.InkBelongsToCanvas(m,e)&&e.Layer==m.SelectedLayer).ToList():elements;
        internal static bool Visible(int layer)=>bound==null||layer<0||layer>=3||visible[layer];
        internal static bool SelectedHidden=>bound!=null&&bound==GameAccess.Module&&!Visible(bound.SelectedLayer);
        internal static void SetVisible(int layer,bool value)
        {
            if(!Ensure(GameAccess.Module)||layer<0||layer>2)throw new InvalidOperationException("当前画布的图层尚未就绪");
            visible[layer]=value;
            foreach(var e in GameAccess.Owned(bound).ToArray())if(e!=null&&GameAccess.InkBelongsToCanvas(bound,e)){owned.Add(e);Refresh(e);}
            ArtistPlugin.Instance.DrawingRevision++;
        }
        internal static void Refresh(DrawableElement e)
        {
            if(bound==null||e==null||!owned.Contains(e))return;
            bool show=e.Layer<0||e.Layer>=3||visible[e.Layer];
            if(!show&&!e.IsMarkedAsDeleted){hidden.Add(e);e.gameObject.SetActive(false);}
            else if(show&&hidden.Remove(e)&&!e.IsMarkedAsDeleted)e.gameObject.SetActive(true);
        }
        internal static void Stamp(DrawModule m,DrawableElement e)
        {
            if(!Supported(m)||m!=GameAccess.Module||e==null||!GameAccess.InkBelongsToCanvas(m,e))return;
            bool controlled=Ensure(m);StampLayer(m,e);
            if(controlled){owned.Add(e);Refresh(e);}
        }
        static void StampLayer(DrawModule m,DrawableElement e)
        {
            var renderer=e.GetGenericRenderer();
            if(renderer==null)return;
            for(int i=0;i<3;i++)
                if(renderer.SortingLayerID==DrawHelpers.GetSortingLayer(i,e.DrawType==DrawElementT.Fill,(DrawHelpers.SortLayerType)sorting.GetValue(m))){e.Layer=i;break;}
        }
        internal static void Clear(int layer)
        {
            var m=GameAccess.Module;if(!Ensure(m))throw new InvalidOperationException("当前画布的图层尚未就绪");
            var elements=GameAccess.Owned(m).Where(e=>e!=null&&!e.IsMarkedAsDeleted&&GameAccess.InkBelongsToCanvas(m,e)&&e.Layer==layer).ToArray();
            var work=ArtistPlugin.Instance.Work;work.BeginGroup(m.UndoSystem);
            try{foreach(var e in elements)m.TrackLineDeleteAndForward(e);}
            finally{work.EndGroup(elements,false);}
            // Precise deletion carries each ID through the original network
            // path. A native CallClear would erase the other two layers too.
        }
    }
    internal static partial class GameAccess
    {
        internal static bool SupportsLayersFor(DrawModule m)=>m is LayerDrawModule||ModeLayers.Supported(m);
        internal static bool SupportsLayers=>SupportsLayersFor(Module);
        internal static int LayerCount(DrawModule m)=>m is LayerDrawModule native?native.TotalLayers:ModeLayers.Supported(m)?3:1;
        internal static Dictionary<int,bool> LayerVisibility(DrawModule m)=>SupportsLayersFor(m)?Enumerable.Range(0,LayerCount(m)).ToDictionary(i=>i,Visible):new Dictionary<int,bool>{{m.SelectedLayer,true}};
        internal static void SetLayerUnchecked(DrawModule m,int layer)
        {if(m is LayerDrawModule native)native.SetLayer(layer);else if(ModeLayers.Supported(m))ModeLayers.SetLayer(m,layer);}
        internal static void ClearLayer(int layer)
        {
            RequireLayerChange(clear:true);
            SelectLayer(layer);
            if(ModeLayers.Supported(Module))ModeLayers.Clear(layer);
            else Module.ExecuteClearRequestFromUser(DrawingToolTrigger.Button);
        }
        static readonly System.Reflection.FieldInfo ComicPanel=AccessTools.Field(typeof(ComicDrawModule),"currentActivePanelIdxFromZero");
        static readonly System.Reflection.FieldInfo BattleSubmitted=AccessTools.Field(typeof(BattleRoyalDrawModule),"hasSubmit");
        static readonly System.Reflection.FieldInfo BattleManager=AccessTools.Field(typeof(BattleRoyalDrawModule),"BRManager");
        static readonly System.Reflection.FieldInfo BattleRound=AccessTools.Field(typeof(BattleRoyalMatchManager),"_roundsPlayed");

        internal static bool ModeCanDraw(DrawModule module)
        {
            if(module is ComicDrawModule)return TryDrawingId(module,out _);
            return !(module is BattleRoyalDrawModule battle)||BattleSubmitted.GetValue(battle) is bool submitted&&!submitted&&TryDrawingId(battle,out _);
        }
        internal static bool TryDrawingId(DrawModule m,out int id)
        {
            id=-1;
            if(m is ComicDrawModule comic)
            {
                var state=ComicRoundManager.Instance?.SyncedState;
                var player=ComicDGPlayer.ComicLocalPlayer;
                return player!=null&&state?.RoundPhase==ComicModeRoundPhase.Drawing&&state.ActiveComicPanelIdxFromZero.HasValue&&
                    (int?)ComicPanel.GetValue(comic)==state.ActiveComicPanelIdxFromZero&&player.TryGenDrawingId(out id);
            }
            if(m is BattleRoyalDrawModule battle)
            {
                if(battle.InLobbyMode)return true;
                var manager=BattleManager.GetValue(battle) as BattleRoyalMatchManager;
                return manager!=null&&BattleRound.GetValue(manager) is int round&&(id=round)>0;
            }
            if(m is ChainDrawModule)return ChainDGPlayer.ChainLocalPlayer!=null&&ChainDGPlayer.ChainLocalPlayer.TryGenDrawingId(out id);
            if(m is SyncDrawModule)return SyncDGPlayer.SyncLocalPlayer!=null&&SyncDGPlayer.SyncLocalPlayer.IsActivePlayer&&SyncDGPlayer.SyncLocalPlayer.TryGenDrawingId(out id);
            if(m is MLDrawModule)return MLDGPlayer.MLLocalPlayer!=null&&MLDGPlayer.MLLocalPlayer.TryGenDrawingId(out id);
            return true;
        }
        internal static bool SameDrawing(DrawModule m,int id)=>TryDrawingId(m,out int current)&&current==id;
    }
    internal static partial class HookMethods
    {
        static void ModeEditable(DrawModule __instance,ref List<DrawableElement> __result)=>__result=ModeLayers.Editable(__instance,__result);
        static Exception ClearScopeEnd(bool __state,Exception __exception){if(__state)ModeLayers.EndClear();return __exception;}
        static bool ModeFillLines(DrawModule __instance,ref List<LineInformation> __result)
        {
            if(!ModeLayers.Ensure(__instance))return true;
            __result=(__instance is ComicDrawModule?GameAccess.Lines(false):__instance.GetDrawingAsLineInfo(true,false)).Where(row=>row.Layer==__instance.SelectedLayer).ToList();return false;
        }
        static void ModeLayerVisibility(DrawableElement __instance)=>ModeLayers.Refresh(__instance);
        static void ModeLayersCleared(){ModeLayers.Restore();ModeLayers.Tick();}
    }
}
