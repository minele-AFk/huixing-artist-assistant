using System;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
namespace Huixing.Artist
{
    internal sealed class NativePalette:IDisposable
    {
        static readonly System.Reflection.FieldInfo Hub=AccessTools.Field(typeof(DrawModule),"DrawingToolHub"),Button=AccessTools.Field(typeof(DrawingToolHub),"RGBSelectorButton");
        DrawModule owner;RectTransform popup;ToggleClick toggle;Vector3 saved;
        internal bool Open=>popup!=null&&popup.gameObject.activeSelf&&toggle!=null&&toggle.Toggled;
        internal bool Toggle(DrawModule module,Vector2 screen)
        {
            if(owner!=module)Dispose();if(Open){Dispose();return true;}
            var hub=Hub.GetValue(module) as DrawingToolHub;var button=hub==null?null:Button.GetValue(hub) as Button;
            if(button==null||!button.isActiveAndEnabled||!button.interactable)return false;
            var panel=button.transform.Find("Box") as RectTransform;var action=button.GetComponent<ToggleClick>();if(panel==null||action==null)return false;
            owner=module;popup=panel;toggle=action;saved=popup.anchoredPosition3D;
            try
            {
                if(!toggle.Toggled)toggle.Toggle();Canvas.ForceUpdateCanvases();var canvas=popup.GetComponentInParent<Canvas>();var camera=canvas==null||canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera;
                if(RectTransformUtility.ScreenPointToWorldPointInRectangle(popup,screen,camera,out var world))popup.position+=world-popup.TransformPoint(popup.rect.center);
                // Keep the whole original selector accessible near screen edges.
                var corners=new Vector3[4];popup.GetWorldCorners(corners);Vector2 lo=RectTransformUtility.WorldToScreenPoint(camera,corners[0]),hi=lo;
                foreach(var p in corners){var q=RectTransformUtility.WorldToScreenPoint(camera,p);lo=Vector2.Min(lo,q);hi=Vector2.Max(hi,q);}
                var correction=new Vector2(Mathf.Max(0,-lo.x)-Mathf.Max(0,hi.x-Screen.width),Mathf.Max(0,-lo.y)-Mathf.Max(0,hi.y-Screen.height));
                if(RectTransformUtility.ScreenPointToWorldPointInRectangle(popup,screen+correction,camera,out var adjusted))popup.position+=adjusted-world;
                return true;
            }
            catch{Dispose();throw;}
        }
        internal void Tick(bool enabled)
        {if(owner==null)return;if(!enabled||owner!=GameAccess.Module||!GameAccess.Ready){Dispose();return;}if(!Open){if(popup!=null)popup.anchoredPosition3D=saved;owner=null;popup=null;toggle=null;}}
        public void Dispose(){try{if(toggle!=null&&toggle.Toggled)toggle.UnToggle();if(popup!=null)popup.anchoredPosition3D=saved;}finally{owner=null;popup=null;toggle=null;}}
    }
}
