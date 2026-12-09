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
   if(methods.Length==0)throw new Exception("Method missing: "+typeName+"."+methodName);
   foreach(Match name in Regex.Matches(match.Groups[3].Value,"\"([^\"]+)\""))
   {
    var hook=hooks.GetMethod(name.Groups[1].Value,BindingFlags.NonPublic|BindingFlags.Static);
    if(hook==null)throw new Exception("Hook missing: "+name.Groups[1].Value);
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
  foreach(var pair in new[]{new[]{"DrawableLine","MyOnHoverTrigger","UnityEngine.EdgeCollider2D"},new[]{"DrawableShape","OnHoverTrigger","UnityEngine.PolygonCollider2D"},new[]{"DrawableDisc","MyOnHoverTrigger","UnityEngine.CircleCollider2D"},new[]{"DrawModule","BackgroundColor","UnityEngine.Color"},new[]{"LayerDrawModule","Layers","UnityEngine.RectTransform[]"},new[]{"ScrollBrushSize","slider","UnityEngine.UI.Slider"},new[]{"ShapeCreator","DrawModule","DrawModule"},new[]{"ShapeCreator","poly","Shapes.Polygon"},new[]{"DrawModule","DrawingToolHub","DrawingToolHub"},new[]{"DrawingToolHub","RGBSelectorButton","UnityEngine.UI.Button"},new[]{"DrawInput","LastInputMode","DrawInput+InputMode"},new[]{"DrawModule","SortingLayerForSpawnLines","DrawHelpers+SortLayerType"},new[]{"DrawModule","ShapeInProgress","DrawableShape"}})
  {
   var field=assembly.GetType(pair[0]).GetField(pair[1],BindingFlags.Instance|BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public);
   if(field==null||field.FieldType.FullName!=pair[2])throw new Exception("Picker field mismatch: "+string.Join("/",pair));
  }
  if(mod.GetType("Huixing.Artist.OnlineSkins")!=null||mod.GetType("Huixing.Artist.SkinService")!=null)throw new Exception("Cancelled skin service still compiled");
  Console.WriteLine(results.Count+" production hook signatures verified by reflection-only metadata; game code not executed.");
  var urp=Assembly.ReflectionOnlyLoadFrom(Path.Combine(game,"Unity.RenderPipelines.Universal.Runtime.dll")).GetType("UnityEngine.Rendering.Universal.UniversalRenderer");foreach(string name in new[]{"opaqueLayerMask","transparentLayerMask","prepassLayerMask"})if(urp.GetProperty(name,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)==null)throw new Exception("Canvas renderer property missing: "+name);
  foreach(var pair in new[]{new[]{"DrawModule","DrawModule"},new[]{"HostedButtons","System.Collections.Generic.List`1[PaletteButton]"}})
  {
   var field=assembly.GetType("PaletteManager").GetField(pair[0],BindingFlags.Instance|BindingFlags.NonPublic);
   if(field==null||field.FieldType.ToString()!=pair[1])throw new Exception("Palette routing field mismatch: "+pair[0]);
  }
  if(assembly.GetType("PaletteButton").GetMethod("Click",Type.EmptyTypes)==null)throw new Exception("Native palette Click missing");
  var selected=assembly.GetType("DrawModule").GetProperty("SelectedLayer");
  if(selected==null||selected.PropertyType!=typeof(int)||selected.GetSetMethod(true)==null)throw new Exception("Native selected-layer setter missing");
  var index=assembly.GetType("SyncDrawModule").GetField("CurrentLines",BindingFlags.Instance|BindingFlags.NonPublic);
  if(index==null||!index.FieldType.IsGenericType||index.FieldType.GetGenericArguments()[1].Name!="DrawableElement")throw new Exception("Sync line index changed");
  foreach(string mode in new[]{"ChainRoundManager","SyncRoundManager","MLRoundManager"})
  {
   var type=assembly.GetType(mode);PropertyInfo count=null;
   while(type!=null&&count==null){count=type.GetProperty("CurrentRegisteredPlayers",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.DeclaredOnly);type=type.BaseType;}
   if(count==null||count.PropertyType!=typeof(int))throw new Exception("Round player-count API changed: "+mode);
  }
  foreach(string player in new[]{"ChainDGPlayer","SyncDGPlayer","MLDGPlayer"})
   if(assembly.GetType(player).GetMethod("TryGenDrawingId",new[]{typeof(int).MakeByRefType()})==null)throw new Exception("Drawing identity API changed: "+player);
  Console.WriteLine("Native layer setter, Sync index, 3 round player counts and 3 drawing identity methods verified.");
  Console.WriteLine("13 picker/brush/palette/mode/live-shape fields, 2 palette-routing fields, native palette Click and 3 canvas-render properties verified; cancelled skin services absent.");
 }
}
