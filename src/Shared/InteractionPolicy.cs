namespace Huixing.Artist
{
    public static class InteractionPolicy
    {
        public static bool ContinueOnReconnect(bool enabled,bool supported,bool automationBusy,bool chain,bool hasRound,bool host,bool connected,bool reconnectPause,bool userPause)
            =>enabled&&supported&&!automationBusy&&chain&&hasRound&&!host&&connected&&reconnectPause&&!userPause;
        public static bool CanReplay(bool editable,string currentMode,string storedMode,bool sketchbook,bool chain)
            =>editable&&currentMode==storedMode&&(sketchbook||chain);
    }
}
