using System;
using System.Linq;
using UnityEngine;
public static partial class DrawHelpers
{
 // Mathematical lifecycle substitute checked against read-only game
 // DrawHelpers.GetPointsFromLine and SetParentAndPosition. No Unity runs here.
 public static (Vector2 xMinMax,Vector2 yMinMax) GetARcorrectedArea(float aspect,RectTransform parent)
 {
  float width=parent.rect.width*parent.lossyScale.x,height=parent.rect.height*parent.lossyScale.y;
  if(width/height>aspect)width=height*aspect;else height=width/aspect;
  return (new Vector2(parent.position.x-width/2,parent.position.x+width/2),new Vector2(parent.position.y-height/2,parent.position.y+height/2));
 }
 public static Vector2[] ImportPoints(LineInformation row,RectTransform parent,DrawModule module,bool useLineParentLocalCoordinates=false)
 {
  if(row.IsNormalized)
  {
   float aspect=useLineParentLocalCoordinates?row.AspectRatio*parent.lossyScale.x/parent.lossyScale.y:row.AspectRatio;
   var a=GetARcorrectedArea(aspect,parent);
   return row.Points.Select(p=>new Vector2(a.xMinMax.x+p.x*(a.xMinMax.y-a.xMinMax.x),a.yMinMax.x+p.y*(a.yMinMax.y-a.yMinMax.x))).ToArray();
  }
  float fit=1.05f*Math.Max(module.DrawSurface.Width/parent.rect.width,module.DrawSurface.Heigth/parent.rect.height);
  return row.Points.Select(p=>new Vector2(parent.position.x+p.x/fit,parent.position.y+p.y/fit)).ToArray();
 }
}
