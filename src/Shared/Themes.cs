using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
namespace Huixing.Artist
{
    public sealed class Theme
    {
        public string Name="自定义",Background="#403257",Text="#F1ECFA",Accent="#B59BEA",Cursor="";
        public static Theme Load(string path)
        {
            if(new FileInfo(path).Length>32768)throw new InvalidDataException("皮肤配置太大");
            var result=new Theme();var values=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            foreach(string raw in File.ReadAllLines(path))
            {string line=raw.Trim();if(line.Length==0||line[0]=='#'||line[0]==';'||line[0]=='[')continue;int split=line.IndexOf('=');if(split>0)values[line.Substring(0,split).Trim()]=line.Substring(split+1).Trim();}
            Action<string,Action<string>> apply=(name,set)=>{if(values.ContainsKey(name))set(values[name]);};
            apply("name",v=>result.Name=v);apply("background",v=>result.Background=v);apply("text",v=>result.Text=v);apply("accent",v=>result.Accent=v);apply("cursor",v=>result.Cursor=v);
            foreach(string color in new[]{result.Background,result.Text,result.Accent})if(color.Length!=7&&color.Length!=9||!color.StartsWith("#")||!color.Substring(1).All(Uri.IsHexDigit))throw new InvalidDataException("皮肤颜色需要 #RRGGBB 或 #RRGGBBAA");
            if(result.Cursor!="")
            {
                string root=Path.GetFullPath(Path.GetDirectoryName(path))+Path.DirectorySeparatorChar;
                string cursor=Path.GetFullPath(Path.Combine(root,result.Cursor));
                if(!cursor.StartsWith(root,StringComparison.OrdinalIgnoreCase)||Path.GetExtension(cursor).ToLowerInvariant()!=".png"||!File.Exists(cursor)||(File.GetAttributes(cursor)&FileAttributes.ReparsePoint)!=0||new FileInfo(cursor).Length>1024*1024)throw new InvalidDataException("光标图片必须为皮肤目录内不超过1MB的PNG");
                byte[] header=File.ReadAllBytes(cursor);if(header.Length<24||header[0]!=137||header[1]!=80||header[2]!=78||header[3]!=71)throw new InvalidDataException("光标不是 PNG 图片");
                Func<int,int> dimension=i=>(header[i]<<24)|(header[i+1]<<16)|(header[i+2]<<8)|header[i+3];
                if(dimension(16)<1||dimension(20)<1||dimension(16)>128||dimension(20)>128)throw new InvalidDataException("光标图片最大128×128");
                result.Cursor=cursor;
            }
            return result;
        }
    }
}
