using System.Collections.Generic;
using HarmonyLib;
using UnityEngine.UI;
namespace Huixing.Artist
{
    internal static class BrushRange
    {
        static readonly System.Reflection.FieldInfo SliderField=AccessTools.Field(typeof(ScrollBrushSize),"slider");
        static readonly Dictionary<Slider,Range> originals=new Dictionary<Slider,Range>();
        struct Range{internal float Min,Max;}
        internal static void Apply(ScrollBrushSize scroll,bool enabled)
        {
            var slider=SliderField?.GetValue(scroll) as Slider;if(slider==null)return;
            if(enabled)
            {
                if(originals.ContainsKey(slider))return;
                originals[slider]=new Range{Min=slider.minValue,Max=slider.maxValue};
                slider.minValue=1;slider.maxValue=99;slider.SetValueWithoutNotify(DrawModule.BrushSize.Value);
            }
            else if(originals.TryGetValue(slider,out var range))
            {slider.minValue=range.Min;slider.maxValue=range.Max;originals.Remove(slider);}
        }
        internal static void Restore(){foreach(var pair in originals)if(pair.Key!=null){pair.Key.minValue=pair.Value.Min;pair.Key.maxValue=pair.Value.Max;}originals.Clear();}
    }
}
