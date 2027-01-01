using System;

namespace LazyKickers.Core
{
    [Serializable] public sealed class LeagueProgress
    {
        public long td, earnedCoins;
        public bool cleared;
    }

    [Serializable] public sealed class GameState
    {
        public long coins, lifetimeTD, lifetimeIncome;
        public long lifetimeOfflineIncome, blocks, catches, passAttempts, seasonTD, seasonIncome;
        public long[] roleTD = new long[4];
        public long[] seasonRoleTD = new long[4];
        public const int LeagueCount = 20;
        public int currentLeague = 1, highestLeague = 1, prestigeCount;
        // Legacy prestige tiers. SaveCodec moves them into prestigeNodes and leaves them at zero.
        public int rewardBonusTier, supplyBonusTier, cashBonusTier;
        public int[] paidHires = new int[4];
        public int[] levels = new int[6];
        public bool[] roleUnlocked = { true, false, false, false };
        public bool[] achievements = new bool[15];
        public TutorialFlag[] tutorial = new TutorialFlag[8];
        public bool tutorialAllSkipped, champion, firstEndingSeen, seasonResultSeen;
        public string seasonId = Guid.NewGuid().ToString("N");
        public string lastClubRewardId;
        public string savedAtUtc = DateTime.UtcNow.ToString("O"), accountedThroughUtc = DateTime.UtcNow.ToString("O");
        public string lastSessionState = "running";
        public double cheerCooldownRemaining, seasonSeconds, firstClearSeconds = -1;
        public double adBoostRemaining, shopRewardCooldownRemaining;
        public long lastOfflineDoubledSequence;
        public bool adFreeBoostOwned;
        public int activeTactic;
        public int[] prestigeNodes = new int[PrestigeTree.NodeCount];
        // Banked stars from league clears (PrestigeTree.LeagueStars). The tree spends against this total.
        public long prestigeStars;
        public bool[] autoFlags = new bool[3];
        public int exFirstClearMask;
        // Restricted season (SeasonRules): the rule binding this season, and the levels cleared per rule.
        public int seasonRule;
        public int[] ruleClears = new int[SeasonRules.Count];
        public GameSettings settings = new GameSettings();
        public OfflineData offline = new OfflineData();
        public LeagueProgress[] leagues = new LeagueProgress[LeagueCount];
        public double onlineSeconds;
        public GameState()
        {
            for (int i = 0; i < leagues.Length; i++) leagues[i] = new LeagueProgress();
            for (int i = 0; i < tutorial.Length; i++) tutorial[i] = new TutorialFlag();
        }
        public int Node(int node) => PrestigeTree.Level(prestigeNodes, node);
    }

    /// <summary>Three branches (A attack, B tempo, C economy) of four nodes each.</summary>
    public static class PrestigeTree
    {
        public const int NodeCount = 12;
        public const int A1 = 0, A2 = 1, A3 = 2, A4 = 3, B1 = 4, B2 = 5, B3 = 6, B4 = 7, C1 = 8, C2 = 9, C3 = 10, C4 = 11;
        /// <summary>Numeric nodes have no designed ceiling; this bound only keeps saves and arrays finite.</summary>
        public const int UnlimitedLevel = 999;
        /// <summary>Each level costs 1.5 times the previous one (tier base 1–4, rounded up).</summary>
        public const double CostGrowth = 1.5;
        public const long StarCap = 9000000000000000;
        const int U = UnlimitedLevel;
        // A2/B2/B3/B4/C2 unlock fixed features, so they keep their designed steps.
        static readonly int[] MaxLevels = { U, 2, U, U, U, 2, 3, 2, U, 3, U, U };
        static readonly int[] ParentLevels = { 0, 2, 1, 2, 0, 2, 1, 1, 0, 2, 1, 2 };
        static readonly string[] Names =
        {
            "A1 報酬強化", "A2 初期ロール解禁", "A3 ビッグプレイ体質", "A4 常勝軍団",
            "B1 ボール供給強化", "B2 オート応援", "B3 オート運営", "B4 序盤スキップ",
            "C1 初期資金", "C2 オフライン強化", "C3 割引スカウト", "C4 クラブ配当"
        };
        static readonly long[][] CumulativeCosts = BuildCumulativeCosts();
        static readonly int[] OfflineCapHours = { 8, 12, 18, 24 };
        static readonly int[] OfflineEfficiencyPercent = { 50, 60, 70, 80 };

