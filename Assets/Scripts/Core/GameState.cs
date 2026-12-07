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
        public GameSettings settings = new GameSettings();
        public OfflineData offline = new OfflineData();
        public LeagueProgress[] leagues = new LeagueProgress[8];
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
        static readonly long[] PointThresholds =
            { 1, 10, 30, 60, 100, 300, 600, 1000, 3000, 6000, 10000, 30000, 60000, 100000, 300000 };
        static readonly long[] CashAmounts = { 0, 30, 100, 300, 1000, 3000 };

        public bool Valid { get; }
        public int PrestigeCount { get; }
        public int TotalPoints { get; }
        public int RewardTier { get; }
        public int SupplyTier { get; }
        public int CashTier { get; }
        public int UnspentPoints => TotalPoints - RewardTier - SupplyTier - CashTier;
        public long NextPointTD => TotalPoints < PointThresholds.Length ? PointThresholds[TotalPoints] : 0;
        public double RewardMultiplier => RewardNumerator(PrestigeCount, RewardTier) / 20.0;
        public double SupplyMultiplier => SupplyFactor(SupplyTier);
        public long FirstTouchdownCoins { get; }
        public long StartingCoins => StartingCash(CashTier);

        public PrestigePreview(GameConfig config, GameState state, int rewardTier, int supplyTier, int cashTier) : this()
        {
            PrestigeCount = state.champion && state.leagues[7].cleared
                ? Math.Min(config.rules.maxPrestige, state.prestigeCount + 1)
                : state.prestigeCount;
            TotalPoints = EarnedPoints(state.lifetimeTD);
            Valid = ValidAllocation(TotalPoints, rewardTier, supplyTier, cashTier);
            RewardTier = Valid ? rewardTier : state.rewardBonusTier;
            SupplyTier = Valid ? supplyTier : state.supplyBonusTier;
            CashTier = Valid ? cashTier : state.cashBonusTier;
            FirstTouchdownCoins = TouchdownReward(config, 1, 0, PrestigeCount, RewardTier);
        }

        public static int EarnedPoints(long lifetimeTD)
        {
            int points = 0;
            while (points < PointThresholds.Length && lifetimeTD >= PointThresholds[points]) points++;
            return points;
        }

        public static bool ValidAllocation(int points, int rewardTier, int supplyTier, int cashTier)
            => rewardTier >= 0 && rewardTier <= MaxTier && supplyTier >= 0 && supplyTier <= MaxTier
                && cashTier >= 0 && cashTier <= MaxTier && rewardTier + supplyTier + cashTier <= points;
        public static long StartingCash(int tier) => CashAmounts[tier];
        public static double SupplyFactor(int tier) => (10 + tier) / 10.0;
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
        public int sampleTicks,bucketTicks,baseRateDenominatorTicks;
        public long baseCoinsNumerator;
        public int tickCursor=-1;
        public long[] tickBuckets=new long[6000];
        public void ResetSamples()
        {
            baseCoinsPerSecond = 0; sampleSeconds = 0; sampleSecond = 0; observed = false;
            sampleTicks=bucketTicks=baseRateDenominatorTicks=0;baseCoinsNumerator=0;
            tickCursor=-1;Array.Clear(tickBuckets,0,tickBuckets.Length);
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
