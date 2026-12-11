using System;

namespace LazyKickers.Core
{
    public static class MilestoneTracker
    {
        static readonly string[] DefaultRoleIds = { "rb", "ol", "qb", "wr" };
        static readonly string[] DefaultUpgradeIds = { "rb_level", "ol_level", "qb_level", "wr_level", "supply_level", "reward_level" };

        // Badges and guide flags. Each unlocked badge also adds 5% to every TD reward
        // through SimulationModifiers; no currency or unlock is granted here.
        public static int Evaluate(GameConfig config, GameState state)
        {
            int count = TotalTeamCount(config, state);
            int unlocked = 0;
            int limit = config?.achievements == null
                ? 0
                : Math.Min(31, Math.Min(config.achievements.Length, state.achievements.Length));
            for (int i = 0; i < limit; i++)
            {
                var achievement = config.achievements[i];
                if (achievement == null) continue;
                bool met = false;
                switch (achievement.condition)
                {
                    case "lifetimeTD":
                        met = state.lifetimeTD >= achievement.target;
                        break;
                    case "rbPaid":
                        met = state.paidHires[0] >= achievement.target;
                        break;
                    case "teamCount":
                        met = count >= achievement.target;
                        break;
                    case "blocks":
                        met = state.blocks >= achievement.target;
                        break;
                    case "catches":
                        met = state.catches >= achievement.target;
                        break;
                    case "wrTD":
                        met = state.roleTD[3] >= achievement.target;
                        break;
                    case "clearedLeague":
                    {
                        long targetLeague = achievement.target;
                        bool leagueCleared = targetLeague >= 1 && targetLeague <= state.leagues.Length
                            && state.leagues[(int)targetLeague - 1].cleared;
                        met = leagueCleared || state.champion || state.prestigeCount > 0;
                        break;
                    }
                    case "prestige":
                        met = state.prestigeCount >= achievement.target;
                        break;
                }
                if (met && !state.achievements[i])
                {
                    state.achievements[i] = true;
                    unlocked |= 1 << i;
                }
            }
            state.tutorial[0].completed |= state.lifetimeTD >= 1;
            state.tutorial[1].completed |= state.paidHires[0] >= 1;
            state.tutorial[2].completed |= state.levels[4] > 0 || state.levels[5] > 0;
            state.tutorial[3].completed |= state.leagues[0].cleared || state.champion || state.prestigeCount > 0;
            state.tutorial[4].completed |= state.roleUnlocked[1] && state.paidHires[1] > 0;
            // TUT06 is marked only by an actual RB crossing a blocked defender.
            state.tutorial[6].completed |= state.roleUnlocked[2] && state.roleUnlocked[3] && state.paidHires[2] > 0 && state.paidHires[3] > 0;
            state.tutorial[7].completed |= state.roleTD[3] > 0;
            return unlocked;
        }
        public static bool IsMilestoneUnlocked(GameConfig config, GameState state, int index)
        {
            if (config?.milestones == null || state == null || index < 0 || index >= config.milestones.Length) return false;
            var milestone = config.milestones[index];
            if (milestone == null) return false;
            switch (milestone.condition)
            {
                case "roleCount":
                {
                    int roleIndex = FindRoleIndex(config, milestone.targetKey);
                    if (roleIndex < 0 || state.paidHires == null || roleIndex >= state.paidHires.Length) return false;
                    int freeCount = config.roles != null && roleIndex < config.roles.Length
                        ? config.roles[roleIndex].freeCount
                        : (roleIndex == 0 ? 1 : 0);
                    return freeCount + state.paidHires[roleIndex] >= milestone.targetValue;
                }
                case "upgradeLevel":
                {
                    int upgradeIndex = FindUpgradeIndex(config, milestone.targetKey);
                    if (upgradeIndex < 0 || state.levels == null || upgradeIndex >= state.levels.Length) return false;
                    return state.levels[upgradeIndex] >= milestone.targetValue;
                }
                case "teamCount":
                    return TotalTeamCount(config, state) >= milestone.targetValue;
                default:
                    return false;
            }
        }
        public static int UnlockedAchievements(GameState state)
        {
            int count = 0;
            if (state?.achievements != null) foreach (bool unlocked in state.achievements) if (unlocked) count++;
            return count;
        }
        /// <summary>Current value a milestone condition is measured against.</summary>
        public static int MilestoneProgress(GameConfig config, GameState state, int index)
        {
            var milestone = config?.milestones != null && index >= 0 && index < config.milestones.Length ? config.milestones[index] : null;
            if (milestone == null || state == null) return 0;
            switch (milestone.condition)
            {
                case "roleCount":
                {
                    int role = FindRoleIndex(config, milestone.targetKey);
                    if (role < 0) return 0;
                    int free = config.roles != null && role < config.roles.Length ? config.roles[role].freeCount : (role == 0 ? 1 : 0);
                    return free + state.paidHires[role];
                }
                case "upgradeLevel":
                {
                    int upgrade = FindUpgradeIndex(config, milestone.targetKey);
                    return upgrade < 0 ? 0 : state.levels[upgrade];
                }
                case "teamCount": return TotalTeamCount(config, state);
                default: return 0;
            }
        }
        /// <summary>The next locked milestone for a role card (roleCount) or an upgrade card (upgradeLevel); -1 when none.</summary>
        public static int NextMilestone(GameConfig config, GameState state, string condition, string key)
        {
            if (config?.milestones == null) return -1;
            int best = -1;
            for (int i = 0; i < config.milestones.Length; i++)
            {
                var m = config.milestones[i];
                if (m == null || m.condition != condition || (key != null && m.targetKey != key) || IsMilestoneUnlocked(config, state, i)) continue;
                if (best < 0 || m.targetValue < config.milestones[best].targetValue) best = i;
            }
            return best;
        }
        public static int UnlockedMilestones(GameConfig config, GameState state)
        {
            int count = 0;
            if (config?.milestones != null)
                for (int i = 0; i < config.milestones.Length; i++) if (IsMilestoneUnlocked(config, state, i)) count++;
            return count;
        }
        public static int NextGuide(GameState state)
        {
            if (state.tutorialAllSkipped || state.prestigeCount > 0) return -1;
            // Newly unlocked pass play must not wait for an unfinished block lesson.
            if (state.roleUnlocked[2])
                for (int i = 6; i < 8; i++) if (!state.tutorial[i].completed && !state.tutorial[i].skipped) return i;
            for (int i = 0; i < 8; i++)
            {
                if (state.tutorial[i].completed || state.tutorial[i].skipped) continue;
                if (i == 4 && !state.roleUnlocked[1] || i == 5 && state.paidHires[1] == 0 || i >= 6 && !state.roleUnlocked[2]) continue;
                return i;
            }
            return -1;
        }
        static int TotalTeamCount(GameConfig config, GameState state)
        {
            if (state?.paidHires == null) return 0;
            int count = 0;
            for (int i = 0; i < state.paidHires.Length; i++)
            {
                int freeCount = config?.roles != null && i < config.roles.Length ? config.roles[i].freeCount : (i == 0 ? 1 : 0);
                count += freeCount + state.paidHires[i];
            }
            return count;
        }
        static int FindRoleIndex(GameConfig config, string key)
        {
            if (string.IsNullOrEmpty(key)) return -1;
            if (config?.roles != null)
            {
                for (int i = 0; i < config.roles.Length; i++)
                    if (config.roles[i] != null && config.roles[i].id == key) return i;
            }
            return Array.IndexOf(DefaultRoleIds, key);
        }
        static int FindUpgradeIndex(GameConfig config, string key)
        {
            if (string.IsNullOrEmpty(key)) return -1;
            if (config?.upgrades != null)
            {
                for (int i = 0; i < config.upgrades.Length; i++)
                    if (config.upgrades[i] != null && config.upgrades[i].id == key) return i;
            }
            return Array.IndexOf(DefaultUpgradeIds, key);
        }
    }
}
