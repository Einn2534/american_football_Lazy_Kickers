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
            if(state.currentLeague==8)
            {
                state.champion=true;
                if(state.firstClearSeconds<0)state.firstClearSeconds=state.seasonSeconds;
            }
            return true;
        }
        public static bool CanMove(GameConfig config,GameState state,int target)=>target>=1 && target<=config.availableLeagues && target<=state.highestLeague && target!=state.currentLeague;
        public static void ApplyMove(GameConfig config,GameState candidate,int target)
        {
            candidate.currentLeague=target;
            for(int i=0;i<4;i++)if(config.roles[i].unlockLeague<=target)candidate.roleUnlocked[i]=true;
            candidate.offline.ResetSamples();
        }
        public static void ApplyPrestige(GameState candidate, PrestigePreview opening)
        {
            candidate.seasonId = System.Guid.NewGuid().ToString("N");
            candidate.firstEndingSeen |= candidate.champion && candidate.leagues[7].cleared;
            candidate.prestigeCount = opening.PrestigeCount;
            candidate.rewardBonusTier = opening.RewardTier;
            candidate.supplyBonusTier = opening.SupplyTier;
            candidate.cashBonusTier = opening.CashTier;
            candidate.coins = opening.StartingCoins;
            candidate.currentLeague = candidate.highestLeague = 1;
            System.Array.Clear(candidate.paidHires, 0, candidate.paidHires.Length);
            System.Array.Clear(candidate.levels, 0, candidate.levels.Length);
            for (int i = 0; i < candidate.leagues.Length; i++) candidate.leagues[i] = new LeagueProgress();
            candidate.champion = candidate.seasonResultSeen = false;
            candidate.seasonTD = candidate.seasonIncome = 0;
            candidate.seasonSeconds = 0;
            System.Array.Clear(candidate.seasonRoleTD, 0, candidate.seasonRoleTD.Length);
            candidate.offline.ResetSamples();
        }
    }
}
