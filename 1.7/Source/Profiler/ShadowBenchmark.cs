using System;
using System.Collections.Generic;
using System.Diagnostics;
using Verse;
using Waylith;
using Waylith.Graphics;

namespace ReGrowthCore
{
    internal sealed class ShadowSample(ShadowSystem mode)
    {
        internal readonly ShadowSystem Mode = mode;
        internal readonly ShadowCounters Counters = new();
        private long started;
        private double thingsMs;
        private double sunMs;
        private readonly List<double> frames = new();
        internal int Builds { get; private set; }
        internal int FrameCount => frames.Count;
        internal double ThingsMs => thingsMs / Builds;
        internal double SunMs => sunMs / Builds;
        internal double LoadSeconds { get; private set; }
        internal double MeanMs { get; private set; }
        internal double P95Ms { get; private set; }
        internal double Fps => 1000d / MeanMs;
        internal string EngineCap;
        internal bool NoOutput => Mode != ShadowSystem.None && !Counters.HasOutput;

        internal void StartLoad() => started = Stopwatch.GetTimestamp();

        internal void FinishLoad()
        {
            LoadSeconds = Stopwatch.GetElapsedTime(started).TotalSeconds;
            Builds = 1;
        }

        internal void Rebuild(Map map)
        {
            ShadowProfiling.Building = Counters;
            try
            {
                long start = Stopwatch.GetTimestamp();
                map.mapDrawer.RegenerateLayerNow(typeof(SectionLayer_ThingsGeneral));
                long split = Stopwatch.GetTimestamp();
                map.mapDrawer.RegenerateLayerNow(ShadowProfiler.SunLayer);
                long end = Stopwatch.GetTimestamp();
                thingsMs += Stopwatch.GetElapsedTime(start, split).TotalMilliseconds;
                sunMs += Stopwatch.GetElapsedTime(split, end).TotalMilliseconds;
                Builds++;
            }
            finally
            {
                ShadowProfiling.Building = null;
            }
        }

        internal void AddFrame(double ms) => frames.Add(ms);

        internal void FinishFrames()
        {
            frames.Sort();
            double total = 0;
            foreach (double frame in frames)
                total += frame;
            MeanMs = total / frames.Count;
            P95Ms = frames[(int)Math.Ceiling(frames.Count * 0.95) - 1];
        }
    }

    internal sealed class ShadowBenchmark
    {
        private readonly ShadowSystem originalMode = ShadowRenderer.Mode;
        private readonly Dictionary<ShadowSystem, ShadowSample> samples = new();
        private readonly ShadowSystem[] modes;
        private readonly Map map;
        private int pass = -1;
        private long ready;
        private long firstFrame;
        private long lastFrame;
        private ShadowSample current;
        private int? originalCap;
        private VSyncMode? originalVSync;
        private bool started;

        internal ShadowBenchmark(Map map, bool full)
        {
            this.map = map;
            modes = full ? ShadowProfiler.Modes : [ShadowSystem.None, ShadowSystem.All];
            foreach (var mode in modes)
                samples.Add(mode, new ShadowSample(mode));
        }

        internal string Status => pass < 0 ? "Preparing" :
            $"Pass {pass + 1} of {2 * modes.Length}   /   {ShadowProfiler.Name(current.Mode)}   /   " +
            (firstFrame == 0 ? "Warming up" : "Sampling frames");

        private void Uncap()
        {
            // RimWorld 1.7 resolves a negative game target to the monitor
            // refresh rate. An explicit zero override removes the CPU limiter.
            originalCap = EngineWindow.TargetFrameRateOverride;
            started = true;
            EngineWindow.TargetFrameRateOverride = 0;

            // Use the live presentation mode, which can differ from the
            // compatibility layer's setting. Only change modes we can restore.
            var context = EngineApplication.Instance?.RenderContext;
            if (context == null)
                return;
            foreach (var mode in new[] { VSyncMode.VSync, VSyncMode.TripleBuffer })
            {
                if (context.PresentMode != WindowRenderContext.VSyncModeToPreferredPresentMode(mode))
                    continue;
                originalVSync = mode;
                EngineWindow.SetVSyncMode(VSyncMode.Off);
                break;
            }
        }

        internal bool Update()
        {
            if (pass < 0)
            {
                Uncap();
                StartPass();
                return false;
            }

            long now = Stopwatch.GetTimestamp();
            if (now < ready)
                return false;
            if (firstFrame == 0)
            {
                current.EngineCap = EngineApplication.FrameRateCapDescription;
                ShadowProfiling.Drawing = current.Counters;
                firstFrame = lastFrame = now;
                return false;
            }

            current.AddFrame(Stopwatch.GetElapsedTime(lastFrame, now).TotalMilliseconds);
            lastFrame = now;
            if (now - firstFrame < 2 * Stopwatch.Frequency)
                return false;

            ShadowProfiling.Drawing = null;
            if (pass + 1 < 2 * modes.Length)
            {
                StartPass();
                return false;
            }

            foreach (var sample in samples.Values)
                sample.FinishFrames();
            ShadowProfiler.Results = samples;
            ShadowProfiler.ResultsMap = map.uniqueID;
            return true;
        }

        private void StartPass()
        {
            // Reverse the order in round two to reduce first-pass bias.
            pass++;
            int index = pass < modes.Length ? pass : 2 * modes.Length - 1 - pass;
            current = samples[modes[index]];
            ShadowRenderer.Mode = current.Mode;
            current.Rebuild(map);
            firstFrame = 0;
            ready = Stopwatch.GetTimestamp() + Stopwatch.Frequency;
        }

        internal void Restore()
        {
            if (!started)
                return;

            started = false;
            ShadowProfiling.Drawing = null;
            ShadowRenderer.Mode = originalMode;
            EngineWindow.TargetFrameRateOverride = originalCap;
            if (originalVSync is { } mode)
                EngineWindow.SetVSyncMode(mode);

            if (map.Disposed)
                return;
            if (Find.CurrentMap != map)
            {
                map.mapDrawer.WholeMapChanged(RimWorld.MapMeshFlagDefOf.Things);
                map.mapDrawer.WholeMapChanged(RimWorld.MapMeshFlagDefOf.Buildings);
                return;
            }
            map.mapDrawer.RegenerateLayerNow(typeof(SectionLayer_ThingsGeneral));
            map.mapDrawer.RegenerateLayerNow(ShadowProfiler.SunLayer);
        }
    }
}