        static long[][] BuildCumulativeCosts()
        {
            var tables = new long[4][];
            for (int tier = 0; tier < 4; tier++)
            {
                var table = new long[UnlimitedLevel + 1];
                double step = tier + 1;
                for (int level = 1; level <= UnlimitedLevel; level++)
                {
                    long cost = step >= StarCap ? StarCap : (long)Math.Ceiling(step);
                    table[level] = Saturate(table[level - 1], cost);
                    step *= CostGrowth;
                }
                tables[tier] = table;
            }
            return tables;
        }
        static long Saturate(long value, long add) => add >= StarCap - value ? StarCap : value + add;

        public static int Level(int[] nodes, int node)
            => nodes != null && node >= 0 && node < nodes.Length && node < NodeCount ? nodes[node] : 0;
        public static int MaxLevel(int node) => node >= 0 && node < NodeCount ? MaxLevels[node] : 0;
        public static bool Unlimited(int node) => MaxLevel(node) == UnlimitedLevel;
        public static int Parent(int node) => node >= 0 && node < NodeCount && node % 4 != 0 ? node - 1 : -1;
        public static int ParentLevel(int node) => node >= 0 && node < NodeCount ? ParentLevels[node] : 0;
        public static string Name(int node) => node >= 0 && node < NodeCount ? Names[node] : string.Empty;
        /// <summary>Stars for one level: tier 1 pays 1, 2, 3, 4, 6, 8, 12, 18 …; deeper tiers start at 2, 3 or 4.</summary>
        public static long Cost(int node, int level)
        {
            if (node < 0 || node >= NodeCount || level < 1 || level > MaxLevels[node]) return 0;
            var table = CumulativeCosts[node % 4];
            return table[level] >= StarCap ? StarCap : table[level] - table[level - 1];
        }
        public static long TotalCost(int[] nodes)
        {
            long total = 0;
            for (int i = 0; i < NodeCount; i++)
            {
                int lv = Math.Min(Math.Max(0, Level(nodes, i)), MaxLevels[i]);
                total = Saturate(total, CumulativeCosts[i % 4][lv]);
            }
            return total;
        }
        public static bool PrerequisiteMet(int[] nodes, int node)
        {
            int parent = Parent(node);
            return parent < 0 || Level(nodes, parent) >= ParentLevels[node];
        }
        public static bool ValidShape(int[] nodes)
        {
            if (nodes == null || nodes.Length != NodeCount) return false;
            for (int i = 0; i < NodeCount; i++)
            {
                if (nodes[i] < 0 || nodes[i] > MaxLevels[i]) return false;
                if (nodes[i] > 0 && !PrerequisiteMet(nodes, i)) return false;
            }
            return true;
        }
        public static int[] Copy(int[] source)
        {
            var copy = new int[NodeCount];
            if (source != null) Array.Copy(source, copy, Math.Min(source.Length, NodeCount));
            return copy;
        }

        // ---- Stars ----
        /// <summary>
        /// Every league cleared in a season pays 2^(L-1) stars: L1 = 1, L2 = 2 … L8 = 128, EX12 (L20) = 524,288.
        /// C4 adds 25% per level. Stars are banked, never spent, and the tree is re-allocated each season.
        /// </summary>
        public static long LeagueStars(int league, int c4)
        {
            if (league < 1 || league > 62) return 0;
            long baseStars = 1L << (league - 1);
            long percent = 100 + 25L * Clamp(c4, 0, MaxLevels[C4]);
            return baseStars > StarCap / percent ? StarCap : baseStars * percent / 100;
        }
        public static long EarnedPoints(GameState state) => state == null ? 0 : Math.Max(0, state.prestigeStars);
        public static bool ValidAllocation(GameState state, int[] nodes)
            => ValidShape(nodes) && TotalCost(nodes) <= EarnedPoints(state);

