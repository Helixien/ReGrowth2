using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Verse;

namespace ReGrowthCore
{
    internal sealed class ShadowSample(ShadowSystem mode)
    {
        private readonly long started = Stopwatch.GetTimestamp();
        private readonly List<double> frames = [];
        private double thingsMs;
        private double sunMs;
        private int builds;

        internal readonly ShadowSystem Mode = mode;
        internal string EngineCap;
        internal double LoadSeconds { get; private set; }
        internal double MeanMs { get; private set; }
        internal double P95Ms { get; private set; }
        internal double Fps => 1000d / MeanMs;
        internal double ThingsMs => thingsMs / builds;
        internal double SunMs => sunMs / builds;

        internal void FinishLoad() => LoadSeconds = Stopwatch.GetElapsedTime(started).TotalSeconds;

        internal void Rebuild(Map map)
        {
            var start = Stopwatch.GetTimestamp();
            map.mapDrawer.RegenerateLayerNow(typeof(SectionLayer_ThingsGeneral));
            var split = Stopwatch.GetTimestamp();
            map.mapDrawer.RegenerateLayerNow(ShadowProfiler.SunLayer);
            thingsMs += Stopwatch.GetElapsedTime(start, split).TotalMilliseconds;
            sunMs += Stopwatch.GetElapsedTime(split).TotalMilliseconds;
            builds++;
        }

        internal void AddFrame(double ms) => frames.Add(ms);

        internal void FinishFrames()
        {
            frames.Sort();
            MeanMs = frames.Average();
            P95Ms = frames[(int)Math.Ceiling(frames.Count * 0.95) - 1];
        }
    }
}
