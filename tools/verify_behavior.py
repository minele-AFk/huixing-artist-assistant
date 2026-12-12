"""Exercise production methods in an inert native-API data host; never run Unity."""
from pathlib import Path
import subprocess, hashlib, json, xml.etree.ElementTree as ET
root=Path(__file__).resolve().parents[1]
version=ET.parse(root/'src/Assistant/Assistant.csproj').findtext('.//Version')
host=root/'artifacts/behavior-host';host.mkdir(parents=True,exist_ok=True)
def section(file,start,end):
 text=(root/file).read_text(encoding='utf-8-sig')
 return text[text.index(start):text.index(end,text.index(start))]
parts=[
 'using System;using System.Linq;using System.Collections.Generic;using UnityEngine;using UnityEngine.InputSystem;using HarmonyLib;namespace Huixing.Artist {',
 'internal static partial class GameAccess {',
 section('src/Assistant/GameAccess.cs','        internal static bool ComicTextTool(', '        internal static DrawModule Module=>'),
 section('src/Assistant/GameAccess.cs','        static bool HasLiveStroke(', '        internal static Vector2 Pointer'),
 section('src/Assistant/GameAccess.cs','        internal static List<LineInformation> Lines(', '        internal static bool CanRequestFill'),
 section('src/Assistant/GameAccess.cs','        internal static bool CanRequestFill', '        internal static string Mode'),'}',
 'public sealed partial class ArtistPlugin {',
 section('src/Assistant/Interface.cs','        Color? dragColor;', '        internal readonly HashSet<string> selected'),
 section('src/Assistant/Interface.cs','        bool ColorDropAllowed', '        void Minimap()'),
 'internal void DropTick()=>TickColorDrop();',
 section('src/Assistant/ArtistPlugin.cs','        void ClearPickSamples()', '        void OnDestroy()'),
 'internal void TestPickerTick(){bool ready=GameAccess.Ready;',
 section('src/Assistant/ArtistPlugin.cs','            if(!ready||GameAccess.Typing||EditingBusy||ColorDragActive)', '            ProcessDrawingShortcutActions();'),
 section('src/Assistant/ArtistPlugin.cs','            bool pickHeld=', '        internal void TogglePalette()').replace('ProcessBrushSlots();','').replace('ProcessBrushWheel();',''),
 '}',

 'internal static partial class HookMethods {',
 section('src/Assistant/Hooks.cs','        static bool ManualInputAvailable', '        static int sequence'),
 'static int drawingScope;',
 section('src/Assistant/Hooks.cs','        static bool PrepareDrawingScope(', '        static void ButtonScope('),
 'internal static bool TestPrepareScope()=>PrepareDrawingScope(out _);internal static bool TestDrawScope()=>DrawingScope(out _);',
 section('src/Assistant/Hooks.cs','        static bool Polygon(', '        static void Solo('),
 section('src/Assistant/Hooks.cs','        static bool UndoGenerated(', '        static void ModeFinished('),
 section('src/Assistant/Hooks.cs','        static void ModeFinished(', '        static bool BeforeClear('),
 section('src/Assistant/Hooks.cs','        static void Solo(', '        static void Chat('),
 'internal static void TestModeFinished(DrawModule m,DrawableElement e)=>ModeFinished(m,e);internal static void TestSolo(ref bool value)=>Solo(ref value);',
 section('src/Assistant/Hooks.cs','        [ThreadStatic] static bool readingPrimary;', '        static bool SetColor('),
 section('src/Assistant/Hooks.cs','        static bool EnhancedDropper', '        static bool Awards('),
 'internal static bool TestPolygon(ShapeCreator s)=>Polygon(s);internal static bool TestUndo()=>UndoGenerated();internal static bool TestPrimary(ref bool v)=>Primary(ref v);internal static bool TestScroll(ScrollBrushSize s)=>ScrollBrush(s);internal static bool TestNative(DrawModule m)=>NativeDropper(m,m.Pointer);internal static bool TestHover()=>DropperUpdate();}',
 '}'
]
(host/'ProductionSections.cs').write_text('\n'.join(parts),encoding='utf-8')
assert 'KeyboardConfiguration.ShortcutType.UndoStroke' not in (root/'src/Assistant/ArtistPlugin.cs').read_text(encoding='utf-8-sig'), 'Duplicate pending-undo polling reintroduced outside native Undo hook'
result=subprocess.run(['dotnet','run','--project',str(root/'tests/BehaviorChecks/BehaviorChecks.csproj'),'-c','Release','--verbosity','quiet','--',str(root/f'artifacts/behavior-{version}')],capture_output=True,text=True,encoding='utf-8',timeout=60,creationflags=subprocess.CREATE_NO_WINDOW)
print(result.stdout);print(result.stderr)
if result.returncode:raise SystemExit(result.returncode)
sources=['src/Assistant/BucketInput.cs','src/Geometry/DenseFillMap.cs','src/Geometry/BrushDynamics.cs','src/Assistant/ModeLayers.cs','src/Assistant/SoloStart.cs','src/Assistant/LayerInput.cs','src/Assistant/BrushWheelInput.cs','src/Assistant/DrawingHooks.cs','src/Assistant/CanvasView.cs','src/Assistant/BrushRange.cs','src/Assistant/SnapshotService.cs','src/Assistant/GameAccess.cs','src/Assistant/Interface.cs','src/Assistant/Hooks.cs','src/Assistant/GeometryWork.cs','src/Assistant/StrokeSmoothing.cs','src/Assistant/NativePalette.cs']
(root/f'artifacts/behavior-{version}/source-hashes.json').write_text(json.dumps({p:hashlib.sha256((root/p).read_bytes()).hexdigest() for p in sources},indent=2),encoding='utf-8')
