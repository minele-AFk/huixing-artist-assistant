using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
namespace Huixing.ArtistLauncher
{
    internal static class Installer
    {
        internal const string AssemblyHash="8D2A8BCBD18E38E82A7D8B15FC68B13E0BF0FC8FDBBA509DD493A8CC09D2C77E";
        internal static string Hash(string path){using(var file=File.OpenRead(path))using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(file)).Replace("-","");}
        internal static string Data=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"HuixingArtist");
        internal static string ValidateGame(string path)
        {
            path=Path.GetFullPath(path.Trim().Trim('"'));
            if(!File.Exists(Path.Combine(path,"Draw&Guess.exe"))&&File.Exists(Path.Combine(path,"beta","Draw&Guess.exe")))path=Path.Combine(path,"beta");
            if(!File.Exists(Path.Combine(path,"Draw&Guess.exe")))throw new InvalidDataException("所选目录内没有 Draw&Guess.exe。请从 Steam 浏览本地文件后选择真正的 EXE 所在目录。");
            string assembly=Path.Combine(path,"Draw&Guess_Data","Managed","Assembly-CSharp.dll");
            if(!File.Exists(assembly)||Hash(assembly)!=AssemblyHash)throw new InvalidDataException("游戏版本尚未适配。本版只支持已核对的 build27319466，不会写入其他版本。");
            for(var dir=new DirectoryInfo(path);dir!=null;dir=dir.Parent)if((dir.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("游戏路径包含重解析点，请使用实际游戏目录");
            return path;
        }
        internal static void EnsureStopped()
        {if(Process.GetProcessesByName("Draw&Guess").Length>0)throw new IOException("游戏仍在运行。请保存作品并完全退出游戏，之后再次点击安装。不会自动结束游戏。");}
        internal static List<string> Plan(string game,string payload)
        {
            var list=new List<string>();bool existing=File.Exists(Path.Combine(game,"BepInEx","core","BepInEx.dll"));
            if(existing)
            {
                var version=System.Reflection.AssemblyName.GetAssemblyName(Path.Combine(game,"BepInEx","core","BepInEx.dll")).Version;
                if(version.Major!=5)throw new IOException("已有 BepInEx 不是第5代，请先核对其他框架兼容性");
                var missing=RequiredLoaderFiles(payload).Where(relative=>!File.Exists(Path.Combine(game,relative))).ToArray();
                if(missing.Length>0)
                {
                    if(Hash(Path.Combine(game,"BepInEx","core","BepInEx.dll"))!=Hash(Path.Combine(payload,"BepInEx","core","BepInEx.dll")))
                        throw new IOException("现有其他版本加载框架缺少文件，请先修复对应框架");
                    list.AddRange(missing);
                }
            }
            else
            {
                foreach(string path in Directory.GetFiles(payload,"*",SearchOption.AllDirectories))
                {
                    string relative=path.Substring(payload.Length).TrimStart(Path.DirectorySeparatorChar);
                    if(relative.StartsWith("BepInEx\\plugins\\",StringComparison.OrdinalIgnoreCase))continue;
                    string target=Path.Combine(game,relative);
                    if(File.Exists(target)&&Hash(target)!=Hash(path))throw new IOException("存在其他框架/配置冲突："+relative+"。请先另存备份并核对，不直接覆盖。");
                    if(!File.Exists(target))list.Add(relative);
                }
            }
            foreach(string name in new[]{"Clipper2Lib.dll","Huixing.Geometry.dll","Huixing.ArtistAssistant.dll"})list.Add("BepInEx\\plugins\\HuixingArtist\\"+name);
            foreach(string relative in list)
            {
                string target=Path.GetFullPath(Path.Combine(game,relative));
                if(!target.StartsWith(game.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase))throw new IOException("目标路径超出游戏目录");
                var dir=new DirectoryInfo(Path.GetDirectoryName(target));while(dir!=null&&dir.FullName.StartsWith(game,StringComparison.OrdinalIgnoreCase))
                {if(dir.Exists&&(dir.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("目标目录包含重解析点");dir=dir.Parent;}
                if(File.Exists(target)&&(File.GetAttributes(target)&FileAttributes.ReparsePoint)!=0)throw new IOException("目标文件是重解析点");
            }
            return list;
        }
        internal static string Install(string game,string payload)
        {
            game=ValidateGame(game);EnsureStopped();payload=Path.GetFullPath(payload);var list=Plan(game,payload);
            return Apply(game,payload,list);
        }
        internal static bool InstalledMatches(string game,string payload)
        {
            if(RequiredLoaderFiles(payload).Any(relative=>!File.Exists(Path.Combine(game,relative))))return false;
            foreach(string name in new[]{"Clipper2Lib.dll","Huixing.Geometry.dll","Huixing.ArtistAssistant.dll"})
            {
                string relative=Path.Combine("BepInEx","plugins","HuixingArtist",name),source=Path.Combine(payload,relative),target=Path.Combine(game,relative);
                if(!File.Exists(source)||!File.Exists(target)||Hash(source)!=Hash(target))return false;
            }
            return true;
        }
        internal static List<string> PlanRepair(string game,string payload)
        {
            var list=new List<string>();
            var names=RequiredLoaderFiles(payload);
            foreach(string name in names)
            {
                string source=Path.Combine(payload,name),target=Path.Combine(game,name);if(!File.Exists(source))throw new IOException("缺少加载器文件："+name);
                if(File.Exists(target)&&(File.GetAttributes(target)&FileAttributes.ReparsePoint)!=0)throw new IOException("修复目标是重解析点");
                for(var dir=new DirectoryInfo(Path.GetDirectoryName(target));dir!=null&&dir.FullName.StartsWith(game,StringComparison.OrdinalIgnoreCase);dir=dir.Parent)if(dir.Exists&&(dir.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("修复目录包含重解析点");
                if(!File.Exists(target)||Hash(target)!=Hash(source))list.Add(name);
            }
            return list;
        }
        internal static List<string> RequiredLoaderFiles(string payload)
        {
            var names=new List<string>{"winhttp.dll","doorstop_config.ini"};string core=Path.Combine(payload,"BepInEx","core");
            if(!Directory.Exists(core)||!File.Exists(Path.Combine(core,"BepInEx.dll"))||!File.Exists(Path.Combine(core,"0Harmony.dll")))throw new IOException("发行目录缺少完整加载器");
            names.AddRange(Directory.GetFiles(core,"*.dll").Select(f=>Path.Combine("BepInEx","core",Path.GetFileName(f))));
            return names;
        }
        internal static string Repair(string game,string payload)
        {game=ValidateGame(game);EnsureStopped();payload=Path.GetFullPath(payload);var list=PlanRepair(game,payload);return list.Count==0?"加载器文件完整，无需修复。":Apply(game,payload,list);}
        static string Apply(string game,string payload,List<string> list)
        {
            string backup=Path.Combine(Data,"backups",DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));Directory.CreateDirectory(backup);
            foreach(var relative in list)
            {
                string target=Path.Combine(game,relative),source=Path.Combine(payload,relative);
                if(!File.Exists(source))throw new FileNotFoundException("发行目录缺少文件："+relative);
                if(File.Exists(target)){string copy=Path.Combine(backup,relative);Directory.CreateDirectory(Path.GetDirectoryName(copy));File.Copy(target,copy);if(Hash(copy)!=Hash(target))throw new IOException("备份哈希核验失败");}
            }
            EnsureStopped();var written=new List<string>();
            foreach(var relative in list)
            {
                EnsureStopped();
                string source=Path.Combine(payload,relative),target=Path.Combine(game,relative);Directory.CreateDirectory(Path.GetDirectoryName(target));
                string temp=target+"."+Guid.NewGuid().ToString("N")+".new";File.Copy(source,temp);
                if(Hash(source)!=Hash(temp))throw new IOException("写入暂存文件核验失败");
                if(File.Exists(target))File.Replace(temp,target,null);else File.Move(temp,target);
                if(Hash(target)!=Hash(source))throw new IOException("安装核验失败："+relative);written.Add(relative);
            }
            File.WriteAllLines(Path.Combine(backup,"安装记录.txt"),new[]{"目标："+game,"时间："+DateTime.Now.ToString("O"),"已备份旧版绘星画师助手；没有改动原自动绘画插件。"}.Concat(written));
            return "安装成功。文件逐一核验通过。备份/记录："+backup;
        }
        internal static string FindGame()
        {
            var libraries=new List<string>();
            try{var path=Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath",null) as string;if(path!=null)libraries.Add(path);}catch{}
            foreach(string root in libraries.ToArray())
            {
                string file=Path.Combine(root,"steamapps","libraryfolders.vdf");if(!File.Exists(file))continue;
                foreach(Match match in Regex.Matches(File.ReadAllText(file),"\"path\"\\s*\"([^\"]+)\""))libraries.Add(match.Groups[1].Value.Replace("\\\\","\\"));
            }
            foreach(string root in libraries.Distinct())
            {string folder=Path.Combine(root,"steamapps","common","Draw & Guess");if(File.Exists(Path.Combine(folder,"beta","Draw&Guess.exe")))return Path.Combine(folder,"beta");if(File.Exists(Path.Combine(folder,"Draw&Guess.exe")))return folder;}
            return "";
        }
        internal static string SteamId(string game)
        {
            var directory=new DirectoryInfo(game);while(directory!=null&&directory.Name!="steamapps")directory=directory.Parent;
            if(directory==null)throw new IOException("没有找到 Steam 安装清单，请从 Steam 手动启动游戏");
            foreach(string file in Directory.GetFiles(directory.FullName,"appmanifest_*.acf"))
            {
                string text=File.ReadAllText(file);var install=Regex.Match(text,"\"installdir\"\\s*\"([^\"]+)\"");
                if(install.Success&&install.Groups[1].Value.Equals("Draw & Guess",StringComparison.OrdinalIgnoreCase))
                {var id=Regex.Match(text,"\"appid\"\\s*\"([0-9]+)\"");if(id.Success)return id.Groups[1].Value;}
            }
            throw new IOException("没有找到对应游戏清单，请从 Steam 手动启动");
        }
    }
}
