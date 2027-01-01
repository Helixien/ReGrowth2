using System.Diagnostics;
using Verse;

namespace ReGrowthCore
{
    internal sealed class ShadowRebuildCount
    {
        private readonly long started = Stopwatch.GetTimestamp();
        private readonly ShadowSystem mode = ShadowRenderer.Mode;

        internal readonly int MapId = Find.CurrentMap.uniqueID;
        internal int Things;
        internal int Sun;
        internal double? Seconds { get; private set; }

        internal void Stop() => Seconds ??= Stopwatch.GetElapsedTime(started).TotalSeconds;

        public override string ToString()
        {
            var seconds = Seconds.Value;
            return "RG_ShadowProfiler.Rebuilds".Translate(ShadowProfiler.Name(mode), seconds.ToString("F1"),
                Things, (Things / seconds).ToString("F2"), Sun, (Sun / seconds).ToString("F2"));
        }
    }
}
