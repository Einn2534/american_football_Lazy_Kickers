using System;

namespace LazyKickers.Core
{
    /// <summary>
    /// Tactic, milestone, achievement, prestige and EX-league effects, computed once
    /// whenever any of their inputs changes. Every value is derived deterministically
    /// from the saved state, so nothing here is persisted.
    /// </summary>
    public struct SimulationModifiers
    {
        public const double BaseCheerCooldownSeconds = 20, BaseCheerSeconds = 3;
        public const double UpgradedCheerSeconds = 5;

        public double rbSpeed, olSpeed, wrSpeed, supply;
        // Persistent reward factors: included in the base reward that offline income samples.
        public double rbReward, wrReward, allReward;
        public int achievementCount;
        // Touchdowns counted per score, in twentieths. Coins per score are unaffected.
        public int touchdownUnits;
        public double breakthroughAdd, blockTimeMult, blockAddSeconds, qbCooldownMult, interceptAdd, catchAdd;
        public double cheerCooldownSeconds, cheerSeconds;
        public bool cheerUpgraded, autoCheer;
        // Temporary reward factors: added after IncomeSamples.RecordBaseReward.
        public double bigPlayChance, rbBigPlayChance;
        public double wrWaitAdd, failRecoveryAdd, tackleImmunityAdd, olRestAdd, passSpeedMult, passPrepareSeconds;
        public int inventoryCap;
        // EX league gimmicks.
        public double defenseSpeedMult, interceptMax, tackleCooldownMult, blockResistanceAdd;
        public int defenseRating;
        // Permanent rewards of restricted seasons.
        public double rbDoubleTouchdown, wrDoubleTouchdown, failRestFactor;

        /// <summary>Cheer bonus as a fraction of the reward: 25%, or 50% after the team milestone.</summary>
        public long CheerBonus(long reward) => cheerUpgraded ? reward / 2 : reward / 4;
        public int CheerPercent => cheerUpgraded ? 50 : 25;

