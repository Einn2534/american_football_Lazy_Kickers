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
        public string activeTactic = "balanced";
        public bool[] milestonesPurchased = new bool[16];
        public int[] metaTiers = new int[9];
        public GameSettings settings = new GameSettings();
        public OfflineData offline = new OfflineData();
        public LeagueProgress[] leagues = new LeagueProgress[12];
        public double onlineSeconds;
        public GameState()
        {
            for (int i = 0; i < leagues.Length; i++) leagues[i] = new LeagueProgress();
            for (int i = 0; i < tutorial.Length; i++) tutorial[i] = new TutorialFlag();
        }
    }

    public readonly struct PrestigePreview
    {
        public const int MaxTier = 5;
        public const int MaxRewardTier = 10;
        public const int MaxSupplyTier = 10;
        public const int MaxCashTier = 5;
        public const int MetaNodeCount = 9;
        static readonly long[] PointThresholds =
        {
            1, 10, 30, 60, 100, 300, 600, 1000, 3000, 6000,
            10000, 30000, 60000, 100000, 300000, 600000, 1000000, 2000000, 3500000, 6000000,
            10000000, 20000000, 35000000, 60000000, 100000000
        };
        static readonly long[] CashAmounts = { 0, 100, 500, 2500, 15000, 100000 };
        static readonly int[] MetaMaxLevels = { 5, 5, 1, 3, 4, 5, 5, 3, 1 };
        static readonly int[][] MetaLevelCosts =
        {
            new[] { 1, 1, 2, 2, 3 }, // 0: A3割引
            new[] { 1, 1, 2, 2, 3 }, // 1: A4不在強化
            new[] { 2 },             // 2: B2オート応援
            new[] { 1, 2, 3 },       // 3: B3開幕＆自動昇格
            new[] { 1, 2, 2, 3 },    // 4: B4速度UP
            new[] { 1, 2, 2, 3, 3 }, // 5: C1スーパーTD
            new[] { 1, 2, 2, 3, 3 }, // 6: C2戦術マスタリー
            new[] { 2, 3, 4 },       // 7: C3設備上限解放
            new[] { 3 }              // 8: C4 EX解禁
        };
        static readonly string[] MetaNodeNames =
        {
            "コスト割引",
            "不在収益強化",
            "オート応援",
            "開幕＆自動昇格",
            "試合速度UP",
            "スーパーTD",
            "戦術マスタリー",
            "設備上限解放",
            "EXリーグ解禁"
        };

        public bool Valid { get; }
        public int PrestigeCount { get; }
        public int ThresholdPoints { get; }
        public int TotalPoints { get; }
        public int RewardTier { get; }
        public int SupplyTier { get; }
        public int CashTier { get; }
        public int[] MetaTiers { get; }
        public int TotalMetaCost { get; }
        public int UnspentPoints => TotalPoints - RewardTier - SupplyTier - CashTier - TotalMetaCost;
        public long NextPointTD => ThresholdPoints < PointThresholds.Length ? PointThresholds[ThresholdPoints] : 0;
        public double RewardMultiplier => RewardNumerator(PrestigeCount, RewardTier) / 20.0;
        public double SupplyMultiplier => SupplyFactor(SupplyTier);
        public long FirstTouchdownCoins { get; }
        public long StartingCoins => StartingCash(CashTier);

        public PrestigePreview(GameConfig config, GameState state, int rewardTier, int supplyTier, int cashTier)
            : this(config, state, rewardTier, supplyTier, cashTier, state?.metaTiers)
        {
        }

        public PrestigePreview(GameConfig config, GameState state, int rewardTier, int supplyTier, int cashTier, int[] metaTiers) : this()
        {
            bool baseFinalCleared = state.leagues != null && state.leagues.Length > 7 && state.leagues[7].cleared;
            PrestigeCount = state.champion && baseFinalCleared
                ? Math.Min(config.rules.maxPrestige, state.prestigeCount + 1)
                : state.prestigeCount;
            ThresholdPoints = EarnedPoints(state.lifetimeTD);
            TotalPoints = EarnedPoints(state.lifetimeTD, state.prestigeCount);
            int[] requestedMeta = CopyMetaTiers(metaTiers);
            Valid = ValidAllocation(TotalPoints, rewardTier, supplyTier, cashTier, requestedMeta);
            RewardTier = Valid ? rewardTier : state.rewardBonusTier;
            SupplyTier = Valid ? supplyTier : state.supplyBonusTier;
            CashTier = Valid ? cashTier : state.cashBonusTier;
            MetaTiers = Valid ? requestedMeta : CopyMetaTiers(state.metaTiers);
            TotalMetaCost = ComputeMetaCostTotal(MetaTiers);
            FirstTouchdownCoins = TouchdownReward(config, 1, 0, PrestigeCount, RewardTier);
        }

        public static int EarnedPoints(long lifetimeTD)
        {
            int points = 0;
            while (points < PointThresholds.Length && lifetimeTD >= PointThresholds[points]) points++;
            return points;
        }

        public static int EarnedPoints(long lifetimeTD, int prestigeCount)
            => EarnedPoints(lifetimeTD) + Math.Max(0, prestigeCount) * 3;

        public static bool ValidAllocation(int points, int rewardTier, int supplyTier, int cashTier)
            => ValidAllocation(points, rewardTier, supplyTier, cashTier, null);

        public static bool ValidAllocation(int points, int rewardTier, int supplyTier, int cashTier, int[] metaTiers)
        {
            if (rewardTier < 0 || rewardTier > MaxRewardTier
                || supplyTier < 0 || supplyTier > MaxSupplyTier
                || cashTier < 0 || cashTier > MaxCashTier)
                return false;
            int metaCost = 0;
            if (metaTiers != null)
            {
                if (metaTiers.Length != MetaNodeCount) return false;
                for (int i = 0; i < MetaNodeCount; i++)
                {
                    int tier = metaTiers[i];
                    if (tier < 0 || tier > MetaMaxLevel(i)) return false;
                    for (int lv = 1; lv <= tier; lv++) metaCost += MetaCost(i, lv);
                }
            }
            return rewardTier + supplyTier + cashTier + metaCost <= points;
        }

        public static int MetaMaxLevel(int idx)
            => idx >= 0 && idx < MetaMaxLevels.Length ? MetaMaxLevels[idx] : 0;

        public static int MetaCost(int idx, int level)
        {
            if (idx < 0 || idx >= MetaLevelCosts.Length || level < 1) return 0;
            var costs = MetaLevelCosts[idx];
            return level <= costs.Length ? costs[level - 1] : 0;
        }

        public static string MetaNodeName(int idx)
            => idx >= 0 && idx < MetaNodeNames.Length ? MetaNodeNames[idx] : string.Empty;

        public static double CostDiscountFactor(int tier)
            => 1.0 - Clamp(tier, 0, MetaMaxLevels[0]) * 0.05;

        public static double OfflineEfficiency(GameConfig c, int tier)
        {
            double baseEff = c?.rules != null ? c.rules.offlineEfficiency : 0.5;
            return Math.Min(1.0, baseEff + Clamp(tier, 0, MetaMaxLevels[1]) * 0.08);
        }

        public static double OfflineEfficiency(GameConfig c, int[] metaTiers)
            => OfflineEfficiency(c, GetMetaTier(metaTiers, 1));

        public static int OfflineCapSeconds(GameConfig c, int tier)
        {
            int baseCap = c?.rules != null ? c.rules.offlineCap : 28800;
            return baseCap + Clamp(tier, 0, MetaMaxLevels[1]) * 7200;
        }

        public static int OfflineCapSeconds(GameConfig c, int[] metaTiers)
            => OfflineCapSeconds(c, GetMetaTier(metaTiers, 1));

        public static double SimulationSpeedFactor(int tier)
            => 1.0 + Clamp(tier, 0, MetaMaxLevels[4]) * 0.15;

        public static double SuperTdChance(int tier)
            => Clamp(tier, 0, MetaMaxLevels[5]) * 0.04;

        public static double TacticMasteryFactor(int tier)
            => 1.0 + Clamp(tier, 0, MetaMaxLevels[6]) * 0.1;

        public static int MaxUpgradeLevel(int baseMax, int tier)
            => baseMax + Clamp(tier, 0, MetaMaxLevels[7]) * 5;

        public static bool ExUnlocked(int[] metaTiers)
            => GetMetaTier(metaTiers, 8) > 0;

        public static long StartingCash(int tier) => CashAmounts[Clamp(tier, 0, MaxCashTier)];
        public static double SupplyFactor(int tier) => (10 + tier) / 10.0;
        // Keep both multipliers exact until the final division into whole coins.
        static int RewardNumerator(int prestigeCount, int rewardTier) => (4 + prestigeCount) * (5 + rewardTier);
        public static long TouchdownReward(GameConfig config, int league, int level, int prestigeCount, int rewardTier)
            => config.leagues[league - 1].multiplier * (long)(config.rules.baseReward + level)
                * RewardNumerator(prestigeCount, rewardTier) / 20;

        static int GetMetaTier(int[] metaTiers, int idx)
            => metaTiers != null && idx >= 0 && idx < metaTiers.Length ? metaTiers[idx] : 0;

        static int[] CopyMetaTiers(int[] source)
        {
            var copy = new int[MetaNodeCount];
            if (source != null) Array.Copy(source, copy, Math.Min(source.Length, MetaNodeCount));
            return copy;
        }

        static int ComputeMetaCostTotal(int[] metaTiers)
        {
            if (metaTiers == null) return 0;
            int total = 0;
            int len = Math.Min(metaTiers.Length, MetaNodeCount);
            for (int i = 0; i < len; i++)
            {
                int lvMax = Math.Min(metaTiers[i], MetaMaxLevel(i));
                for (int lv = 1; lv <= lvMax; lv++) total += MetaCost(i, lv);
            }
            return total;
        }

        static int Clamp(int value, int min, int max) => value < min ? min : (value > max ? max : value);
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
