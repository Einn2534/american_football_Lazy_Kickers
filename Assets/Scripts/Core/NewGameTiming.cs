using System.Diagnostics;

namespace LazyKickers.Core
{
    public static class NewGameTiming
    {
        static long requestedAt;
        public static void Begin() { requestedAt = Stopwatch.GetTimestamp(); }
        public static double ElapsedSeconds => requestedAt == 0 ? -1 : (Stopwatch.GetTimestamp() - requestedAt) / (double)Stopwatch.Frequency;
        public static void Clear() { requestedAt = 0; }
    }
}
