using System.Collections.Generic;
using HarmonyLib;
using UnityEngine.UI;
namespace Huixing.Artist
{
    internal static class BrushRange
    {
        static readonly System.Reflection.FieldInfo SliderField=AccessTools.Field(typeof(ScrollBrushSize),"slider");
        static readonly Dictionary<Slider,Range> originals=new Dictionary<Slider,Range>();
        static readonly HashSet<Slider> sliders=new HashSet<Slider>();
        static bool syncing;
        struct Range{internal float Min,Max;}
        internal static void Apply(ScrollBrushSize scroll,bool enabled)
        {
            var slider=SliderField?.GetValue(scroll) as Slider;if(slider==null)return;sliders.Add(slider);
            int size=DrawModule.BrushSize.Value;
            if(enabled)
            {
                if(!originals.ContainsKey(slider))
                {originals[slider]=new Range{Min=slider.minValue,Max=slider.maxValue};slider.minValue=1;slider.maxValue=99;}
            }
            else if(originals.TryGetValue(slider,out var range))
            {
                slider.minValue=range.Min;slider.maxValue=range.Max;
                originals.Remove(slider);
            }
            if(enabled)SyncOne(slider,size);
        }
        static void SyncOne(Slider slider,int size)
        {
            // Notify native listeners: they refresh the numeral and brush-tip
            // preview as well as the preference. Never feed a clamped value
            // back into the real preference when the feature is disabled.
            if(size>=slider.minValue&&size<=slider.maxValue&&slider.value!=size)slider.value=size;
        }
        internal static void Sync(int size)
        {
            if(syncing)return;syncing=true;
            try{sliders.RemoveWhere(slider=>slider==null);foreach(var slider in sliders)SyncOne(slider,size);}
            finally{syncing=false;}
        }
        internal static void PrepareAuto()
        {
            // Automatic foreground color changes happen outside the native
            // slider callback. Register the active native control first so
            // the temporary value and its restoration both reach the numeral
            // and brush-tip preview.
            foreach(var scroll in UnityEngine.Object.FindObjectsByType<ScrollBrushSize>(UnityEngine.FindObjectsSortMode.None))
                if(scroll!=null&&scroll.isActiveAndEnabled)Apply(scroll,true);
        }
        internal static int Remember()=>DrawModule.BrushSize.Value;
        internal static void RestoreSize(int size)
        {
            if(DrawModule.BrushSize.Value==size)return;
            DrawModule.BrushSize.Value=size;
            Sync(size);
        }
        internal static void Restore(){foreach(var pair in originals)if(pair.Key!=null){pair.Key.minValue=pair.Value.Min;pair.Key.maxValue=pair.Value.Max;}originals.Clear();sliders.Clear();}
    }
}
