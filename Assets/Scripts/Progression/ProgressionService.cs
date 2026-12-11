using System;
using LazyKickers.Core;

namespace LazyKickers.Progression
{
    public static class ProgressionService
    {
        public static bool Evaluate(GameConfig config, GameState state)
        {
            int maxLeagues = Math.Min(config.availableLeagues, Math.Min(config.leagues.Length, state.leagues.Length));
            // A later milestone can make a previously completed league's successor available.
            // Reconcile from persisted clear flags even when that league is not currently selected.
            for (int i = 0; i < maxLeagues - 1; i++)
                if (state.leagues[i].cleared) state.highestLeague = Math.Max(state.highestLeague, i + 2);
            int index = state.currentLeague - 1;
            if (index < 0 || index >= maxLeagues) return false;
            var definition = config.leagues[index];
            var progress = state.leagues[index];
            if (progress.cleared || progress.td < definition.requiredTD || progress.earnedCoins < definition.requiredCoins) return false;
            progress.cleared = true;
            if (state.currentLeague < maxLeagues) state.highestLeague = Math.Max(state.highestLeague, state.currentLeague + 1);
            int championLeague = Math.Min(8, config.availableLeagues);
            if (state.currentLeague == championLeague)
            {
                state.champion = true;
                if (state.firstClearSeconds < 0) state.firstClearSeconds = state.seasonSeconds;
            }
            return true;
        }

        public static bool CanMove(GameConfig config, GameState state, int target)
            => target >= 1 && target <= config.availableLeagues && target <= config.leagues.Length
                && target <= state.leagues.Length && target <= state.highestLeague && target != state.currentLeague
                && (target <= 8 || PrestigePreview.ExUnlocked(state.metaTiers));

        public static void ApplyMove(GameConfig config, GameState candidate, int target)
        {
            candidate.currentLeague = target;
            int roleCount = Math.Min(config.roles.Length, candidate.roleUnlocked.Length);
            for (int i = 0; i < roleCount; i++) if (config.roles[i].unlockLeague <= target) candidate.roleUnlocked[i] = true;
            candidate.offline.ResetSamples();
        }

        public static void ApplyPrestige(GameState candidate, PrestigePreview opening)
            => ApplyPrestige(null, candidate, opening);

        public static void ApplyPrestige(GameConfig config, GameState candidate, PrestigePreview opening)
        {
            candidate.seasonId = Guid.NewGuid().ToString("N");
            int finalLeagueIndex = config != null
                ? Math.Min(8, config.availableLeagues) - 1
                : Math.Min(8, candidate.leagues.Length) - 1;
            bool finalCleared = finalLeagueIndex >= 0 && finalLeagueIndex < candidate.leagues.Length
                && candidate.leagues[finalLeagueIndex].cleared;
            candidate.firstEndingSeen |= candidate.champion && finalCleared;
            candidate.prestigeCount = opening.PrestigeCount;
            candidate.rewardBonusTier = opening.RewardTier;
            candidate.supplyBonusTier = opening.SupplyTier;
            candidate.cashBonusTier = opening.CashTier;
            if (candidate.metaTiers == null || candidate.metaTiers.Length != 9)
                candidate.metaTiers = new int[9];
            else
                Array.Clear(candidate.metaTiers, 0, candidate.metaTiers.Length);
            if (opening.MetaTiers != null)
            {
                int copyCount = Math.Min(candidate.metaTiers.Length, opening.MetaTiers.Length);
                Array.Copy(opening.MetaTiers, candidate.metaTiers, copyCount);
            }
            if (candidate.milestonesPurchased == null || candidate.milestonesPurchased.Length != 16)
                candidate.milestonesPurchased = new bool[16];
            else
                Array.Clear(candidate.milestonesPurchased, 0, candidate.milestonesPurchased.Length);
            candidate.activeTactic = "balanced";
            candidate.adBoostRemaining = 0;
            candidate.coins = opening.StartingCoins;
            candidate.currentLeague = candidate.highestLeague = 1;
            Array.Clear(candidate.paidHires, 0, candidate.paidHires.Length);
            Array.Clear(candidate.levels, 0, candidate.levels.Length);
            int starterTier = candidate.metaTiers[3];
            if (starterTier >= 1)
            {
                candidate.roleUnlocked[1] = true;
                candidate.paidHires[1] = 3;
            }
            if (starterTier >= 2)
            {
                candidate.roleUnlocked[2] = true;
                candidate.roleUnlocked[3] = true;
                candidate.paidHires[2] = 1;
                candidate.paidHires[3] = 3;
            }
            for (int i = 0; i < candidate.leagues.Length; i++) candidate.leagues[i] = new LeagueProgress();
            candidate.champion = candidate.seasonResultSeen = false;
            candidate.seasonTD = candidate.seasonIncome = 0;
            candidate.seasonSeconds = 0;
            candidate.cheerCooldownRemaining = 0;
            Array.Clear(candidate.seasonRoleTD, 0, candidate.seasonRoleTD.Length);
            candidate.offline.ResetSamples();
        }
    }
}
