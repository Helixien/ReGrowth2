using System;
using System.Diagnostics;
using System.Numerics;
using Verse;

namespace ReGrowthCore
{
    internal sealed class ShadowCounters
    {
        private readonly long[] ticks = new long[BitOperations.PopCount((uint)ShadowSystem.All)];
        private readonly int[] prints = new int[BitOperations.PopCount((uint)ShadowSystem.All)];
        private readonly int[] draws = new int[BitOperations.PopCount((uint)ShadowSystem.All)];
        private static int Index(ShadowSystem system) => BitOperations.TrailingZeroCount((uint)system);

        private long vanillaTreeTicks;
        public int VanillaTrees { get; private set; }
        public double VanillaTreeMs => vanillaTreeTicks * 1000d / Stopwatch.Frequency;
        public bool HasOutput => Array.Exists(prints, count => count > 0) || Array.Exists(draws, count => count > 0);
        public int FailedCasts { get; private set; }
        public int Prints(ShadowSystem system) => prints[Index(system)];
        public int Draws(ShadowSystem system) => draws[Index(system)];
        public double Milliseconds(ShadowSystem system) => ticks[Index(system)] * 1000d / Stopwatch.Frequency;

        public void RecordBuild(ShadowSystem system, long start, bool printed, bool failed = false)
        {
            int index = Index(system);
            ticks[index] += Stopwatch.GetTimestamp() - start;
            if (printed)
                prints[index]++;
            if (failed)
                FailedCasts++;
        }

        public void RecordVanillaTree(long start)
        {
            vanillaTreeTicks += Stopwatch.GetTimestamp() - start;
            VanillaTrees++;
        }

        // Count actual submissions. Timing each pawn or door with two clock
        // reads on every frame would bias the frame comparison.
        public void RecordDraw(ShadowSystem system) => draws[Index(system)]++;
    }

    // Count completed section rebuilds during ordinary play. Opening the profiler
    // freezes the counters before any mode switches or forced rebuilds can run.
    internal sealed class ShadowRebuildCount
    {
        private readonly long started;

        internal ShadowRebuildCount()
        {
            ShadowPatches.CountRebuilds(true);
            started = Stopwatch.GetTimestamp();
        }

        internal readonly ShadowSystem Mode = ShadowRenderer.Mode;
        internal readonly int MapId = Find.CurrentMap.uniqueID;
        internal int Things;
        internal int Sun;
        internal double? Seconds { get; private set; }

        internal void Stop()
        {
            if (Seconds.HasValue)
                return;
            Seconds = Stopwatch.GetElapsedTime(started).TotalSeconds;
            ShadowPatches.CountRebuilds(false);
        }

        public override string ToString()
        {
            double elapsed = Seconds.GetValueOrDefault();
            return $"{ShadowProfiler.Name(Mode)} in {elapsed:F1} s    Things {Things} ({Things / elapsed:F2}/s)    Sun {Sun} ({Sun / elapsed:F2}/s)";
        }
    }
}