        // Before the star bank, points came from lifetime-TD thresholds plus one-time EX bonuses.
        static readonly long[] LegacyBaseThresholds =
            { 1, 10, 30, 60, 100, 300, 600, 1000, 3000, 6000, 10000, 30000, 60000, 100000, 300000 };
        static readonly int[] LegacyExClearBonus = { 3, 4, 4, 5 };
        /// <summary>Stars an old save already earned: its old points plus this season's cleared leagues.</summary>
        public static long LegacyStars(GameState state)
        {
            if (state == null) return 0;
            long td = Math.Max(0, state.lifetimeTD);
            long percent = 100 + 25 * Clamp(Level(state.prestigeNodes, C4), 0, 3);
            long pointTD = td > long.MaxValue / percent ? long.MaxValue : td * percent / 100;
            long stars = 0;
            foreach (long threshold in LegacyBaseThresholds) if (pointTD >= threshold) stars++;
            for (long value = 1000000; value > 0 && value <= StarCap; value *= 10)
            {
                if (pointTD >= value) stars++;
                if (value * 3 <= StarCap && pointTD >= value * 3) stars++;
            }
            for (int i = 0; i < LegacyExClearBonus.Length; i++)
                if ((state.exFirstClearMask & (1 << i)) != 0) stars += LegacyExClearBonus[i];
            if (state.leagues != null)
                for (int i = 0; i < state.leagues.Length; i++)
                    if (state.leagues[i] != null && state.leagues[i].cleared)
                        stars = Saturate(stars, LeagueStars(i + 1, Level(state.prestigeNodes, C4)));
            return stars;
        }

        /// <summary>Removes levels from the deepest nodes until the allocation is affordable and well formed.</summary>
        public static int[] Sanitize(GameState state, int[] nodes)
        {
            var result = Copy(nodes);
            for (int i = 0; i < NodeCount; i++) result[i] = Clamp(result[i], 0, MaxLevels[i]);
            for (int i = 0; i < NodeCount; i++) if (result[i] > 0 && !PrerequisiteMet(result, i)) result[i] = 0;
            while (TotalCost(result) > EarnedPoints(state))
            {
                int victim = -1;
                for (int tier = 3; tier >= 0 && victim < 0; tier--)
                    for (int branch = 2; branch >= 0 && victim < 0; branch--)
                        if (result[branch * 4 + tier] > 0) victim = branch * 4 + tier;
                if (victim < 0) break;
                result[victim]--;
                for (int i = 0; i < NodeCount; i++) if (result[i] > 0 && !PrerequisiteMet(result, i)) result[i] = 0;
            }
            return result;
        }

