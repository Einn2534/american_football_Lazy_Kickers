using System;
using LazyKickers.Core;

namespace LazyKickers.Progression
{
    public static class ProgressionService
    {
        /// <summary>League goal after B4 (early-league skip) halves L1–L3 or L1–L5.</summary>
        public static long RequiredTD(GameConfig config, GameState state, int league)
        {
            long value = config.leagues[league - 1].requiredTD;
            return PrestigeTree.HalvesLeague(state.Node(PrestigeTree.B4), league) ? Math.Max(1, value / 2) : value;
        }
        public static long RequiredCoins(GameConfig config, GameState state, int league)
        {
            long value = config.leagues[league - 1].requiredCoins;
            return PrestigeTree.HalvesLeague(state.Node(PrestigeTree.B4), league) ? Math.Max(1, value / 2) : value;
        }

        public static bool Evaluate(GameConfig config, GameState state)
        {
            int maxLeagues = Math.Min(config.availableLeagues, Math.Min(config.leagues.Length, state.leagues.Length));
            // A later milestone can make a previously completed league's successor available.
            // Reconcile from persisted clear flags even when that league is not currently selected.
            for (int i = 0; i < maxLeagues - 1; i++)
                if (state.leagues[i].cleared) state.highestLeague = Math.Max(state.highestLeague, i + 2);
            int index = state.currentLeague - 1;
            if (index < 0 || index >= maxLeagues) return false;
            var progress = state.leagues[index];
            if (progress.cleared || progress.td < RequiredTD(config, state, state.currentLeague)
                || progress.earnedCoins < RequiredCoins(config, state, state.currentLeague)) return false;
            progress.cleared = true;
            if (state.currentLeague < maxLeagues) state.highestLeague = Math.Max(state.highestLeague, state.currentLeague + 1);
            int championLeague = Math.Min(8, config.availableLeagues);
            if (state.currentLeague == championLeague)
            {
                state.champion = true;
                if (state.firstClearSeconds < 0) state.firstClearSeconds = state.seasonSeconds;
            }
            // Each league clear banks 2^(L-1) stars (C4 adds 25% per level), every season.
            state.prestigeStars = Amount.Add(Math.Max(0, state.prestigeStars),
                PrestigeTree.LeagueStars(state.currentLeague, state.Node(PrestigeTree.C4)), config.rules.moneyCap);
            // First clears of EX1–EX4 are still recorded for the profile.
            if (state.currentLeague >= 9 && state.currentLeague <= 12) state.exFirstClearMask |= 1 << (state.currentLeague - 9);
            SeasonRules.Complete(state, state.currentLeague);
            return true;
        }

        /// <summary>EX leagues (L9–L20) open in order once L8 is cleared; no prestige node is required.</summary>
        public static bool CanMove(GameConfig config, GameState state, int target)
            => target >= 1 && target <= config.availableLeagues && target <= config.leagues.Length
                && target <= state.leagues.Length && target <= state.highestLeague && target != state.currentLeague;

        public static void ApplyMove(GameConfig config, GameState candidate, int target)
        {
            candidate.currentLeague = target;
            int roleCount = Math.Min(config.roles.Length, candidate.roleUnlocked.Length);
            for (int i = 0; i < roleCount; i++) if (config.roles[i].unlockLeague <= target) candidate.roleUnlocked[i] = true;
            candidate.offline.ResetSamples();
        }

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
            candidate.rewardBonusTier = candidate.supplyBonusTier = candidate.cashBonusTier = 0;
            candidate.prestigeNodes = PrestigeTree.Copy(opening.Nodes);
            candidate.seasonRule = opening.Rule;
            candidate.activeTactic = 0;
            candidate.adBoostRemaining = 0;
            candidate.coins = opening.StartingCoins;
            candidate.currentLeague = candidate.highestLeague = 1;
            Array.Clear(candidate.paidHires, 0, candidate.paidHires.Length);
            Array.Clear(candidate.levels, 0, candidate.levels.Length);
            // A2: roles stay unlocked across seasons, so the node also staffs them for kickoff.
            int starter = candidate.Node(PrestigeTree.A2);
            if (starter >= 1)
            {
                candidate.roleUnlocked[1] = true;
                candidate.paidHires[1] = 3;
            }
            if (starter >= 2)
            {
                candidate.roleUnlocked[2] = candidate.roleUnlocked[3] = true;
                if (opening.Rule != SeasonRules.Ground)
                {
                    candidate.paidHires[2] = 1;
                    candidate.paidHires[3] = 3;
                }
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