        public static SimulationModifiers Compute(GameConfig config, GameState state)
        {
            var r = config.rules;
            var m = new SimulationModifiers
            {
                rbSpeed = 1, olSpeed = 1, wrSpeed = 1, supply = 1,
                rbReward = 1, wrReward = 1, allReward = 1,
                blockTimeMult = 1, qbCooldownMult = 1,
                cheerCooldownSeconds = BaseCheerCooldownSeconds, cheerSeconds = BaseCheerSeconds,
                passSpeedMult = 1, passPrepareSeconds = r.passPrepareSeconds,
                inventoryCap = r.inventoryCap,
                defenseSpeedMult = 1, interceptMax = r.interceptMax, tackleCooldownMult = 1
            };
            var tactic = ActiveTactic(config, state);
            if (tactic != null)
            {
                // The "tactic master" reward strengthens advantages and leaves drawbacks alone.
                double gain = SeasonRules.TacticBenefit(state);
                double More(double value, double neutral) => value > neutral ? neutral + (value - neutral) * gain : value;
                double Less(double value, double neutral) => value < neutral ? neutral + (value - neutral) * gain : value;
                m.rbSpeed *= More(tactic.rbSpeedMult, 1);
                m.olSpeed *= More(tactic.olSpeedMult, 1);
                m.breakthroughAdd += More(tactic.breakthroughAdd, 0);
                m.blockTimeMult *= More(tactic.blockTimeMult, 1);
                m.qbCooldownMult *= Less(tactic.qbCooldownMult, 1);
                m.interceptAdd += Less(tactic.interceptAdd, 0);
                m.catchAdd += More(tactic.catchAdd, 0);
                m.supply *= More(tactic.supplyMult, 1);
                m.cheerCooldownSeconds *= Less(tactic.cheerCooldownMult, 1);
                m.wrReward *= More(tactic.wrRewardMult, 1);
                m.bigPlayChance += More(tactic.bigPlayChance, 0);
                m.wrWaitAdd += More(tactic.wrWaitAdd, 0);
                m.failRecoveryAdd += Less(tactic.failRecoveryAddSeconds, 0);
            }
            if (config.milestones != null)
                for (int i = 0; i < config.milestones.Length; i++)
                    if (MilestoneTracker.IsMilestoneUnlocked(config, state, i)) m.Apply(config.milestones[i], r);

            m.achievementCount = MilestoneTracker.UnlockedAchievements(state);

            int clearedThisSeason = 0;
            if (state.leagues != null) foreach (var league in state.leagues) if (league != null && league.cleared) clearedThisSeason++;
            m.allReward *= PrestigeTree.WinningTeamFactor(state.Node(PrestigeTree.A4), clearedThisSeason);
            m.allReward *= PrestigeTree.DividendFactor(state.Node(PrestigeTree.C4));
            m.bigPlayChance += PrestigeTree.BigPlayChance(state.Node(PrestigeTree.A3));
            m.supply *= PrestigeTree.SupplyFactor(state.Node(PrestigeTree.B1));
            m.touchdownUnits = PrestigeTree.TouchdownUnits(state.Node(PrestigeTree.B1), state.prestigeCount);
            m.cheerCooldownSeconds *= PrestigeTree.CheerCooldownFactor(state.Node(PrestigeTree.B2));
            m.autoCheer = PrestigeTree.AutoCheer(state.Node(PrestigeTree.B2));
            if (m.cheerUpgraded) m.cheerSeconds = UpgradedCheerSeconds;

            int leagueIndex = state.currentLeague - 1;
            if (config.leagues != null && leagueIndex >= 0 && leagueIndex < config.leagues.Length)
            {
                var league = config.leagues[leagueIndex];
                if (league.defenseSpeedMult > 0) m.defenseSpeedMult = league.defenseSpeedMult;
                if (league.interceptMax > 0) m.interceptMax = league.interceptMax;
                if (league.tackleCooldownMult > 0) m.tackleCooldownMult = league.tackleCooldownMult;
                m.blockResistanceAdd = league.blockResistanceAdd;
                m.defenseRating = Math.Max(0, league.defenseRating + SeasonRules.RatingChange(state));
            }
            m.defenseSpeedMult *= SeasonRules.RivalSpeedFactor(state);
            m.supply *= SeasonRules.SupplyFactor(state);
            m.rbDoubleTouchdown = SeasonRules.DoubleTouchdownChance(state, 0);
            m.wrDoubleTouchdown = SeasonRules.DoubleTouchdownChance(state, 3);
            m.failRestFactor = SeasonRules.FailRestFactor(state);
            return m;
        }

        void Apply(MilestoneUpgradeDefinition milestone, Rules rules)
        {
            if (milestone == null) return;
            double v = milestone.value;
            switch (milestone.effect)
            {
                case "rbSpeedMult": rbSpeed *= v; break;
                case "rbRewardMult": rbReward *= v; break;
                case "wrRewardMult": wrReward *= v; break;
                case "allRewardMult": allReward *= v; break;
                case "tackleImmunityAdd": tackleImmunityAdd += v; break;
                case "rbBigPlayChance": rbBigPlayChance += v; break;
                case "blockAddSeconds": blockAddSeconds += v; break;
                case "olRestAdd": olRestAdd += v; break;
                case "passSpeedMult": passSpeedMult *= v; break;
                case "passPrepareSeconds": passPrepareSeconds = Math.Min(passPrepareSeconds, v); break;
                case "interceptAdd": interceptAdd += v; break;
                case "supplyMult": supply *= v; break;
                case "supplyMaster": supply *= v; inventoryCap = rules.inventoryCap * 2; break;
                case "cheerUpgrade": cheerUpgraded = true; break;
            }
        }

        public static TacticDefinition ActiveTactic(GameConfig config, GameState state)
        {
            if (config.tactics == null || config.tactics.Length == 0) return null;
            int id = state.activeTactic;
            return id >= 0 && id < config.tactics.Length ? config.tactics[id] : config.tactics[0];
        }

        public static bool TacticUnlocked(GameConfig config, GameState state, int id)
            => config.tactics != null && id >= 0 && id < config.tactics.Length && config.tactics[id].unlockLeague <= state.highestLeague;
    }
}
