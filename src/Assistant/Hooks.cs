using System.Reflection.Emit;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using TMPro;
namespace Huixing.Artist
{
    public sealed partial class ArtistPlugin
    {
        internal int HookErrors;
        internal void InstallHooks()
        {
            Hook(typeof(DrawModule),"CreateNewLine",null,"NewLine",parameters:new[]{typeof(Transform)});
            Hook(typeof(DrawModule),"TryAddNewPointToCurrentLine","AddPoint","PointAdded");
            Hook(typeof(DrawModule),"FinishLine","Finish","Finished",transpiler:"RouteLineSimplification");
            Hook(typeof(DrawInput),"GetPrimaryDown","Primary");Hook(typeof(DrawInput),"GetPrimary","Primary");
            Hook(typeof(PaletteButton),"Init",null,"PaletteSwatch",parameters:new[]{typeof(PaletteManager),typeof(int),typeof(Color),typeof(OnlyOneToggleClickManager)});
            Hook(typeof(LayerDrawModule),"GetLinesForFill","FillLines");
            Hook(typeof(DrawModule),"GetLinesForFill","ModeFillLines");
            Hook(typeof(ComicDrawModule),"GetLinesForFill","ModeFillLines");
            Hook(typeof(DrawModule),"GetMyDrawnElements",null,"ModeEditable");
            Hook(typeof(DrawModule),"CreateNewFill","VectorFill",parameters:new[]{typeof(Vector2),typeof(Transform)});
            Hook(typeof(UndoSystem),"AddEvent","GroupUndo");
            Hook(typeof(DrawModule),"Undo","UndoGenerated");
            Hook(typeof(DrawModule),"Redo","RedoGenerated");
            Hook(typeof(DrawModule),"ExecuteClearRequestFromUser","BeforeClear",null,"ClearScopeEnd");
            Hook(typeof(DrawModule),"TrackLineDeleteAndForward","DeleteGenerated");
            Hook(typeof(SelectiveFillableLine),"FillThisWithDMColor","FillGenerated");
            Hook(typeof(SelectiveLineErase),"Update","Erase");
            Hook(typeof(ShapeCreator),"Update","Polygon");
            Hook(typeof(LobbyManager),"get_LowPlayerStartAllowed",null,"Solo");
            Hook(typeof(ChainRoundManager),"get_GameHasEnoughPlayers",null,"RoundPlayers");
            Hook(typeof(SyncRoundManager),"get_GameHasEnoughPlayers",null,"RoundPlayers");
            Hook(typeof(MLRoundManager),"get_GameHasEnoughPlayers",null,"RoundPlayers");
            Hook(typeof(ComicRoundManager),"get_GameHasEnoughPlayers",null,"RoundPlayers");
            Hook(typeof(MatchSyncController),"SendChatToAll","Chat");
            Hook(typeof(LobbySyncController),"Chat","Chat");
            Hook(typeof(SyncDGPlayer),"SendGuess","Guess");
            Hook(typeof(SelectiveDropperableLine),"SetLineSelectActive","DropperHover");
            Hook(typeof(SelectiveDropperableLine),"Update","DropperUpdate");
            Hook(typeof(DrawModule),"CheckSpecialDrawTools","NativeDropper");
            Hook(typeof(ScrollBrushSize),"Update","ScrollBrush");
            Hook(typeof(PaletteManager),"TryGetPaletteForKeyboardShortcut",null,"PaletteShortcut");
            Hook(typeof(PaletteManager),"Update","PaletteUpdate");
            Hook(typeof(KeyboardConfiguration),"SetKey",null,"BindingsChanged");
            Hook(typeof(EndingAccoladeManager),"SpawnFirstDrawingFromOwnersGameChains","Awards");
            Hook(typeof(EndingAccoladeManager),"SpawnComicPanelsFromGameChain","Awards");
            Hook(typeof(DrawModule),"GetWorldCoordsIfOverDrawSurface",null,"Outside");
            Hook(typeof(AcureusPhysics2DRaycaster),"Update","HoverScope",null,"HoverScopeEnd");
            Hook(typeof(DrawInput),"PointerPositionScreen",null,"HoverPosition");
            Hook(typeof(DrawHelpers),"PointerPosition",null,"MappedWorldPointer");
            Hook(typeof(TMP_Text),"set_text","PrivateText");
            Hook(typeof(PersistentInt),"get_Value",null,"BrushRange");
            Hook(typeof(DrawModule),"IsDirectlyOverDrawSurface",null,"OverSurface");
            Hook(typeof(IngameChat),"SetInputActive","ChatInput");
            Hook(typeof(LobbyMinTrustScore),"OnOwnTrustReceived","Trust");
            Hook(typeof(Debounce),"CheckAllowed","Cooldown");
            Hook(typeof(DrawModule),"OnUpdateTick","DrawingScope",null,"DrawingScopeEnd");
            Hook(typeof(DrawModule),"PrepareUpdateTick","PrepareDrawingScope",null,"DrawingScopeEnd");
            Hook(typeof(ReconnectionUI),"get_DisconnectPromptDisplayed",null,"ReconnectPrompt");
            Hook(typeof(GamePause),"get_Paused",null,"ReconnectPause");
            Hook(typeof(LobbyManager),"TogglePlayerReady","ButtonScope",null,"ButtonScopeEnd",parameters:new[]{typeof(bool)});
            Hook(typeof(LobbyList),"Refresh","ButtonScope",null,"ButtonScopeEnd",parameters:new[]{typeof(bool)});
            Hook(typeof(DrawModule),"OnFinishDrawingCurrent","ModeFinished","DrawingChanged");
            Hook(typeof(ChainDrawModule),"OnFinishDrawingCurrent","ModeFinished");
            Hook(typeof(SyncDrawModule),"OnFinishDrawingCurrent","ModeFinished");
            Hook(typeof(MLDrawModule),"OnFinishDrawingCurrent","ModeFinished");
            Hook(typeof(ComicDrawModule),"OnFinishDrawingCurrent","ModeFinished");
            Hook(typeof(BattleRoyalDrawModule),"OnFinishDrawingCurrent","ModeFinished");
            Hook(typeof(DrawModule),"ClearCanvas",null,"ModeLayersCleared");
            Hook(typeof(DrawableElement),"MarkAsDeleted",null,"ModeLayerVisibility");
            Hook(typeof(DrawableElement),"MarkAsDeleted",null,"DrawingChanged");
            Hook(typeof(DrawableElement),"SetColor","BeforeDrawableColor","AfterDrawableColor");
            Hook(typeof(LayerDrawModule),"SetLayersVisible",null,"DrawingChanged");
            Hook(typeof(LayerDrawModule),"ClearCanvas",null,"DrawingChanged");
            var save=AccessTools.Method(typeof(SBSketchesTab_Abstract),"SaveDuplicate",new[]{typeof(List<LineInformation>),typeof(bool),typeof(int),typeof(int),typeof(int),typeof(bool)});
            if(save!=null){harmony.Patch(save,new HarmonyMethod(typeof(HookMethods),"SavedLayers"),null,null,null,null);Hooks.Add("SBSketchesTab_Abstract.SaveDuplicate");}
        }
        void Hook(Type type,string method,string prefix=null,string postfix=null,string finalizer=null,Type[] parameters=null,string transpiler=null)
        {
            try
            {
                var target=AccessTools.Method(type,method,parameters);if(target==null)throw new MissingMethodException(type.Name,method);
                harmony.Patch(target,prefix==null?null:new HarmonyMethod(typeof(HookMethods),prefix),postfix==null?null:new HarmonyMethod(typeof(HookMethods),postfix),transpiler==null?null:new HarmonyMethod(typeof(HookMethods),transpiler),finalizer==null?null:new HarmonyMethod(typeof(HookMethods),finalizer),null);Hooks.Add(type.Name+"."+method);
            }
            catch(Exception e){HookErrors++;Logger.LogWarning("功能挂接失败："+type.Name+"."+method+" "+e.Message);}
        }
        internal void Skip()
        {
            var rm=RoundManager.ActiveRM as ChainRoundManager;
            if(rm==null||!rm.IsHost)throw new InvalidOperationException("仅接龙展示环节的房主可跳过");
            var state=rm.GetActiveModeState as ChainModeMessages.ChainModeState;
            if(state==null||state.RoundPhase!=ChainModeRoundPhase.RoundEnding||state.RoundEndState==null||state.RoundEndState.RoundEndPhase.ToString()!="PresentAndVote")throw new InvalidOperationException("当前没有正在播放的接龙展示");
            // The original method validates presentation phase/chain ownership.
            rm.GoToNextChainInRoundEnd();Notice("已请求跳到下一段展示");
        }
        bool? previousRoomHidden;float nextPrivacy;
        int oldChatStyleHash;int chatLimit=120;float nextChat;
        readonly Dictionary<TMP_InputField,int> originalLimits=new Dictionary<TMP_InputField,int>();
        internal readonly Dictionary<LobbyMinTrustScore,byte> TrustRanks=new Dictionary<LobbyMinTrustScore,byte>();
        bool? lastCrossTrust;UnityEngine.CanvasGroup reconnectGroup;bool oldRaycasts,addedGroup;
        internal readonly Dictionary<TMP_Text,string> PrivateLabels=new Dictionary<TMP_Text,string>();
        internal void RuntimePrivacy()
        {
            ApplyReconnectUi();ApplyTrustRange();ApplyChatLimits();
            if(previousRoomHidden==null)previousRoomHidden=SafetySettings.HideLobbyCode.Value;
            SafetySettings.HideLobbyCode.Value=Settings.HideRoom||previousRoomHidden.Value;
            if(!Settings.HideNames&&PrivateLabels.Count>0)RestoreNames();
            if(Time.realtimeSinceStartup<nextPrivacy)return;nextPrivacy=Time.realtimeSinceStartup+2;
            foreach(var dead in PrivateLabels.Keys.Where(label=>label==null).ToArray())PrivateLabels.Remove(dead);
            if(Settings.HideNames)
            {
                foreach(var label in UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None))
                {
                    if(label.GetComponentInParent<TMP_InputField>()!=null)continue;
                    string name=label.gameObject.name.ToLowerInvariant();
                    if(name.Contains("nick")||name.Contains("playername")||name=="username")
                    {if(!PrivateLabels.ContainsKey(label))PrivateLabels[label]=label.text;label.text="画友";}
                }
            }
        }
        void ApplyChatLimits()
        {
            if(Time.realtimeSinceStartup<nextChat)return;nextChat=Time.realtimeSinceStartup+.5f;
            foreach(var dead in originalLimits.Keys.Where(input=>input==null).ToArray())originalLimits.Remove(dead);
            int hash=Newtonsoft.Json.JsonConvert.SerializeObject(new{Settings.StyledChat,Settings.ChatPalette,Settings.CustomSize,Settings.TextSize,Settings.Bold,Settings.Italic,Settings.Strike,Settings.Underline,Settings.Highlight,Settings.Rotate,Settings.RandomRotate,Settings.TextRotation,Settings.StretchText,Settings.TextWidth}).GetHashCode();
            if(hash!=oldChatStyleHash){oldChatStyleHash=hash;chatLimit=ChatStyle.MaximumCharacters(Settings);}
            var inputs=new List<TMP_InputField>();if(LobbyManager.Instance?.LobbyChat!=null){var input=AccessTools.Property(typeof(LobbyChat),"ActiveInput").GetValue(LobbyManager.Instance.LobbyChat,null) as TMP_InputField;if(input!=null)inputs.Add(input);}
            if(IngameChat.Instance!=null){var field=AccessTools.Field(typeof(IngameChat),"ChatInput").GetValue(IngameChat.Instance) as TMP_InputField;if(field!=null)inputs.Add(field);}
            if(SyncGuessModule_Abstract.SyncInstance!=null){var field=AccessTools.Field(typeof(IngameChat),"ChatInput").GetValue(SyncGuessModule_Abstract.SyncInstance) as TMP_InputField;if(field!=null&&!inputs.Contains(field))inputs.Add(field);}
            foreach(var input in inputs)
            {
                if(!originalLimits.ContainsKey(input))originalLimits[input]=input.characterLimit;
                int original=originalLimits[input];input.characterLimit=Settings.StyledChat?Math.Min(original==0?512:original,chatLimit):original;
                // Keep drafts intact when enabling a style or reducing its budget.
                // Formatting truncates safely on send; editing a setting is not a send.
            }
        }
        internal bool CanDrawWhileReconnect=>InteractionPolicy.ContinueOnReconnect(Settings.ReconnectDraw,Compatible,AdapterBusy,GameAccess.Module is ChainDrawModule,RoundManager.ActiveRM!=null,RoundManager.ActiveRM!=null&&RoundManager.ActiveRM.IsHost,HazelConnectionHandler.IsConnected,GamePause.IsPausedDueTo(GamePause.PauseReason.Reconnect),GamePause.IsPausedDueTo(GamePause.PauseReason.User));
        void ApplyReconnectUi()
        {
            if(!CanDrawWhileReconnect||ReconnectionUI.Instance==null)
            {if(reconnectGroup!=null){reconnectGroup.blocksRaycasts=oldRaycasts;if(addedGroup)UnityEngine.Object.Destroy(reconnectGroup);reconnectGroup=null;}return;}
            var dialog=AccessTools.Field(typeof(ReconnectionUI),"PlayerDisconnectedDialog").GetValue(ReconnectionUI.Instance) as GameObject;
            if(dialog==null||!dialog.activeInHierarchy)
            {if(reconnectGroup!=null){reconnectGroup.blocksRaycasts=oldRaycasts;if(addedGroup)UnityEngine.Object.Destroy(reconnectGroup);reconnectGroup=null;}return;}
            if(reconnectGroup==null){reconnectGroup=dialog.GetComponent<CanvasGroup>();addedGroup=reconnectGroup==null;if(addedGroup)reconnectGroup=dialog.AddComponent<CanvasGroup>();oldRaycasts=reconnectGroup.blocksRaycasts;}
            reconnectGroup.blocksRaycasts=false;
        }
        void ApplyTrustRange()
        {
            if(lastCrossTrust==Settings.CrossTrust)return;lastCrossTrust=Settings.CrossTrust;
            foreach(var entry in TrustRanks.ToArray())
            {
                if(entry.Key==null){TrustRanks.Remove(entry.Key);continue;}
                AccessTools.Method(typeof(LobbyMinTrustScore),"OnOwnTrustReceived").Invoke(entry.Key,new object[]{entry.Value});
            }
        }
        void RestoreNames(){foreach(var p in PrivateLabels.ToArray())if(p.Key!=null)p.Key.text=p.Value;PrivateLabels.Clear();}
        void RestorePrivacy(){RestoreNames();if(previousRoomHidden.HasValue)SafetySettings.HideLobbyCode.Value=previousRoomHidden.Value;
            foreach(var entry in originalLimits)if(entry.Key!=null)entry.Key.characterLimit=entry.Value;originalLimits.Clear();
            if(reconnectGroup!=null){reconnectGroup.blocksRaycasts=oldRaycasts;if(addedGroup)UnityEngine.Object.Destroy(reconnectGroup);}bool cross=Settings.CrossTrust;Settings.CrossTrust=false;lastCrossTrust=null;ApplyTrustRange();Settings.CrossTrust=cross;}
    }
    internal static partial class HookMethods
    {
        static ArtistPlugin P=>ArtistPlugin.Instance;static bool Enabled=>DrawingHooks.Active;
        static bool ManualInputAvailable=>P!=null&&P.Compatible&&Application.isFocused&&P.Recording==null&&!GameAccess.Typing&&!P.OverUi&&!P.EditingBusy;
        static int sequence;
        static void DrawingChanged(){if(P!=null)P.DrawingRevision++;}
        static void BeforeDrawableColor(DrawableElement __instance,out Color __state){__state=__instance.RGBColor;}
        static void AfterDrawableColor(DrawableElement __instance,Color __state){if(P!=null&&__instance.RGBColor!=__state)P.DrawingRevision++;}
        [ThreadStatic] static int drawingScope;
        [ThreadStatic] static int buttonScope;
        [ThreadStatic] static bool hoverScope,hoverMapped;
        static void HoverScope(){hoverScope=true;hoverMapped=false;}
        static Exception HoverScopeEnd(Exception __exception){hoverScope=hoverMapped=false;return __exception;}
        static void HoverPosition(ref Vector2 position,bool __result)
        {if(__result&&hoverScope&&!hoverMapped&&P!=null&&P.View.Zoom>1){hoverMapped=true;position=P.View.MapScreen(position);}}
        static void MappedWorldPointer(bool returnAsWorldPos,bool error,ref Vector2 __result)
        {if(returnAsWorldPos&&!error&&P!=null&&P.View.Zoom>1&&DrawInput.PointerPositionScreen(out var screen))__result=P.View.ToWorld(screen);}
        static bool CanIgnoreReconnect=>Enabled&&drawingScope>0&&P.CanDrawWhileReconnect;
        static bool PrepareDrawingScope(out bool __state)
        {__state=!(P?.Captures?.Replaying??false);if(__state)drawingScope++;return __state;}
        static bool DrawingScope(out bool __state)
        {if(P?.Work.BlocksDrawing??false){__state=false;return false;}return PrepareDrawingScope(out __state);}
        static Exception DrawingScopeEnd(Exception __exception,bool __state){if(__state)drawingScope=Math.Max(0,drawingScope-1);return __exception;}
        static void ButtonScope(){buttonScope++;}
        static Exception ButtonScopeEnd(Exception __exception){buttonScope=Math.Max(0,buttonScope-1);return __exception;}
        static void ReconnectPrompt(ref bool __result){if(CanIgnoreReconnect)__result=false;}
        static void ReconnectPause(ref bool __result){if(CanIgnoreReconnect)__result=false;}
        static void BrushRange(PersistentInt __instance,ref int __result)
        {
            if(!Enabled||!GameAccess.Ready||!P.Settings.BrushWheel||!ReferenceEquals(__instance,DrawModule.BrushSize))return;
            var raw=(int?)AccessTools.Field(typeof(PersistentInt),"_value").GetValue(__instance);if(!raw.HasValue&&PlayerPrefs.HasKey(__instance.Key))raw=PlayerPrefs.GetInt(__instance.Key);if(raw.HasValue)__result=Settings.Clamp(raw.Value,1,99);
        }
        static void OverSurface(ref bool __result)
        {
            if(Enabled&&P.View.FullScreen&&GameAccess.Module is LobbyDrawModule&&!P.OverUi)__result=true;
            if(CanIgnoreReconnect&&!P.OverUi&&GameAccess.Module.GetWorldCoordsIfOverDrawSurface(out _))__result=true;
        }
        static void SavedLayers(bool ispixelArt,ref bool matchDrawingLayerOverride)
        {if(Enabled&&P.Settings.KeepSavedLayers&&!ispixelArt)matchDrawingLayerOverride=false;}
        static bool ChatInput(bool active)=>!Enabled||!active||!P.View.Immersed||!P.Settings.HideChat;
        static void Trust(LobbyMinTrustScore __instance,ref byte ownRank)
        {if(P==null)return;if(!P.TrustRanks.ContainsKey(__instance))P.TrustRanks[__instance]=ownRank;if(Enabled&&P.Settings.CrossTrust&&__instance.LocalUserIsHost&&!__instance.GameSpec.IsLobbyLocked)ownRank=5;}
        static bool Cooldown(Debounce __instance,ref bool __result)
        {
            if(!Enabled||!P.Settings.FastButtons||buttonScope==0)return true;
            var field=AccessTools.Field(typeof(Debounce),"lastBounce");float before=(float)field.GetValue(__instance);
            __result=Time.unscaledTime-before>=.15f;if(__result)field.SetValue(__instance,Time.unscaledTime);return false;
        }
        static void NewLine(DrawModule __instance){if(Enabled)DrawingHooks.Begin(__instance);}
        static bool AddPoint(DrawModule __instance,ref Vector2 validPoint)=>!Enabled||DrawingHooks.Point(__instance,ref validPoint);
        static void PointAdded(DrawModule __instance){if(Enabled){DrawingHooks.PointAdded(__instance);StrokeSmoothing.Added(__instance);}}
        static bool GroupUndo(UndoSystem __instance,IUndo undoableEvent)=>!(P?.Work.CaptureUndo(__instance,undoableEvent)??false);
        static bool UndoGenerated(){if(P?.Captures?.Replaying??false){P.Captures.CancelReplay();return false;}return !(P?.Work.UndoPending()??false);}
        static bool RedoGenerated()=>!(P?.EditingBusy??false);
        static void ModeFinished(DrawModule __instance,DrawableElement __0)=>ModeLayers.Stamp(__instance,__0);
        static bool BeforeClear(DrawModule __instance,DrawingToolTrigger trigger,out bool __state)
        {if(P?.Captures?.Replaying??false)P.Captures.CancelReplay();return ModeLayers.BeforeNativeClear(__instance,trigger,out __state);}
        static bool DeleteGenerated(DrawModule __instance,DrawableElement drawable)=>P==null||!P.Work.DeleteGroup(__instance,drawable);
        static bool FillGenerated(SelectiveFillableLine __instance)
        {
            if(P==null)return true;var type=typeof(SelectiveFillableLine).BaseType;var module=AccessTools.Field(type,"myDrawModule").GetValue(__instance) as DrawModule;var item=AccessTools.Field(type,"myDrawable").GetValue(__instance) as DrawableElement;
            if(BucketInput.Owns(module)&&NativePrimaryDown()&&module.GetWorldCoordsIfOverDrawSurface(out var at)&&DrawModule.IsDirectlyOverDrawSurface())return !BucketInput.Handle(module,at);
            if(module==null||item==null||!P.Work.RecolorGroup(module,item,module.GetActiveColorToUse()))return true;__instance.AssignOriginalColor();module.ToolSounds.PlayFillSound();return false;
        }
        static IEnumerable<CodeInstruction> RouteLineSimplification(IEnumerable<CodeInstruction> instructions)
        {
            var native=AccessTools.PropertyGetter(typeof(DrawModule),nameof(DrawModule.LineRenderSimplify));
            var replacement=AccessTools.Method(typeof(HookMethods),nameof(LineSimplification));
            bool replaced=false;
            foreach(var instruction in instructions)
            {
                if(instruction.Calls(native))
                {
                    // Keep the original instruction's labels on the first
                    // replacement instruction so branches still load the module.
                    instruction.opcode=OpCodes.Ldarg_0;
                    instruction.operand=null;
                    yield return instruction;
                    yield return new CodeInstruction(OpCodes.Call,replacement);
                    replaced=true;
                }
                else yield return instruction;
            }
            if(!replaced)throw new MissingMethodException("FinishLine no longer reads LineRenderSimplify");
        }
        static float LineSimplification(DrawModule module)
            =>StrokeSmoothing.PreservePoints(module)?0f:DrawModule.LineRenderSimplify;
        static bool Finish(DrawModule __instance,bool addFinishingPoint)=>!Enabled||DrawingHooks.Finish(__instance,addFinishingPoint);
        static void Finished(){DrawingHooks.Reset();}
        [ThreadStatic] static bool readingPrimary;
        internal static bool NativePrimaryHeld()
        {readingPrimary=true;try{return DrawInput.GetPrimary();}finally{readingPrimary=false;}}
        internal static bool NativePrimaryDown()
        {readingPrimary=true;try{return DrawInput.GetPrimaryDown();}finally{readingPrimary=false;}}
        static bool Primary(ref bool __result)
        {
            if(readingPrimary)return true;
            if(P==null||!P.Compatible)return true;
            if(!Application.isFocused||P.Recording!=null||GameAccess.Typing||P.OverUi||P.Captures.Replaying||P.Work.BlocksDrawing||ModeLayers.SelectedHidden||P.ColorDragActive||P.View.Zoom>1&&GameAccess.Ctrl){__result=false;return false;}return true;
        }
        static bool SetColor(DrawModule __instance,Color c)=>true;
        static void PaletteSwatch(PaletteButton __instance)
        {
            var gesture=__instance.GetComponent<ColorDrag>()??__instance.gameObject.AddComponent<ColorDrag>();
            gesture.NativeSwatch=__instance;
        }
        static bool FillLines(LayerDrawModule __instance,ref List<LineInformation> __result)
        {
            if(!Enabled||!P.Settings.Fill||!P.Settings.VisibleLayerFill&&P.Settings.GapTolerance<=0||P.View.FullScreen)return true;
            __result=DrawingHooks.Boundary(__instance);return false;
        }
        static void FillPosition(DrawModule __instance,ref Vector2 firstPoint)
        {if(Enabled&&P.Settings.Fill&&P.Settings.FillPosition&&__instance.GetWorldCoordsIfOverDrawSurface(out var position))firstPoint=position;}
        static bool VectorFill(DrawModule __instance,ref Vector2 firstPoint)
        {FillPosition(__instance,ref firstPoint);return !Enabled||!P.Work.Fill(__instance,firstPoint);}
        static bool Erase(SelectiveLineErase __instance)
        {
            if(!Enabled||!P.Settings.ContinuousErase||!GameAccess.Ready||!ManualInputAvailable||GamePause.Paused||Mouse.current==null||!Mouse.current.leftButton.isPressed)return true;
            var type=__instance.GetType().BaseType;bool hovered=(bool)AccessTools.Field(type,"mouseIsOverLine").GetValue(__instance);
            if(!hovered)return true;var drawable=AccessTools.Field(type,"myDrawable").GetValue(__instance) as DrawableElement;
            if(drawable!=null&&__instance.enabled&&GameAccess.Module.ActiveDrawTool==DrawModule.DrawTool.Eraser)
            {__instance.OnPointerExit(null);GameAccess.Module.TrackLineDeleteAndForward(drawable);return false;}return true;
        }
        static bool Polygon(ShapeCreator __instance)
        {
            if(!Enabled||!P.Settings.FreePolygon)return true;
            if(!ManualInputAvailable||!GameAccess.Ready||GamePause.Paused)return false;
            if(!ReferenceEquals(AccessTools.Field(typeof(ShapeCreator),"DrawModule").GetValue(__instance),GameAccess.Module))return false;
            if(!GameAccess.Module.GetWorldCoordsIfOverDrawSurface(out var point)||!DrawModule.IsDirectlyOverDrawSurface())return true;
            var field=AccessTools.Field(typeof(ShapeCreator),"poly");var poly=field.GetValue(__instance) as Shapes.Polygon;
            if(poly==null||poly.points.Count<1)return true;poly.points[poly.points.Count-1]=point;poly.meshOutOfDate=true;
            if(Keyboard.current!=null&&(Keyboard.current.enterKey.wasPressedThisFrame||Keyboard.current.numpadEnterKey.wasPressedThisFrame)){__instance.FinishShape();return false;}
            if(DrawInput.GetPrimaryDown())
            {
                float previous=(float)AccessTools.Field(typeof(ShapeCreator),"lastClick").GetValue(__instance);
                if(Time.unscaledTime-previous<=.25f)__instance.FinishShape();else AccessTools.Method(typeof(ShapeCreator),"AddPoint").Invoke(__instance,new object[]{point});
                AccessTools.Field(typeof(ShapeCreator),"lastClick").SetValue(__instance,Time.unscaledTime);
            }
            return false;
        }
        static void Solo(ref bool __result){if(SoloStart.Allow)__result=true;}
        static void Chat(ref string __0)
        {if(Enabled&&P.Settings.StyledChat)__0=ChatStyle.Format(__0,P.Settings,sequence++);}
        static void Guess(ref string guess)
        {
            if(!Enabled||!P.Settings.StyledChat)return;
            var state=SyncDGPlayer.SyncLocalPlayer?.LastStateThatWasHandledFully;
            string word=state?.DrawingState?.ChosenWord;
            // Preserve the exact native answer comparison before adding markup.
            if(word!=null&&guess.LiberalEqual(word))return;
            guess=ChatStyle.Format(guess,P.Settings,sequence++);
        }
        static void DropperHover(ref bool active)
        {if(Enabled&&GameAccess.Ready&&P.Settings.Picker&&P.Settings.UnlockPicker&&P.Settings.FastPicker&&!P.View.FullScreen)active=false;}
        static bool EnhancedDropper=>Enabled&&GameAccess.Ready&&P.Settings.Picker&&P.Settings.UnlockPicker&&!P.View.FullScreen;
        static bool DropperUpdate()=>!EnhancedDropper;
        static bool NativeDropper(DrawModule __instance,Vector2 validPoint)
        {
            if(BucketInput.Handle(__instance,validPoint))return false;
            if(!EnhancedDropper||__instance.ActiveDrawTool!=DrawModule.DrawTool.Dropper)return true;
            if(ManualInputAvailable&&!GamePause.Paused&&DrawInput.GetPrimaryDown())P.PickNative(__instance);
            return false;
        }
        static bool ScrollBrush(ScrollBrushSize __instance)
        {
            bool extend=P!=null&&P.Compatible&&P.Settings.BrushWheel&&GameAccess.Ready;
            Huixing.Artist.BrushRange.Apply(__instance,extend);
            if(P==null||!GameAccess.Ready||Mouse.current==null||Mouse.current.scroll.ReadValue().y==0)return true;
            // Consume the wheel only when this plugin actually applied it.
            // Outside the draw surface the native brush panel must keep its
            // own wheel path instead of receiving a swallowed no-op.
            if(!P.Compatible)return true;
            if(P.EditingBusy||P.OverUi||GameAccess.Typing)return false;
            if(P.Settings.Zoom&&GameAccess.Ctrl)return false;
            if(P.Settings.BrushWheel)return !P.ProcessBrushWheel();
            return true;
        }
        static bool Awards(EndingAccoladeManager __instance)
        {
            if(!Enabled||!P.Settings.AwardPerformance)return true;
            var container=AccessTools.Field(typeof(EndingAccoladeManager),"ContentContainer").GetValue(__instance) as RectTransform;
            if(container!=null&&container.Find("HuixingSummary")==null)
            {
                var go=new GameObject("HuixingSummary",typeof(RectTransform),typeof(TextMeshProUGUI),typeof(UnityEngine.UI.LayoutElement));go.transform.SetParent(container,false);
                var text=go.GetComponent<TextMeshProUGUI>();text.text="绘星画师助手：已省略大量画作卡片以减少等待。\n排名与比赛记录仍保留，可在记录中查看和保存作品。";text.fontSize=24;text.color=Color.white;text.raycastTarget=false;
                var size=go.GetComponent<UnityEngine.UI.LayoutElement>();size.preferredWidth=700;size.preferredHeight=160;
            }
            return false;
        }
        static void Outside(DrawModule __instance,ref Vector2 worldPoint,ref bool __result)
        {
            if(Enabled&&__result&&P.View.Zoom>1&&__instance==GameAccess.Module&&DrawInput.PointerPositionScreen(out var screen))worldPoint=P.View.ToWorld(screen);
            if(Enabled&&P.View.FullScreen&&__instance is LobbyDrawModule&&Mouse.current!=null&&Camera.main!=null&&!P.OverUi)
            {worldPoint=Camera.main.ScreenToWorldPoint(Mouse.current.position.ReadValue());__result=true;}
        }
        static void PrivateText(TMP_Text __instance,ref string value)
        {
            if(P==null||!P.Settings.HideNames||!P.PrivateLabels.ContainsKey(__instance))return;
            if(value!="画友")P.PrivateLabels[__instance]=value;value="画友";
        }
    }
}
