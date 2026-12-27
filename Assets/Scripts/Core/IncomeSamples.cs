using System;
using System.Globalization;

namespace LazyKickers.Core
{
    // One-second aggregates plus a fixed tick ring keep both window edges exact between seconds.
    public static class IncomeSamples
    {
        const int TicksPerSecond = 20, WindowTicks = 6000, ShortWindowTicks = 1200;
        public static void AdvanceTick(OfflineData data)
        {
            if (data.tickCursor < 0)
            {
                // A supported older save without tick detail starts a fresh observation window.
                Array.Clear(data.baseBuckets, 0, data.baseBuckets.Length);
            }
            data.tickCursor = (data.tickCursor + 1) % WindowTicks;
            int bucket = data.tickCursor / TicksPerSecond;
            data.baseBuckets[bucket] -= data.tickBuckets[data.tickCursor]; data.tickBuckets[data.tickCursor] = 0;
            data.sampleSecond = bucket; data.bucketTicks = data.tickCursor % TicksPerSecond + 1;
            data.sampleTicks = Math.Min(WindowTicks, data.sampleTicks + 1);
            data.sampleSeconds = data.sampleTicks / (double)TicksPerSecond;
            if (data.bucketTicks == 1) data.touchdownBuckets[bucket] = 0;
            data.touchdownSampleTicks = Math.Min(WindowTicks, data.touchdownSampleTicks + 1);
        }
        /// <summary>Counts a score in twentieths of a TD, before the ad boost, for the offline TD rate.</summary>
        public static void RecordTouchdowns(OfflineData data, int units)
        {
            if (units > 0) data.touchdownBuckets[data.sampleSecond] += units;
        }
        public static void RecordBaseReward(OfflineData data, long baseReward, long cap)
        {
            if (baseReward <= 0) return;
            int bucket = (int)(data.sampleSecond % data.baseBuckets.Length);
            if (data.tickCursor < 0) throw new InvalidOperationException("Advance the sample clock before recording a TD");
            long recorded = Math.Min(baseReward, cap - data.baseBuckets[bucket]);
            data.tickBuckets[data.tickCursor] = Amount.Add(data.tickBuckets[data.tickCursor], recorded, cap);
            data.baseBuckets[bucket] = Amount.Add(data.baseBuckets[bucket], recorded, cap); data.observed = true;
        }
        // Like the coin rate: the lower of the last 300 and the last 60 seconds.
        static void FreezeTouchdownRate(OfflineData data)
        {
            data.touchdownRateUnits = 0; data.touchdownRateTicks = 0;
            if (data.touchdownSampleTicks == 0) return;
            const int shortBuckets = ShortWindowTicks / TicksPerSecond;
            int length = data.touchdownBuckets.Length;
            long longSum = 0, shortSum = 0;
            for (int n = 0; n < length; n++)
            {
                long units = data.touchdownBuckets[(int)((data.sampleSecond - n + length) % length)];
                longSum += units;
                if (n < shortBuckets) shortSum += units;
            }
            int longTicks = Math.Max(ShortWindowTicks, data.touchdownSampleTicks);
            bool useLong = (decimal)longSum * ShortWindowTicks <= (decimal)shortSum * longTicks;
            data.touchdownRateUnits = useLong ? longSum : shortSum;
            data.touchdownRateTicks = useLong ? longTicks : ShortWindowTicks;
        }
        /// <summary>Touchdowns per second frozen by <see cref="FreezeRate"/>, before ad boosts.</summary>
        public static decimal SavedTouchdownRate(OfflineData data) => data.touchdownRateTicks <= 0 ? 0m
            : (decimal)data.touchdownRateUnits * TicksPerSecond / data.touchdownRateTicks / PrestigeTree.TouchdownUnit;
        public static void FreezeRate(OfflineData data)
        {
            FreezeTouchdownRate(data);
            if (!data.observed || data.sampleTicks == 0)
            { data.baseCoinsPerSecond = 0; data.baseCoinsNumerator = 0; data.baseRateDenominatorTicks = 0; return; }
            decimal longSum = 0m, shortSum = 0m;
            for (int n = 0; n < data.baseBuckets.Length; n++)
            {
                longSum += data.baseBuckets[n];
            }
            for (int n = 0; n < ShortWindowTicks; n++) shortSum += data.tickBuckets[(data.tickCursor - n + WindowTicks) % WindowTicks];
            int longTicks = Math.Max(ShortWindowTicks, data.sampleTicks);
            bool useLong = longSum * ShortWindowTicks <= shortSum * longTicks;
            decimal selectedSum = useLong ? longSum : shortSum;
            int selectedDenominator = useLong ? longTicks : ShortWindowTicks;
            data.baseCoinsNumerator = selectedSum >= long.MaxValue ? long.MaxValue : (long)selectedSum;
            data.baseRateDenominatorTicks = selectedDenominator;
            data.baseCoinsPerSecond = (double)(selectedSum * TicksPerSecond / selectedDenominator);
        }
        public static decimal SavedRate(OfflineData data)
        {
            if (data.baseRateDenominatorTicks > 0) return (decimal)data.baseCoinsNumerator * TicksPerSecond / data.baseRateDenominatorTicks;
            // Older supported saves may contain only the explicit cached rate. No earnings are inferred.
            if (double.IsNaN(data.baseCoinsPerSecond) || double.IsInfinity(data.baseCoinsPerSecond) || data.baseCoinsPerSecond <= 0) return 0m;
            return decimal.TryParse(
                data.baseCoinsPerSecond.ToString("R", CultureInfo.InvariantCulture),
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out var parsed)
                ? parsed
                : 0m;
        }
    }
    public readonly struct OfflineQuote
    {
        public readonly DateTime originUtc, endUtc;
        public readonly decimal eligibleSeconds, rate;
        public readonly long coins;
        public readonly long baseCoinsNumerator;
        public readonly int baseRateDenominatorTicks;
        public readonly bool clockReversed, paused;
        public readonly long touchdowns;
        public readonly decimal touchdownRate;
        public OfflineQuote(DateTime origin, DateTime end, decimal seconds, decimal rate, long coins, bool reversed, bool paused, long numerator = 0, int denominator = 0, long touchdowns = 0, decimal touchdownRate = 0)
        { this.touchdowns = touchdowns; this.touchdownRate = touchdownRate; originUtc = origin; endUtc = end; eligibleSeconds = seconds; this.rate = rate; this.coins = coins; clockReversed = reversed; this.paused = paused; baseCoinsNumerator = numerator; baseRateDenominatorTicks = denominator; }
    }
    public static class OfflineCalculator
    {
        public static OfflineQuote Quote(GameConfig config, GameState state, DateTime originUtc, DateTime nowUtc, bool paused)
        {
            if (originUtc.Kind != DateTimeKind.Utc || nowUtc.Kind != DateTimeKind.Utc) throw new ArgumentException("UTC required");
            bool reversed = nowUtc < originUtc;
            int offlineCap = PrestigeTree.OfflineCapSeconds(state.Node(PrestigeTree.C2));
            double offlineEfficiency = PrestigeTree.OfflineEfficiency(state.Node(PrestigeTree.C2));
            decimal seconds = paused || reversed ? 0 : Math.Min(offlineCap, (nowUtc - originUtc).Ticks / (decimal)TimeSpan.TicksPerSecond);
            decimal rate = IncomeSamples.SavedRate(state.offline);
            decimal reward = state.offline.baseRateDenominatorTicks > 0 ?
                decimal.Floor((decimal)state.offline.baseCoinsNumerator * 20 * seconds * (decimal)offlineEfficiency / state.offline.baseRateDenominatorTicks) :
                decimal.Floor(rate * seconds * (decimal)offlineEfficiency);
            long coins = (long)Math.Min(reward, config.rules.moneyCap - state.coins);
            decimal touchdownRate = IncomeSamples.SavedTouchdownRate(state.offline);
            long touchdowns = (long)Math.Min(decimal.Floor(touchdownRate * seconds * (decimal)offlineEfficiency), config.rules.moneyCap - state.lifetimeTD);
            return new OfflineQuote(originUtc, nowUtc, seconds, rate, coins, reversed, paused, state.offline.baseCoinsNumerator, state.offline.baseRateDenominatorTicks, touchdowns, touchdownRate);
        }
    }
}
