using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;
namespace Huixing.Artist
{
    internal sealed class CanvasColorPicker
    {
        static readonly System.Reflection.FieldInfo LayerRoots=AccessTools.Field(typeof(LayerDrawModule),"Layers");
        static readonly System.Reflection.FieldInfo Background=AccessTools.Field(typeof(DrawModule),"BGAndTipExColor");
        static readonly System.Reflection.FieldInfo LineCollider=AccessTools.Field(typeof(DrawableLine),"MyOnHoverTrigger");
        static readonly System.Reflection.FieldInfo ShapeCollider=AccessTools.Field(typeof(DrawableShape),"OnHoverTrigger");
        static readonly System.Reflection.FieldInfo DiscCollider=AccessTools.Field(typeof(DrawableDisc),"MyOnHoverTrigger");
        readonly List<DrawableElement> elements=new List<DrawableElement>();readonly HashSet<DrawableElement> unique=new HashSet<DrawableElement>();
        readonly Func<int,bool> visible;ColorHitIndex index;DrawModule bound;int revision=-1;float nextRebuild;
        EventSystem pointerSystem;PointerEventData pointerData;readonly List<RaycastResult> pointerHits=new List<RaycastResult>();
        internal CanvasColorPicker(){visible=IsVisible;}
        internal Func<Vector2,Vector2> MapScreen;
        bool IsVisible(int id)
        {
            var e=elements[id];if(e==null||e.IsMarkedAsDeleted||!e.gameObject.activeInHierarchy||e.LineDropperable==null||e.RGBColor.a<=0)return false;
            var renderer=e.GetGenericRenderer();return renderer!=null&&renderer.enabled&&renderer.gameObject.activeInHierarchy;
        }
        internal void Reset(){bound=null;index=null;revision=-1;elements.Clear();unique.Clear();pointerSystem=null;pointerData=null;pointerHits.Clear();}
        internal DrawableElement FillTarget(DrawModule module,int currentRevision,Vector2 world)
        {
            if(module==null)return null;
            if(index==null||bound!=module||revision!=currentRevision||Time.realtimeSinceStartup>=nextRebuild||
                module.SpecialMode==GameSpecialMode.Weight)
            {Rebuild(module);revision=currentRevision;nextRebuild=Time.realtimeSinceStartup+.25f;}
            // A visible outline on another layer is a boundary, not a recolor
            // target. Query geometry instead of the native global hover flag.
            if(index.TryPick(world.x,world.y,id=>IsVisible(id)&&elements[id].Layer==module.SelectedLayer&&GameAccess.InkBelongsToCanvas(module,elements[id]),out int target))
                return elements[target];
            return null;
        }
        internal bool Pick(DrawModule module,int currentRevision,Vector2 screen,bool fresh,bool whiteBlank,out Color color)
        {
            color=Color.white;var camera=Camera.main;
            if(module==null||camera==null||module.DrawSurface==null||!module.DrawSurface.ContainsPoint(screen,camera)||!OverSurface(module,screen))return false;
            // Mouse/G use the actual mouse screen position, not DrawInput's
            // remembered pen/touch position. ScreenToWorld applies zoom/pan once.
            var world=camera.ScreenToWorldPoint(MapScreen==null?screen:MapScreen(screen));
            if(fresh||index==null||bound!=module||revision!=currentRevision||Time.realtimeSinceStartup>=nextRebuild)
            {Rebuild(module);revision=currentRevision;nextRebuild=Time.realtimeSinceStartup+(module.SpecialMode==GameSpecialMode.Weight?.05f:.25f);}
            if(index.TryPick(world.x,world.y,visible,out int id))color=elements[id].RGBColor;
            else color=whiteBlank?Color.white:(Color)Background.GetValue(module);
            return true;
        }
        internal bool OverSurface(DrawModule module,Vector2 screen)
        {
            var system=EventSystem.current;if(system==null)return false;
            if(pointerSystem!=system){pointerSystem=system;pointerData=new PointerEventData(system);}
            pointerData.position=screen;pointerHits.Clear();system.RaycastAll(pointerData,pointerHits);
            foreach(var hit in pointerHits)if(hit.gameObject!=null&&hit.gameObject.CompareTag("DrawingTool"))return false;
            foreach(var hit in pointerHits)
            {
                if(hit.gameObject==null)continue;
                if(hit.gameObject.GetComponent<DrawableSurface>()==module.DrawSurface)return true;
                var image=hit.gameObject.GetComponent<UnityEngine.UI.Image>();if(image!=null&&image.raycastTarget)return false;
            }
            return false;
        }
        void Add(DrawableElement element){if(element!=null&&unique.Add(element))elements.Add(element);}
        void Rebuild(DrawModule module)
        {
            bound=module;elements.Clear();unique.Clear();
            if(module is LobbyDrawModule lobby)foreach(var e in lobby.GetAllUnhiddenDrawablesFromMulti())Add(e);
            else if(module is LayerDrawModule layered)
            {foreach(var root in (RectTransform[])LayerRoots.GetValue(layered))foreach(var e in root.GetComponentsInChildren<DrawableElement>(true))Add(e);}
            else if(GameAccess.InkParent(module) is Transform parent && parent!=null)foreach(var e in parent.GetComponentsInChildren<DrawableElement>(true))Add(e);
            var paths=new List<ColorPath>(elements.Count);
            for(int id=0;id<elements.Count;id++)
            {
                var e=elements[id];if(e==null||e.IsMarkedAsDeleted)continue;var renderer=e.GetGenericRenderer();if(renderer==null)continue;
                Collider2D collider=e is DrawableLine?LineCollider?.GetValue(e) as Collider2D:e is DrawableShape?ShapeCollider?.GetValue(e) as Collider2D:e is DrawableDisc?DiscCollider?.GetValue(e) as Collider2D:null;
                if(collider==null)continue;
                var path=new ColorPath{Id=id,LayerOrder=SortingLayer.GetLayerValueFromID(renderer.SortingLayerID),Order=renderer.SortingOrder,Depth=e.transform.position.z,Sequence=id};
                // Reading disabled colliders is intentional: ordinary drawing and
                // fast-dropper mode turn off hover physics, not their geometry.
                if(collider is EdgeCollider2D edge){path.Points=Copy(edge.points);path.Radius=edge.edgeRadius;}
                else if(collider is CircleCollider2D circle){path.Points=new[]{new Sample(0,0)};path.Radius=circle.radius;}
                else if(collider is PolygonCollider2D polygon)
                {path.Filled=true;path.Rings=new Sample[polygon.pathCount][];for(int i=0;i<path.Rings.Length;i++)path.Rings[i]=Copy(polygon.GetPath(i));}
                else continue;
                var matrix=collider.transform.localToWorldMatrix;var origin=collider.transform.TransformPoint(collider.offset);
                path.Transform=new ColorTransform{A=matrix.m00,B=matrix.m01,C=matrix.m10,D=matrix.m11,X=origin.x,Y=origin.y};
                paths.Add(path);
            }
            index=new ColorHitIndex(paths);
        }
        static Sample[] Copy(Vector2[] source){var result=new Sample[source.Length];for(int i=0;i<source.Length;i++)result[i]=new Sample(source[i].x,source[i].y);return result;}
    }
}