        // ---- Effects ----
        public static double SupplyFactor(int b1) => (10 + Clamp(b1, 0, MaxLevels[B1])) / 10.0;
        /// <summary>
        /// Touchdowns counted per score, in twentieths of a TD (20 = one TD): +20% per B1 level,
        /// times the same champion factor as coins (+25% per championship).
        /// </summary>
        public const int TouchdownUnit = 20;
        public static int TouchdownUnits(int b1, int prestigeCount)
            => (5 + Clamp(b1, 0, MaxLevels[B1])) * (4 + Math.Max(0, prestigeCount));
        /// <summary>4% at Lv1, approaching 40% with diminishing steps.</summary>
        public static double BigPlayChance(int a3) => 0.4 * (1 - Math.Pow(0.9, Clamp(a3, 0, MaxLevels[A3])));
        public static double WinningTeamFactor(int a4, int clearedLeagues) => 1.0 + Clamp(a4, 0, MaxLevels[A4]) * 0.15 * Math.Max(0, clearedLeagues);
        public static double DividendFactor(int c4) => 1.0 + Clamp(c4, 0, MaxLevels[C4]) * 0.25;
        /// <summary>8% off per level, compounding, never below 20% of the price.</summary>
        public static double CostFactor(int c3) => Math.Max(0.2, Math.Pow(0.92, Clamp(c3, 0, MaxLevels[C3])));
        public static double CheerCooldownFactor(int b2) => b2 >= 2 ? 0.7 : 1.0;
        public static bool AutoCheer(int b2) => b2 >= 1;
        public static int OfflineCapSeconds(int c2) => OfflineCapHours[Clamp(c2, 0, MaxLevels[C2])] * 3600;
        public static double OfflineEfficiency(int c2) => OfflineEfficiencyPercent[Clamp(c2, 0, MaxLevels[C2])] / 100.0;
        /// <summary>0, 30, 100, 300, 1,000, 3,000, 10,000 … coins on a 1-3-10 scale, times (1 + champion count).</summary>
        public static long StartingCash(int c1, int prestigeCount)
        {
            int level = Clamp(c1, 0, MaxLevels[C1]);
            if (level == 0) return 0;
            long amount = level % 2 == 1 ? 3 : 1;
            int exponent = level % 2 == 1 ? (level + 1) / 2 : level / 2 + 1;
            for (int i = 0; i < exponent && amount < StarCap; i++) amount = amount > StarCap / 10 ? StarCap : amount * 10;
            long factor = 1 + Math.Max(0, prestigeCount);
            return amount > StarCap / factor ? StarCap : amount * factor;
        }
        /// <summary>B4: Lv1 halves L1–L3 goals, Lv2 halves L1–L5 goals.</summary>
        public static bool HalvesLeague(int b4, int league) => (b4 >= 1 && league <= 3) || (b4 >= 2 && league <= 5);
        public static string Describe(int node, int level)
        {
            switch (node)
            {
                case A1: return $"全TD報酬 +{level * 20:N0}%";
                case A2: return level >= 2 ? "開幕からOL・QB・WR解禁" : level == 1 ? "開幕からOL解禁" : "開幕ロールを解禁";
                case A3: return $"ビッグプレイ率 +{BigPlayChance(level) * 100:F1}%（報酬3倍）";
                case A4: return $"今季クリア1リーグごとにTD報酬 +{level * 15:N0}%";
                case B1: return $"ボール供給 +{level * 10:N0}%・TD数 +{level * 20:N0}%";
                case B2: return level >= 2 ? "応援を自動発動・CD -30%" : level == 1 ? "応援を自動発動" : "応援の自動化";
                case B3: return level >= 3 ? "自動雇用・強化・昇格" : level == 2 ? "自動雇用・強化" : level == 1 ? "自動雇用" : "オート運営";
                case B4: return level >= 2 ? "L1〜L5の目標を半減" : level == 1 ? "L1〜L3の目標を半減" : "序盤リーグの目標を半減";
                case C1: return $"開幕コイン {StartingCash(level, 0):N0}×(1+優勝特典)";
                case C2: return $"不在上限 {OfflineCapHours[Clamp(level, 0, 3)]}時間・効率 {OfflineEfficiencyPercent[Clamp(level, 0, 3)]}%";
                case C3: return $"雇用・強化 -{(1 - CostFactor(level)) * 100:F1}%";
                case C4: return $"全収益 +{level * 25:N0}%・獲得★ +{level * 25:N0}%";
                default: return string.Empty;
            }
        }
        static int Clamp(int value, int min, int max) => value < min ? min : (value > max ? max : value);
    }

