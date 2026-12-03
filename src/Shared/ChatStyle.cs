using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
namespace Huixing.Artist
{
    public static class ChatStyle
    {
        static readonly string[][] Palettes={new[]{"F18BA8","F5C26B","A2D7A0","8DC7F1","BC9CEE"},new[]{"77C3DE","99D9DD","C0E9EB"},new[]{"EE9CC6","C6A1E8","9B9CE3"},new[]{"F4A261","E9C46A","F7DF9E"},new[]{"E4AEC9","B7C9E2","C9E3C1"},new[]{"BC6C45","DDA15E","A3B18A"},new[]{"E35DF4","57C7FF","72F5D0"}};
        static readonly string[] Names={"rainbow","north","sakura","sun","candy","retro","neon"};
        public const int MessageBudget=200;
        public static string Format(string text,Settings s,int sequence,int budget=MessageBudget)
        {
            if(!s.StyledChat)return text;
            // Count text elements, preserving emoji/surrogates. Never truncate markup.
            var enumerator=StringInfo.GetTextElementEnumerator(text??"");var elements=new List<string>();
            while(enumerator.MoveNext())elements.Add((string)enumerator.Current);
            string prefix="",suffix="";Action<string,string> wrap=(a,b)=>{prefix+=a;suffix=b+suffix;};
            if(s.CustomSize)wrap("<size="+s.TextSize+">","</size>");if(s.Bold)wrap("<b>","</b>");if(s.Italic)wrap("<i>","</i>");
            if(s.Underline)wrap("<u>","</u>");if(s.Strike)wrap("<s>","</s>");if(s.Highlight)wrap("<mark="+s.HighlightColor+">","</mark>");
            if(s.StretchText)wrap("<width="+s.TextWidth+"%>","</width>");if(s.Rotate&&!s.RandomRotate)wrap("<rotate="+s.TextRotation+">","</rotate>");
            if(prefix.Length+suffix.Length>budget)return "";
            var result=new StringBuilder(prefix);int palette=Array.IndexOf(Names,s.ChatPalette);if(s.ChatPalette=="cycle")palette=(int)((uint)sequence%7);
            var colors=Palettes[Math.Max(0,palette)];int group=Math.Max(1,(elements.Count+colors.Length-1)/colors.Length);
            string openColor=null;
            for(int i=0;i<elements.Count;i++)
            {
                string part=Escape(elements[i]),color=null;
                if(s.ChatPalette=="fixed")color=s.FixedColor.TrimStart('#');else if(s.ChatPalette=="rotate")color=Palettes[0][(uint)sequence%5];
                else if(s.ChatPalette=="random")color=Palettes[0][(int)((uint)(i*1103515245+sequence*12345)%5)];else if(s.ChatPalette!="default")color=colors[(i/group)%colors.Length];
                if(s.Rotate&&s.RandomRotate)part="<rotate="+((int)((uint)(i*17+sequence*7)%37)-18)+">"+part+"</rotate>";
                string transition=color==openColor?"":(openColor==null?"":"</color>")+(color==null?"":"<color=#"+color+">");
                if(result.Length+transition.Length+part.Length+(color==null?0:8)+suffix.Length>budget)break;
                result.Append(transition).Append(part);openColor=color;
            }
            if(openColor!=null)result.Append("</color>");
            return result.Append(suffix).ToString();
        }
        public static string Escape(string t)=>t.Replace("&","&amp;").Replace("<","&lt;").Replace(">","&gt;");
        public static int MaximumCharacters(Settings settings,int budget=MessageBudget)
        {
            if(!settings.StyledChat)return budget;
            for(int count=1;count<=budget;count++)
            {string result=Format(new string('字',count),settings,0,budget);if(result.Count(c=>c=='字')<count)return count-1;}
            return budget;
        }
    }
}
