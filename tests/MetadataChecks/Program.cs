using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Collections.Generic;
class Program
{
 static int Main(string[] args)
 {
  try{Verify(args);return 0;}
  catch(Exception error){Console.Error.WriteLine(error.GetType().FullName+": "+error.Message);return 1;}
 }
 static void Verify(string[] args)
 {
  string source=args[0],game=args[1],plugin=args[2],deps=args[3];var roots=new[]{game,deps,Path.GetDirectoryName(plugin)};
  AppDomain.CurrentDomain.ReflectionOnlyAssemblyResolve+=(s,e)=>{
   string file=new AssemblyName(e.Name).Name+".dll";foreach(string root in roots)if(File.Exists(Path.Combine(root,file)))return Assembly.ReflectionOnlyLoadFrom(Path.Combine(root,file));
   return Assembly.ReflectionOnlyLoad(e.Name);
  };
  var assembly=Assembly.ReflectionOnlyLoadFrom(Path.Combine(game,"Assembly-CSharp.dll"));var mod=Assembly.ReflectionOnlyLoadFrom(plugin);
  var hooks=mod.GetType("Huixing.Artist.HookMethods");var results=new List<string>();
  string text=File.ReadAllText(source);
  foreach(Match match in Regex.Matches(text,"Hook\\(typeof\\((\\w+)\\),\"([^\"]+)\"([^;]+)"))
  {
   string typeName=match.Groups[1].Value,methodName=match.Groups[2].Value;
   Type type=typeName=="TMP_Text"?Assembly.ReflectionOnlyLoadFrom(Path.Combine(game,"Unity.TextMeshPro.dll")).GetType("TMPro.TMP_Text"):assembly.GetType(typeName);
   if(type==null)throw new Exception("Type missing: "+typeName);
   var methods=type.GetMethods(BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static).Where(m=>m.Name==methodName).ToArray();
   var suffix=match.Groups[3].Value;
   if(suffix.Contains("parameters:"))
   {
    var parameters=Regex.Matches(suffix.Substring(suffix.IndexOf("parameters:",StringComparison.Ordinal)),@"typeof\((\w+)\)")
        .Cast<Match>().Select(parameter=>parameter.Groups[1].Value=="bool"?"Boolean":parameter.Groups[1].Value=="int"?"Int32":parameter.Groups[1].Value).ToArray();
    methods=methods.Where(m=>m.GetParameters().Select(p=>p.ParameterType.Name).SequenceEqual(parameters)).ToArray();
   }
   if(methods.Length!=1)throw new Exception("Expected one hook target: "+typeName+"."+methodName+", found "+methods.Length);
   foreach(Match name in Regex.Matches(match.Groups[3].Value,"\"([^\"]+)\""))
   {
    var hook=hooks.GetMethod(name.Groups[1].Value,BindingFlags.NonPublic|BindingFlags.Static);
    if(hook==null)throw new Exception("Hook missing: "+name.Groups[1].Value);
    if(hook.Name=="RouteLineSimplification")
    {
     var nativeGetter=type.GetProperty("LineRenderSimplify").GetGetMethod();
     var il=methods[0].GetMethodBody().GetILAsByteArray();
     if(!nativeGetter.IsStatic||nativeGetter.ReturnType!=typeof(float)||
        !Enumerable.Range(0,il.Length-4).Any(i=>il[i]==0x28&&BitConverter.ToInt32(il,i+1)==nativeGetter.MetadataToken))
      throw new Exception("FinishLine simplification call changed");
     continue;
    }
    foreach(var parameter in hook.GetParameters())
    {
     Type ValueType(Type t)=>t.IsByRef?t.GetElementType():t;
     if(parameter.Name=="__instance"){if(!ValueType(parameter.ParameterType).IsAssignableFrom(type))throw new Exception("Instance type mismatch: "+typeName+"/"+hook.Name);continue;}
     if(parameter.Name=="__result"){if(!methods.Any(m=>ValueType(parameter.ParameterType)==m.ReturnType))throw new Exception("Return type mismatch: "+typeName+"/"+hook.Name);continue;}
     if(parameter.Name.StartsWith("__")&&int.TryParse(parameter.Name.Substring(2),out int position))
     {
      if(!methods.Any(m=>m.GetParameters().Length>position&&ValueType(m.GetParameters()[position].ParameterType)==ValueType(parameter.ParameterType)))throw new Exception("Positional parameter type mismatch: "+typeName+"."+methodName+"/"+parameter.Name);
      continue;
     }
     if(parameter.Name.StartsWith("__"))continue;
     if(!methods.Any(m=>m.GetParameters().Any(p=>p.Name==parameter.Name)))throw new Exception("Parameter missing: "+typeName+"."+methodName+"/"+parameter.Name);
     if(!methods.Any(m=>m.GetParameters().Any(p=>p.Name==parameter.Name&&ValueType(p.ParameterType)==ValueType(parameter.ParameterType))))throw new Exception("Parameter type mismatch: "+typeName+"."+methodName+"/"+parameter.Name);
    }
   }
   results.Add(typeName+"."+methodName);
  }
  foreach(var pair in new[]{new[]{"DrawableLine","MyOnHoverTrigger","UnityEngine.EdgeCollider2D"},new[]{"DrawableShape","OnHoverTrigger","UnityEngine.PolygonCollider2D"},new[]{"DrawableDisc","MyOnHoverTrigger","UnityEngine.CircleCollider2D"},new[]{"DrawModule","BGAndTipExColor","UnityEngine.Color"},new[]{"LayerDrawModule","Layers","UnityEngine.RectTransform[]"},new[]{"ScrollBrushSize","slider","UnityEngine.UI.Slider"},new[]{"ShapeCreator","DrawModule","DrawModule"},new[]{"ShapeCreator","poly","Shapes.Polygon"},new[]{"DrawModule","DrawingToolHub","DrawingToolHub"},new[]{"DrawingToolHub","RGBSelectorButton","UnityEngine.UI.Button"},new[]{"DrawInput","LastInputMode","DrawInput+InputMode"},new[]{"DrawModule","SortingLayerForSpawnLines","DrawHelpers+SortLayerType"},new[]{"DrawModule","ShapeInProgress","DrawableShape"},new[]{"ComicDrawModule","currentActivePanelIdxFromZero","System.Nullable`1[System.Int32]"},new[]{"BattleRoyalDrawModule","hasSubmit","System.Boolean"},new[]{"BattleRoyalDrawModule","BRManager","BattleRoyalMatchManager"},new[]{"BattleRoyalMatchManager","_roundsPlayed","System.Int32"}})
  {
   var field=assembly.GetType(pair[0]).GetField(pair[1],BindingFlags.Instance|BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public);
   if(field==null||field.FieldType.ToString()!=pair[2])throw new Exception("Picker field mismatch: "+string.Join("/",pair));
  }
  if(mod.GetType("Huixing.Artist.OnlineSkins")!=null||mod.GetType("Huixing.Artist.SkinService")!=null)throw new Exception("Cancelled skin service still compiled");
  var tmpInput=Assembly.ReflectionOnlyLoadFrom(Path.Combine(game,"Unity.TextMeshPro.dll")).GetType("TMPro.TMP_InputField");
  var legacyInput=Assembly.ReflectionOnlyLoadFrom(Path.Combine(game,"UnityEngine.UI.dll")).GetType("UnityEngine.UI.InputField");
  foreach(var input in new[]{tmpInput,legacyInput})
  {var pending=input?.GetField("m_ShouldActivateNextUpdate",BindingFlags.Instance|BindingFlags.NonPublic);if(pending==null||pending.FieldType.FullName!="System.Boolean")throw new Exception("Input activation lifecycle changed: "+input?.FullName);}
  if(tmpInput.GetMethod("ForceLabelUpdate",Type.EmptyTypes)==null||tmpInput.GetProperty("shouldActivateOnSelect")?.GetSetMethod()==null)throw new Exception("TMP input initialization API changed");
  Console.WriteLine(results.Count+" production hook signatures verified by reflection-only metadata; game code not executed.");
  Console.WriteLine("TMP/legacy pending-activation fields and TMP initialization APIs verified against the actual game assemblies.");
  var urp=Assembly.ReflectionOnlyLoadFrom(Path.Combine(game,"Unity.RenderPipelines.Universal.Runtime.dll")).GetType("UnityEngine.Rendering.Universal.UniversalRenderer");foreach(string name in new[]{"opaqueLayerMask","transparentLayerMask","prepassLayerMask"})if(urp.GetProperty(name,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)==null)throw new Exception("Canvas renderer property missing: "+name);
  foreach(var pair in new[]{new[]{"DrawModule","DrawModule"},new[]{"HostedButtons","System.Collections.Generic.List`1[PaletteButton]"}})
  {
   var field=assembly.GetType("PaletteManager").GetField(pair[0],BindingFlags.Instance|BindingFlags.NonPublic);
   if(field==null||field.FieldType.ToString()!=pair[1])throw new Exception("Palette routing field mismatch: "+pair[0]);
  }
  if(assembly.GetType("PaletteButton").GetMethod("Click",Type.EmptyTypes)==null)throw new Exception("Native palette Click missing");
  const BindingFlags nativeInstance=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
  var drawModule=assembly.GetType("DrawModule");
  var inkParent=drawModule.GetProperty("LineParent",nativeInstance)?.GetGetMethod(true);
  if(inkParent==null||!inkParent.IsVirtual||inkParent.ReturnType.FullName!="UnityEngine.RectTransform")
   throw new Exception("Native drawable parent accessor changed");
  foreach(var target in new[]{new[]{"CreateNewLine"},new[]{"CreateNewShape","UnityEngine.Vector2"},new[]{"CreateNewFill","UnityEngine.Vector2"},new[]{"FinishLine","System.Boolean"},new[]{"TrackLineUpdateAndForward","DrawableElement","UnityEngine.Color","UnityEngine.Color"}})
   if(drawModule.GetMethods(nativeInstance).Count(m=>m.Name==target[0]&&m.ReturnType==typeof(void)&&m.GetParameters().Select(p=>p.ParameterType.FullName).SequenceEqual(target.Skip(1)))!=1)
    throw new Exception("Native drawing signature changed: "+target[0]);
  var selected=drawModule.GetProperty("SelectedLayer");
  if(selected==null||selected.PropertyType!=typeof(int)||selected.GetSetMethod(true)==null)throw new Exception("Native selected-layer setter missing");
  var index=assembly.GetType("SyncDrawModule").GetField("CurrentLines",BindingFlags.Instance|BindingFlags.NonPublic);
  if(index==null||!index.FieldType.IsGenericType||index.FieldType.GetGenericArguments()[1].Name!="DrawableElement")throw new Exception("Sync line index changed");
  foreach(string mode in new[]{"ChainRoundManager","SyncRoundManager","MLRoundManager","ComicRoundManager"})
  {
   var type=assembly.GetType(mode);PropertyInfo count=null;
   while(type!=null&&count==null){count=type.GetProperty("CurrentRegisteredPlayers",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.DeclaredOnly);type=type.BaseType;}
   if(count==null||count.PropertyType!=typeof(int))throw new Exception("Round player-count API changed: "+mode);
  }
  foreach(string player in new[]{"ChainDGPlayer","SyncDGPlayer","MLDGPlayer","ComicDGPlayer"})
   if(assembly.GetType(player).GetMethod("TryGenDrawingId",new[]{typeof(int).MakeByRefType()})==null)throw new Exception("Drawing identity API changed: "+player);
  Console.WriteLine("Native layer setter, Sync index, 4 round player counts and 4 drawing identity methods verified.");
  Console.WriteLine("17 picker/brush/palette/mode/live-shape fields, 2 palette-routing fields, native palette Click and 3 canvas-render properties verified; cancelled skin services absent.");
 }
}
