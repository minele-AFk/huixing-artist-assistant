using System;
using System.Linq;
using UnityEngine;
namespace Huixing.Artist
{
    internal static class NativeGeometry
    {
        // Comic builds keep normalized panel-local points. Store brush width
        // in world units, as with the existing cross-mode snapshot format.
        internal static LineInformation CaptureComicInk(DrawableElement element,RectTransform parent)
        {
            var row=element.ToComicLineInformation(parent);
            if(row==null)return null;
            row.ScaleFactorWidth/=ComicScaleX(parent);
            row.AspectRatio=WorldAspect(parent);
            return row;
        }
        internal static bool SpawnSnapshot(out DrawableElement element,DrawModule module,LineInformation info,RectTransform parent)
        {
            if(!(module is ComicDrawModule))
                return DrawHelpers.SpawnDrawElement(out element,module,info,parent);
            var normalized=info.Clone();
            normalized.ScaleFactorWidth*=ComicScaleX(parent);
            // Convert world aspect to the ratio of the panel-local axes.
            normalized.AspectRatio*=parent.rect.width/parent.rect.height/WorldAspect(parent);
            return DrawHelpers.SpawnDrawElement(out element,module,normalized,parent,useLineParentLocalCoordinates:true);
        }
        static float ComicScaleX(RectTransform parent)
        {
            var corners=new Vector3[4];parent.GetWorldCorners(corners);
            float width=corners[2].x-corners[0].x;
            if(width<=0||parent.rect.width<=0)throw new InvalidOperationException("漫画格绘画区域尚未就绪");
            return width/parent.rect.width;
        }
        static float WorldAspect(RectTransform parent)
        {
            var corners=new Vector3[4];parent.GetWorldCorners(corners);
            float height=corners[2].y-corners[0].y;
            if(height<=0||parent.rect.height<=0)throw new InvalidOperationException("漫画格绘画区域尚未就绪");
            return (corners[2].x-corners[0].x)/height;
        }
        internal static bool SpawnWorld(out DrawableElement element,DrawModule module,LineInformation info,RectTransform parent,DrawHelpers.SortLayerType sorting)
        {
            // Native raw import is a legacy fitting path: it rescales by 1.05
            // and resets the origin. Normalize against the exact target area
            // used by native decoding to preserve these live world coordinates.
            float aspect=module.DrawSurface.AspectRatio;
            var area=DrawHelpers.GetARcorrectedArea(aspect,parent);
            float width=area.xMinMax.y-area.xMinMax.x,height=area.yMinMax.y-area.yMinMax.x;
            if(width<=0||height<=0||float.IsNaN(width+height)||float.IsInfinity(width+height))throw new InvalidOperationException("原生画布坐标范围无效，未提交几何");
            info.Points=info.Points.Select(p=>new SerializableV2((p.x-area.xMinMax.x)/width,(p.y-area.yMinMax.x)/height)).ToArray();
            info.IsNormalized=true;info.AspectRatio=aspect;info.ScaleFactorWidth=1/width;
            if(module is ComicDrawModule)
            {
                info.ScaleFactorWidth*=ComicScaleX(parent);
                info.AspectRatio*=parent.rect.width/parent.rect.height/WorldAspect(parent);
                return DrawHelpers.SpawnDrawElement(out element,module,info,parent,0,sorting,useLineParentLocalCoordinates:true);
            }
            return DrawHelpers.SpawnDrawElement(out element,module,info,parent,0,sorting);
        }
    }
}
