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
        public bool[] autoFlags = new bool[3];
        public int exFirstClearMask;
        public GameSettings settings = new GameSettings();
        public OfflineData offline = new OfflineData();
        public LeagueProgress[] leagues = new LeagueProgress[12];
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
        static readonly int[] MaxLevels = { 5, 2, 3, 3, 5, 2, 3, 2, 5, 3, 3, 3 };
        static readonly int[] ParentLevels = { 0, 2, 1, 2, 0, 2, 1, 1, 0, 2, 1, 2 };
        static readonly string[] Names =
        {
            "A1 報酬強化", "A2 初期ロール解禁", "A3 ビッグプレイ体質", "A4 常勝軍団",
            "B1 ボール供給強化", "B2 オート応援", "B3 オート運営", "B4 序盤スキップ",
            "C1 初期資金", "C2 オフライン強化", "C3 割引スカウト", "C4 クラブ配当"
        };
        static readonly long[] BaseThresholds =
            { 1, 10, 30, 60, 100, 300, 600, 1000, 3000, 6000, 10000, 30000, 60000, 100000, 300000 };
        static readonly long[] PointThresholds = BuildThresholds();
        static readonly int[] ExClearBonus = { 3, 4, 4, 5 };
        static readonly long[] CashAmounts = { 0, 30, 100, 300, 1000, 3000 };
        static readonly int[] OfflineCapHours = { 8, 12, 18, 24 };
        static readonly int[] OfflineEfficiencyPercent = { 50, 60, 70, 80 };

        static long[] BuildThresholds()
        {
            var list = new System.Collections.Generic.List<long>(BaseThresholds);
            // After 300,000 TD the thresholds continue on a 1-3-10 logarithmic scale.
            for (long value = 1000000; value > 0 && value <= 9000000000000000; value *= 10)
            {
                list.Add(value);
                if (value * 3 <= 9000000000000000) list.Add(value * 3);
            }
            return list.ToArray();
        }

        public static int Level(int[] nodes, int node)
            => nodes != null && node >= 0 && node < nodes.Length && node < NodeCount ? nodes[node] : 0;
        public static int MaxLevel(int node) => node >= 0 && node < NodeCount ? MaxLevels[node] : 0;
        public static int Parent(int node) => node >= 0 && node < NodeCount && node % 4 != 0 ? node - 1 : -1;
        public static int ParentLevel(int node) => node >= 0 && node < NodeCount ? ParentLevels[node] : 0;
        public static string Name(int node) => node >= 0 && node < NodeCount ? Names[node] : string.Empty;
        /// <summary>Each level of a deeper node costs more: tier 1 = 1 point, tier 4 = 4 points.</summary>
        public static int Cost(int node, int level) => node >= 0 && node < NodeCount && level >= 1 && level <= MaxLevels[node] ? node % 4 + 1 : 0;
        public static int TotalCost(int[] nodes)
        {
            int total = 0;
            for (int i = 0; i < NodeCount; i++)
            {
                int lv = Math.Min(Math.Max(0, Level(nodes, i)), MaxLevels[i]);
                total += lv * (i % 4 + 1);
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

        // ---- Points ----
        public static long PointTD(long lifetimeTD, int c4)
        {
            if (lifetimeTD <= 0) return 0;
            int percent = 100 + 25 * Clamp(c4, 0, MaxLevels[C4]);
            return lifetimeTD > long.MaxValue / percent ? long.MaxValue : lifetimeTD * percent / 100;
        }
        public static int ThresholdPoints(long pointTD)
        {
            int points = 0;
            while (points < PointThresholds.Length && pointTD >= PointThresholds[points]) points++;
            return points;
        }
        public static long NextThreshold(long pointTD)
        {
            int points = ThresholdPoints(pointTD);
            return points < PointThresholds.Length ? PointThresholds[points] : 0;
        }
        public static int ExBonusPoints(int mask)
        {
            int points = 0;
            for (int i = 0; i < ExClearBonus.Length; i++) if ((mask & (1 << i)) != 0) points += ExClearBonus[i];
            return points;
        }
        public static int ExClearBonusFor(int league) => league >= 9 && league <= 12 ? ExClearBonus[league - 9] : 0;
        public static int EarnedPoints(GameState state, int[] nodes)
            => state == null ? 0 : ThresholdPoints(PointTD(state.lifetimeTD, Level(nodes, C4))) + ExBonusPoints(state.exFirstClearMask);
        public static bool ValidAllocation(GameState state, int[] nodes)
            => ValidShape(nodes) && TotalCost(nodes) <= EarnedPoints(state, nodes);

        /// <summary>Removes levels from the deepest nodes until the allocation is affordable and well formed.</summary>
        public static int[] Sanitize(GameState state, int[] nodes)
        {
            var result = Copy(nodes);
            for (int i = 0; i < NodeCount; i++) result[i] = Clamp(result[i], 0, MaxLevels[i]);
            for (int i = 0; i < NodeCount; i++) if (result[i] > 0 && !PrerequisiteMet(result, i)) result[i] = 0;
            for (int guard = 0; guard < 200 && TotalCost(result) > EarnedPoints(state, result); guard++)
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
        public static double BigPlayChance(int a3) => Clamp(a3, 0, MaxLevels[A3]) * 0.04;
        public static double WinningTeamFactor(int a4, int clearedLeagues) => 1.0 + Clamp(a4, 0, MaxLevels[A4]) * 0.15 * Math.Max(0, clearedLeagues);
        public static double DividendFactor(int c4) => 1.0 + Clamp(c4, 0, MaxLevels[C4]) * 0.25;
        public static double CostFactor(int c3) => 1.0 - Clamp(c3, 0, MaxLevels[C3]) * 0.08;
        public static double CheerCooldownFactor(int b2) => b2 >= 2 ? 0.7 : 1.0;
        public static bool AutoCheer(int b2) => b2 >= 1;
        public static int OfflineCapSeconds(int c2) => OfflineCapHours[Clamp(c2, 0, MaxLevels[C2])] * 3600;
        public static double OfflineEfficiency(int c2) => OfflineEfficiencyPercent[Clamp(c2, 0, MaxLevels[C2])] / 100.0;
        public static long StartingCash(int c1, int prestigeCount)
        {
            long amount = CashAmounts[Clamp(c1, 0, MaxLevels[C1])];
            return amount * (1 + Math.Max(0, prestigeCount));
        }
        /// <summary>B4: Lv1 halves L1–L3 goals, Lv2 halves L1–L5 goals.</summary>
        public static bool HalvesLeague(int b4, int league) => (b4 >= 1 && league <= 3) || (b4 >= 2 && league <= 5);
        public static string Describe(int node, int level)
        {
            switch (node)
            {
                case A1: return $"全TD報酬 +{level * 20}%";
                case A2: return level >= 2 ? "開幕からOL・QB・WR解禁" : level == 1 ? "開幕からOL解禁" : "開幕ロールを解禁";
                case A3: return $"ビッグプレイ率 +{level * 4}%（報酬3倍）";
                case A4: return $"今季クリア1リーグごとにTD報酬 +{level * 15}%";
                case B1: return $"ボール供給 +{level * 10}%";
                case B2: return level >= 2 ? "応援を自動発動・CD -30%" : level == 1 ? "応援を自動発動" : "応援の自動化";
                case B3: return level >= 3 ? "自動雇用・強化・昇格" : level == 2 ? "自動雇用・強化" : level == 1 ? "自動雇用" : "オート運営";
                case B4: return level >= 2 ? "L1〜L5の目標を半減" : level == 1 ? "L1〜L3の目標を半減" : "序盤リーグの目標を半減";
                case C1: return $"開幕コイン {StartingCash(level, 0):N0}×(1+優勝特典)";
                case C2: return $"不在上限 {OfflineCapHours[Clamp(level, 0, 3)]}時間・効率 {OfflineEfficiencyPercent[Clamp(level, 0, 3)]}%";
                case C3: return $"雇用・強化 -{level * 8}%";
                case C4: return $"全収益 +{level * 25}%・★用TD +{level * 25}%";
                default: return string.Empty;
            }
        }
        static int Clamp(int value, int min, int max) => value < min ? min : (value > max ? max : value);
    }

    public readonly struct PrestigePreview
    {
        public bool Valid { get; }
        public int PrestigeCount { get; }
        public int TotalPoints { get; }
        public int SpentPoints { get; }
        public int[] Nodes { get; }
        public long PointTD { get; }
        public long NextPointTD { get; }
        public long FirstTouchdownCoins { get; }
        public long StartingCoins { get; }
        public int UnspentPoints => TotalPoints - SpentPoints;
        public double RewardMultiplier => RewardNumerator(PrestigeCount, PrestigeTree.Level(Nodes, PrestigeTree.A1)) / 20.0;
        public double SupplyMultiplier => PrestigeTree.SupplyFactor(PrestigeTree.Level(Nodes, PrestigeTree.B1));

        public PrestigePreview(GameConfig config, GameState state, int[] nodes) : this()
        {
            bool baseFinalCleared = state.leagues != null && state.leagues.Length > 7 && state.leagues[7].cleared;
            PrestigeCount = state.champion && baseFinalCleared
                ? Math.Min(config.rules.maxPrestige, state.prestigeCount + 1)
                : state.prestigeCount;
            var requested = PrestigeTree.Copy(nodes ?? state.prestigeNodes);
            Valid = nodes != null && nodes.Length == PrestigeTree.NodeCount && PrestigeTree.ValidAllocation(state, requested);
            Nodes = Valid ? requested : PrestigeTree.Copy(state.prestigeNodes);
            TotalPoints = PrestigeTree.EarnedPoints(state, Nodes);
            SpentPoints = PrestigeTree.TotalCost(Nodes);
            PointTD = PrestigeTree.PointTD(state.lifetimeTD, PrestigeTree.Level(Nodes, PrestigeTree.C4));
            NextPointTD = PrestigeTree.NextThreshold(PointTD);
            FirstTouchdownCoins = TouchdownReward(config, 1, 0, PrestigeCount, PrestigeTree.Level(Nodes, PrestigeTree.A1));
            StartingCoins = PrestigeTree.StartingCash(PrestigeTree.Level(Nodes, PrestigeTree.C1), PrestigeCount);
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
        public void ResetSamples()
        {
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
