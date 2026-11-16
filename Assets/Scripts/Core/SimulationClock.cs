using System;

namespace LazyKickers.Core
{
    public sealed class SimulationClock
    {
        readonly Rules rules;
        double accumulated;
        public bool Paused { get; private set; }
        public double Remainder => accumulated;
        public SimulationClock(Rules rules) { this.rules = rules; }
        public void SetPaused(bool paused) { Paused = paused; accumulated = 0; }
        public int Advance(double elapsed, Action step)
        {
            if (double.IsNaN(elapsed) || double.IsInfinity(elapsed) || elapsed < 0) throw new ArgumentOutOfRangeException(nameof(elapsed));
            if (Paused) return 0;
            // 長時間中断は大量の追い付き更新を行わない。M6で不在精算へ接続する。
            if (elapsed >= rules.suspendThreshold) { accumulated = 0; return 0; }
            accumulated += elapsed;
            int count = 0;
            while (accumulated + 1e-9 >= rules.tickSeconds && count < rules.maxCatchUp)
            {
                accumulated -= rules.tickSeconds;
                if (accumulated < 0) accumulated = 0;
                step(); count++;
            }
            return count;
        }
    }
}
