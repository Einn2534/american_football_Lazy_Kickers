using LazyKickers.Core;

namespace LazyKickers.Progression
{
    public static class ProgressionService
    {
        public static bool Evaluate(GameConfig config,GameState state)
        {
            // A later milestone can make a previously completed league's successor available.
            // Reconcile from persisted clear flags even when that league is not currently selected.
            for(int i=0;i<config.availableLeagues-1;i++)if(state.leagues[i].cleared)state.highestLeague=System.Math.Max(state.highestLeague,i+2);
            int index=state.currentLeague-1;var definition=config.leagues[index];var progress=state.leagues[index];
            if(progress.cleared || progress.td<definition.requiredTD || progress.earnedCoins<definition.requiredCoins)return false;
            progress.cleared=true;
            if(state.currentLeague<config.availableLeagues)state.highestLeague=System.Math.Max(state.highestLeague,state.currentLeague+1);
            return true;
        }
        public static bool CanMove(GameConfig config,GameState state,int target)=>target>=1 && target<=config.availableLeagues && target<=state.highestLeague && target!=state.currentLeague;
        public static void ApplyMove(GameConfig config,GameState candidate,int target)
        {
            candidate.currentLeague=target;
            for(int i=0;i<4;i++)if(config.roles[i].unlockLeague<=target)candidate.roleUnlocked[i]=true;
            candidate.offline.ResetSamples();
        }
    }
}
