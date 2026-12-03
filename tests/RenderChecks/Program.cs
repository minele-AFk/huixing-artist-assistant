using System;using System.IO;using System.Linq;using System.Collections.Generic;using Huixing.Artist;using UnityEngine;using UnityEngine.Rendering;using UnityEngine.Rendering.Universal;
class Program
{
 static readonly List<string> checks=new List<string>();
 static void Check(bool v,string label){if(!v)throw new Exception(label);checks.Add(label);}
 static void Main(string[] args)
 {
  Directory.CreateDirectory(args[0]);Camera.main=new GameObject("main",typeof(Camera)).GetComponent<Camera>();var main=Camera.main;
  var ink=new GameObject("ink",typeof(Renderer)).GetComponent<Renderer>();ink.gameObject.layer=4;var m=new LayerDrawModule();m.Layers[0].Ink.Add(ink);var render=new CanvasRender();ArtistPlugin.Instance.View.Render=render;
  var destinations=new List<RenderTexture>();Camera.Draw=c=>{Check(c!=main&&ink.gameObject.layer!=4,"only isolated camera draws temporarily moved ink");destinations.Add(c.targetTexture);};
  render.Update(m,new Rect(0,0,160,90),new Rect(.25f,.25f,.5f,.5f));Camera.Begin(main);
  Check(destinations.Count==2&&destinations[0]!=destinations[1],"zoom and full minimap render separately without PNG readback");
  Check(render.Minimap.width==320&&render.Minimap.height==180,"minimap preserves canvas aspect");
  Check(ink.gameObject.layer==4&&ink.forceRenderingOff,"source hides ink only after isolated render and restores original layer");
  Camera.End(main);Check(!ink.forceRenderingOff&&main.targetTexture==null&&main.cullingMask==-1,"post-render restores ink and leaves main camera unchanged");
  render.Dispose();Check(Camera.Listeners==0&&RenderPipelineManager.Listeners==0&&render.Minimap==null,"dispose releases textures and all callbacks");
  GraphicsSettings.currentRenderPipeline=new object();render.Update(m,new Rect(0,0,160,90),new Rect(0,0,1,1));destinations.Clear();RenderPipelineManager.Begin(main);RenderPipelineManager.End(main);Check(destinations.Count==2&&!ink.forceRenderingOff&&ink.gameObject.layer==4,"URP request path restores render state");
  Camera.Draw=c=>{throw new InvalidOperationException("synthetic GPU failure");};RenderPipelineManager.Begin(main);
  Check(!ink.forceRenderingOff&&ink.gameObject.layer==4&&RenderTexture.active==null,"render exception restores ink layer visibility and active target");
  Check(ArtistPlugin.Instance.View.Resets==1&&Camera.Listeners==0&&RenderPipelineManager.Listeners==0,"render exception resets view and unsubscribes callbacks once");
  UniversalAdditionalCameraData.Unsupported=true;render.Update(m,new Rect(0,0,160,90),new Rect(0,0,1,1));RenderPipelineManager.Begin(main);
  Check(ArtistPlugin.Instance.Message.Contains("不支持画布图层隔离")&&!ink.forceRenderingOff,"unsupported renderer fails before mutating scene");
  UniversalAdditionalCameraData.Unsupported=false;RenderPipeline.Supported=false;render.Update(m,new Rect(0,0,160,90),new Rect(0,0,1,1));RenderPipelineManager.Begin(main);
  Check(ink.gameObject.layer==4&&!ink.forceRenderingOff&&Camera.Listeners==0,"rejected URP request also restores view");
  RenderPipeline.Supported=true;RenderTexture.FailCreate=true;try{render.Update(m,new Rect(0,0,160,90),new Rect(0,0,1,1));throw new Exception("expected texture failure");}catch(InvalidOperationException){render.Dispose();}
  Check(Camera.Listeners==0&&RenderPipelineManager.Listeners==0,"allocation failure is cleanly disposable");
  var report=new{ok=true,checks=checks.Count,passed=checks,production_renderer=true,host="lifecycle substitutes only",gpu_executed=false,game_loaded=false,gui_opened=false};
  File.WriteAllText(Path.Combine(args[0],"report.json"),System.Text.Json.JsonSerializer.Serialize(report,new System.Text.Json.JsonSerializerOptions{WriteIndented=true}));
  Console.WriteLine(checks.Count+" renderer lifecycle checks passed; no GPU/engine/GUI.");
 }
}
