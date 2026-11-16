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
        public int currentLeague = 1, highestLeague = 1, prestigeCount;
        public int[] paidHires = new int[4];
        public int[] levels = new int[6];
        public LeagueProgress[] leagues = new LeagueProgress[8];
        public double onlineSeconds;
        public GameState() { for (int i = 0; i < leagues.Length; i++) leagues[i] = new LeagueProgress(); }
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
