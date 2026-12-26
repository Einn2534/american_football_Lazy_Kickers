using System;

namespace LazyKickers.Simulation
{
    // Exactly sixty seconds of online simulation, including cheer, excluding offline claims.
    public sealed class OnlineWindow
    {
        readonly long[] coins=new long[1200];readonly int[] touchdowns=new int[1200];
        int cursor=-1;long coinTotal;int tdTotal;
        public double CoinsPerSecond=>coinTotal/60.0;
        public int TouchdownsPerMinute=>tdTotal;
        public void Advance()
        {
            cursor=(cursor+1)%1200;coinTotal-=coins[cursor];tdTotal-=touchdowns[cursor];coins[cursor]=0;touchdowns[cursor]=0;
        }
        public void Score(long credited,int scored){if(cursor<0)Advance();coins[cursor]+=credited;coinTotal+=credited;touchdowns[cursor]+=scored;tdTotal+=scored;}
        public void Clear(){Array.Clear(coins,0,coins.Length);Array.Clear(touchdowns,0,touchdowns.Length);cursor=-1;coinTotal=tdTotal=0;}
    }
}
