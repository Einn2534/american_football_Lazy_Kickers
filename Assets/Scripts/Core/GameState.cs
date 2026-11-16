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
        public int[] paidHires = new int[4];
        public int[] levels = new int[6];
        public bool[] roleUnlocked = { true, false, false, false };
        public bool[] achievements = new bool[15];
        public TutorialFlag[] tutorial = new TutorialFlag[8];
        public bool tutorialAllSkipped, champion, firstEndingSeen, seasonResultSeen;
        public string seasonId = Guid.NewGuid().ToString("N");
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
