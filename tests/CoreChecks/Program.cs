using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Huixing.Artist;
using Huixing.ArtistLauncher;
class Program
{
 static readonly List<string> passed=new List<string>();
 static void Check(bool v,string label){if(!v)throw new Exception(label);passed.Add(label);}
 static void Reject(Action action,string label){bool caught=false;try{action();}catch{caught=true;}Check(caught,label);}
 static void Main(string[] args)
 {
  string reportRoot=Path.GetFullPath(args[0]);string root=Path.Combine(reportRoot,Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
  var settings=new Settings();settings.BrushSlots=new[]{-1,50,200};settings.Smoothing=float.NaN;settings.TextSize=300;settings.DefaultLayer=80;settings.Keys.Clear();settings.Validate();
  Check(settings.BrushSlots.SequenceEqual(new[]{1,50,99})&&settings.Smoothing==0&&settings.TextSize==200&&settings.DefaultLayer==2&&settings.Keys.Count==11,"settings clamp invalid ranges and restore missing keys");
  settings.Theme="旧自定义皮肤";settings.Validate();Check(settings.Theme=="星夜","cancelled custom skin selection migrates to built-in theme");
  settings.Keys["picker"]=null;settings.Keys["straight"]="99999";settings.Keys["unknown"]="Q";settings.Validate();Check(settings.Keys["picker"]=="G"&&settings.Keys["straight"]=="LeftShift"&&!settings.Keys.ContainsKey("unknown"),"null numeric and unknown shortcut settings cannot break input loop");
  settings.Schema=900;Reject(settings.Validate,"future schema rejected");settings.Schema=1;
  string path=Path.Combine(root,"settings.json");Storage.Write(path,settings);settings.TextSize=30;Storage.Write(path,settings);
  Check(Storage.Read<Settings>(path).TextSize==30&&!Directory.GetFiles(root,"*.tmp").Any(),"atomic write replaces existing settings and leaves no temporary file");
  File.WriteAllText(path,"{broken");Reject(()=>Storage.Read<Settings>(path),"malformed settings rejected");
  File.WriteAllText(path,"123456789");Reject(()=>Storage.Read<Settings>(path,2),"oversized settings rejected before parse");
  var s=new Settings{StyledChat=true,Bold=true,Rotate=true,RandomRotate=true,Highlight=true,StretchText=true,CustomSize=true};
  string styled=ChatStyle.Format(string.Concat(Enumerable.Repeat("你好😀<script>",100)),s,3);
  Check(styled.Length<=512&&!styled.Contains("<script>")&&!HasBrokenSurrogate(styled),"chat budget includes complete tags, escapes markup and preserves emoji");
  Check(Regex.Matches(styled,"<color=").Count==Regex.Matches(styled,"</color>").Count&&styled.EndsWith("</size>"),"truncated styled chat has balanced wrappers");
  s.StyledChat=false;Check(ChatStyle.Format("<原文>",s,0)=="<原文>","chat master switch preserves original message");
  var fixedStyle=new Settings{StyledChat=true,ChatPalette="fixed"};string forty=ChatStyle.Format(new string('字',40),fixedStyle,0);Check(forty.Count(c=>c=='字')==40&&Regex.Matches(forty,"<color=").Count==1&&forty.Length<=200,"adjacent fixed-color text shares one tag and preserves forty characters");
  var plainStyle=new Settings{StyledChat=true,ChatPalette="default"};Check(ChatStyle.Format(new string('字',300),plainStyle,0).Length==200,"styled chat uses reference-compatible 200-unit budget");
  Check(ChatStyle.Format("测试",fixedStyle,int.MinValue).Length<=200&&ChatStyle.Format("测试",new Settings{StyledChat=true,ChatPalette="rotate"},int.MinValue).Length<=200,"palette sequence overflow does not crash chat formatting");
  Check(ChatStyle.Format("abc",new Settings{StyledChat=true,Bold=true},0,2)=="","too-small chat budget never emits dangling wrappers");
  foreach(string mode in new[]{"default","fixed","rotate","rainbow","north","sakura","sun","candy","retro","neon","cycle","random"})
  {s.StyledChat=true;s.ChatPalette=mode;Check(ChatStyle.Format("一起画星空😀",s,2).Length<=512,"palette mode "+mode+" fits transport budget");}
  var sample=new[]{new Sample(0,0,.2),new Sample(1,0,1),new Sample(1,1,.5)};
  var outline=StrokeGeometry.Outline(sample,.1,1,.1,true,true,true);
  Check(outline.Count>6&&outline.All(p=>double.IsFinite(p.X)&&double.IsFinite(p.Y)),"pressure outline includes caps with finite geometry");
  Check(outline.Any(p=>p.X>1)&&outline.Any(p=>p.Y<0),"pressure outline spans both sides of the stroke");
  Check(StrokeGeometry.Outline(new[]{new Sample(0,0),new Sample(0,0)},1,1,.1,true,true,true).Count==0,"duplicate single-point pressure stroke does not produce invalid polygon");
  var ends=new[]{new Sample(0,0),new Sample(1,0),new Sample(1.02,0),new Sample(2,0)};
  var gaps=StrokeGeometry.CloseGaps(ends,.03);Check(gaps.Count==1&&gaps[0].Item1==1&&gaps[0].Item2==2,"only short gap between distinct strokes is closed");
  Check(StrokeGeometry.CloseGaps(ends,0).Count==0&&StrokeGeometry.CloseGaps(ends,.01).Count==0,"zero and small gap tolerance preserve intentional opening");
  var themePath=Path.Combine(root,"skin.ini");File.WriteAllText(themePath,"name=自己的星空\nbackground=#102030\ntext=#ffffff\naccent=#aabbcc");Check(Theme.Load(themePath).Name=="自己的星空","local skin colors and Unicode name load");
  File.WriteAllText(themePath,"background=bad");Reject(()=>Theme.Load(themePath),"invalid skin color rejected");
  File.WriteAllText(Path.Combine(root,"outside.png"),"fake");Directory.CreateDirectory(Path.Combine(root,"theme"));File.WriteAllText(Path.Combine(root,"theme","skin.ini"),"cursor=../outside.png");Reject(()=>Theme.Load(Path.Combine(root,"theme","skin.ini")),"skin cursor cannot escape theme directory");
  string game=Path.Combine(root,"synthetic-game"),payload=Path.Combine(root,"payload");Directory.CreateDirectory(game);Directory.CreateDirectory(payload);File.WriteAllText(Path.Combine(payload,"winhttp.dll"),"own-loader");
  var plan=Installer.Plan(game,payload);Check(plan.Contains("winhttp.dll")&&plan.Last().EndsWith("Huixing.ArtistAssistant.dll"),"fresh-install plan includes loader and independent assistant DLL");
  File.WriteAllText(Path.Combine(game,"winhttp.dll"),"other-framework");Reject(()=>Installer.Plan(game,payload),"installer refuses existing conflicting framework file");
  Reject(()=>Installer.ValidateGame(game),"installer rejects wrong game location without modifying files");
  Check(File.ReadAllText(Path.Combine(game,"winhttp.dll"))=="other-framework","read-only install checks preserve conflicting file");
  var payloadCore=Path.Combine(payload,"BepInEx","core");Directory.CreateDirectory(payloadCore);File.WriteAllText(Path.Combine(payloadCore,"BepInEx.dll"),"loader-fixture");File.WriteAllText(Path.Combine(payloadCore,"0Harmony.dll"),"harmony-fixture");File.WriteAllText(Path.Combine(payload,"doorstop_config.ini"),"loader-enabled");
  var repair=Installer.PlanRepair(game,payload);Check(repair.Contains("winhttp.dll")&&repair.Contains(Path.Combine("BepInEx","core","0Harmony.dll"))&&!repair.Any(f=>f.Contains("plugins")),"repair plan includes loader dependencies and excludes plugin folders");Check(File.ReadAllText(Path.Combine(game,"winhttp.dll"))=="other-framework","repair planning never changes existing framework files before user confirmation");
  Check(!Installer.InstalledMatches(game,payload),"lazy start detects missing assistant and dependencies");
  foreach(string name in new[]{"Clipper2Lib.dll","Huixing.Geometry.dll","Huixing.ArtistAssistant.dll"}){string relative=Path.Combine("BepInEx","plugins","HuixingArtist",name);Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(payload,relative)));Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(game,relative)));File.WriteAllText(Path.Combine(payload,relative),name);File.WriteAllText(Path.Combine(game,relative),name);}
  foreach(string name in new[]{"winhttp.dll","doorstop_config.ini",Path.Combine("BepInEx","core","BepInEx.dll"),Path.Combine("BepInEx","core","0Harmony.dll")})
  {foreach(string folder in new[]{game,payload}){string target=Path.Combine(folder,name);Directory.CreateDirectory(Path.GetDirectoryName(target));File.WriteAllText(target,"loader-fixture");}}
  Check(Installer.InstalledMatches(game,payload),"lazy start skips reinstall only when plugin hashes and required loading files match");
  File.Delete(Path.Combine(game,"winhttp.dll"));Check(!Installer.InstalledMatches(game,payload),"missing loader entry prevents incorrectly skipping reinstall");
  Check(Installer.PlanRepair(game,payload).SequenceEqual(new[]{"winhttp.dll"}),"loader repair identifies only the missing entry and preserves existing framework");
  File.WriteAllText(Path.Combine(game,"winhttp.dll"),"loader-fixture");
  File.WriteAllText(Path.Combine(game,"BepInEx","plugins","HuixingArtist","Huixing.Geometry.dll"),"old-dependency");Check(!Installer.InstalledMatches(game,payload),"one changed dependency requires full update rather than launching a mixed set");
  Check(InteractionPolicy.ContinueOnReconnect(true,true,false,true,true,false,true,true,false),"non-host connected drawing can continue while another player reconnects");
  Check(!InteractionPolicy.ContinueOnReconnect(true,true,false,true,true,true,true,true,false),"host reconnect wait is preserved");
  Check(!InteractionPolicy.ContinueOnReconnect(true,true,false,true,true,false,false,true,false),"own disconnection is never ignored");
  Check(!InteractionPolicy.ContinueOnReconnect(true,true,false,true,true,false,true,true,true),"manual pause is never ignored");
  Check(!InteractionPolicy.ContinueOnReconnect(true,true,true,true,true,false,true,true,false),"automatic drawing prevents manual reconnect override");
  Check(!InteractionPolicy.ContinueOnReconnect(true,true,false,false,true,false,true,true,false),"unsupported mode prevents reconnect override");
  Check(InteractionPolicy.CanReplay(true,"chain:normal","chain:normal",false,true),"editable matching chain mode permits snapshot replay");
  Check(!InteractionPolicy.CanReplay(true,"tea","tea",false,false),"shared tea canvas is capture-only");
  Check(!InteractionPolicy.CanReplay(true,"chain","sketchbook",false,true),"cross-mode snapshot replay is rejected");
  Check(!InteractionPolicy.CanReplay(false,"sketchbook","sketchbook",true,false),"submitted or noneditable canvas rejects replay");
  var keys=new ShortcutBuffer();keys.Observe("F6",true,false,false);keys.Observe("F6",false,false,false);keys.BeginFrame();
  Check(keys.Down("F6"),"same-update key press and release survives until a game frame");keys.BeginFrame();Check(!keys.Down("F6"),"key edge is consumed once and never repeats on the next frame");
  keys.Observe("J",true,true,false);keys.Observe("J",true,true,false);keys.BeginFrame();Check(keys.Down("Ctrl+J")&&keys.Frame.Length==1,"held-key events deduplicate and preserve modifier at press");
  keys.Observe("J",false,false,false);keys.Observe("J",true,false,false);keys.BeginFrame();Check(keys.Down("J")&&!keys.Down("Ctrl+J"),"release permits a new unmodified press");
  keys.Observe("RightArrow",true,false,true);keys.BeginFrame();Check(keys.Down("Shift+RightArrow")&&!keys.Down("Ctrl+RightArrow"),"shortcut matching respects required modifier");
  keys.Clear();keys.BeginFrame();Check(keys.Frame.Length==0,"input reset clears pending and held keys");
  keys.Observe("LeftCtrl",true,true,false);keys.Observe("J",true,true,false);keys.Observe("J",false,true,false);keys.Observe("LeftCtrl",false,false,false);keys.BeginFrame();
  Check(keys.ForRecording(false).Key=="J"&&keys.ForRecording(true).Key=="J","same-frame modifier press cannot swallow shortcut recording main key");
  Check(keys.ControlFor("J"),"brush slot save remembers Ctrl at key press after fast physical release");
  File.WriteAllText(Path.Combine(reportRoot,"report.json"),System.Text.Json.JsonSerializer.Serialize(new{ok=true,checks=passed,game_loaded=false,gui_opened=false,os_input=false},new System.Text.Json.JsonSerializerOptions{WriteIndented=true}));
  Console.WriteLine(passed.Count+" checks passed; no game/GUI/input operations.");
 }
 static bool HasBrokenSurrogate(string text){for(int i=0;i<text.Length;i++)if(char.IsHighSurrogate(text[i])){if(i+1>=text.Length||!char.IsLowSurrogate(text[++i]))return true;}else if(char.IsLowSurrogate(text[i]))return true;return false;}
}
