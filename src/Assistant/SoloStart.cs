using HarmonyLib;
namespace Huixing.Artist
{
    internal static class SoloStart
    {
        // Room startup and the match's startup/next-round checks have different
        // host controllers. Neither depends on the drawing adapter being idle.
        internal static bool Enabled=>ArtistPlugin.Instance!=null&&ArtistPlugin.Instance.Compatible&&ArtistPlugin.Instance.Settings.SoloStart;
        internal static bool IsHost=>RoundManager.ActiveRM!=null&&MatchSyncController.Instance!=null
            ?MatchSyncController.Instance.IsHost():LobbyPartyBehaviour.StaticLocalUserIsHost;
        internal static bool Allow=>Enabled&&IsHost;
        internal static bool Enough(RoundManager round,bool original)
        {
            if(!Enabled||round==null||!round.IsHost)return original;
            var count=AccessTools.Property(round.GetType(),"CurrentRegisteredPlayers");
            // Keep the original behavior if the game's API changes. Never
            // fabricate players or start an empty room.
            return count==null?original:(int)count.GetValue(round,null)>0;
        }
    }
    internal static partial class HookMethods
    {
        static void RoundPlayers(RoundManager __instance,ref bool __result)=>__result=SoloStart.Enough(__instance,__result);
    }
}