    public readonly struct PrestigePreview
    {
        public bool Valid { get; }
        public int PrestigeCount { get; }
        public long TotalPoints { get; }
        public long SpentPoints { get; }
        public int[] Nodes { get; }
        /// <summary>The first league not yet cleared this season, or 0 when every league is cleared.</summary>
        public int NextStarLeague { get; }
        /// <summary>Stars that league pays at the current C4 level.</summary>
        public long NextLeagueStars { get; }
        public long NextLeagueTD { get; }
        public long NextLeagueRequiredTD { get; }
        public long FirstTouchdownCoins { get; }
        public long StartingCoins { get; }
        /// <summary>SeasonRules id for the new season.</summary>
        public int Rule { get; }
        public long UnspentPoints => TotalPoints - SpentPoints;
        public double RewardMultiplier => RewardNumerator(PrestigeCount, PrestigeTree.Level(Nodes, PrestigeTree.A1)) / 20.0;
        public double SupplyMultiplier => PrestigeTree.SupplyFactor(PrestigeTree.Level(Nodes, PrestigeTree.B1));
        public double TouchdownMultiplier => PrestigeTree.TouchdownUnits(PrestigeTree.Level(Nodes, PrestigeTree.B1), PrestigeCount) / (double)PrestigeTree.TouchdownUnit;

        public PrestigePreview(GameConfig config, GameState state, int[] nodes, int rule = SeasonRules.None) : this()
        {
            bool baseFinalCleared = state.leagues != null && state.leagues.Length > 7 && state.leagues[7].cleared;
            PrestigeCount = state.champion && baseFinalCleared
                ? Math.Min(config.rules.maxPrestige, state.prestigeCount + 1)
                : state.prestigeCount;
            var requested = PrestigeTree.Copy(nodes ?? state.prestigeNodes);
            Valid = nodes != null && nodes.Length == PrestigeTree.NodeCount && PrestigeTree.ValidAllocation(state, requested)
                && SeasonRules.CanChoose(state, rule, PrestigeCount);
            Rule = Valid ? rule : SeasonRules.None;
            Nodes = Valid ? requested : PrestigeTree.Copy(state.prestigeNodes);
            TotalPoints = PrestigeTree.EarnedPoints(state);
            SpentPoints = PrestigeTree.TotalCost(Nodes);
            int available = Math.Min(config.availableLeagues, Math.Min(config.leagues.Length, state.leagues?.Length ?? 0));
            for (int i = 0; i < available; i++)
            {
                if (state.leagues[i] == null || state.leagues[i].cleared) continue;
                int league = i + 1;
                NextStarLeague = league;
                NextLeagueStars = PrestigeTree.LeagueStars(league, state.Node(PrestigeTree.C4));
                NextLeagueTD = state.leagues[i].td;
                long required = config.leagues[i].requiredTD;
                NextLeagueRequiredTD = PrestigeTree.HalvesLeague(state.Node(PrestigeTree.B4), league) ? Math.Max(1, required / 2) : required;
                break;
            }
            FirstTouchdownCoins = TouchdownReward(config, 1, 0, PrestigeCount, PrestigeTree.Level(Nodes, PrestigeTree.A1));
            StartingCoins = Rule != SeasonRules.None ? 0 : PrestigeTree.StartingCash(PrestigeTree.Level(Nodes, PrestigeTree.C1), PrestigeCount);
        }

        // Keep both multipliers exact until the final division into whole coins.
        static int RewardNumerator(int prestigeCount, int rewardTier) => (4 + prestigeCount) * (5 + rewardTier);
        public static long TouchdownReward(GameConfig config, int league, int level, int prestigeCount, int rewardTier)
            => config.leagues[league - 1].multiplier * (long)(config.rules.baseReward + level)
                * RewardNumerator(prestigeCount, rewardTier) / 20;
    }

    [Serializable] public sealed class TutorialFlag { public bool shown, completed, skipped; }
    [Serializable] public sealed class GameSettings
    {
        public float masterVolume = .8f, musicVolume = .7f, effectsVolume = .8f;
        public bool fullscreen, reducedEffects, shake = true, numbers = true;
        public int width = 1920, height = 1080, uiScale = 100;
    }
    [Serializable] public sealed class OfflineData
    {
        public double baseCoinsPerSecond, sampleSeconds;
        public long claimSequence, sampleSecond;
        public long[] baseBuckets = new long[300];
        public bool observed;
        public int sampleTicks, bucketTicks, baseRateDenominatorTicks;
        public long baseCoinsNumerator;
        public int tickCursor = -1;
        public long[] tickBuckets = new long[6000];
        // Touchdowns before ad boosts, in twentieths, one bucket per second of the same clock.
        public long[] touchdownBuckets = new long[300];
        public int touchdownSampleTicks, touchdownRateTicks;
        public long touchdownRateUnits;
        public void ResetSamples()
        {
            touchdownSampleTicks = touchdownRateTicks = 0; touchdownRateUnits = 0;
            Array.Clear(touchdownBuckets, 0, touchdownBuckets.Length);
            baseCoinsPerSecond = 0; sampleSeconds = 0; sampleSecond = 0; observed = false;
            sampleTicks = bucketTicks = baseRateDenominatorTicks = 0; baseCoinsNumerator = 0;
            tickCursor = -1; Array.Clear(tickBuckets, 0, tickBuckets.Length);
            Array.Clear(baseBuckets, 0, baseBuckets.Length);
        }
    }

    public static class Amount
    {
        public static long Add(long value, long amount, long cap)
        {
            if (value < 0 || amount < 0 || cap < 0 || value > cap) throw new ArgumentOutOfRangeException();
            return amount >= cap - value ? cap : value + amount;
        }
    }
}
