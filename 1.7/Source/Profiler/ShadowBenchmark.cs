using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Verse;
using Waylith;
using Waylith.Graphics;

namespace ReGrowthCore
{
    internal sealed class ShadowBenchmark
    {
        private readonly ShadowSystem originalMode = ShadowRenderer.Mode;
        private readonly int? originalCap = EngineWindow.TargetFrameRateOverride;
        private readonly VSyncMode? originalVSync;
        private readonly Map map;
        private readonly ShadowSystem[] modes;
        private readonly Dictionary<ShadowSystem, ShadowSample> samples;
        private ShadowSample current;
        private int pass = -1;
        private long ready;
        private long firstFrame;
        private long lastFrame;

        internal ShadowBenchmark(Map map, ShadowSystem[] modes)
        {
            this.map = map;
            this.modes = modes;
            samples = modes.ToDictionary(mode => mode, mode => new ShadowSample(mode));

            var present = EngineApplication.Instance.RenderContext.PresentMode;
            foreach (var mode in new[] { VSyncMode.VSync, VSyncMode.TripleBuffer })
                if (present == WindowRenderContext.VSyncModeToPreferredPresentMode(mode))
                {
                    originalVSync ??= mode;
                }
            EngineWindow.TargetFrameRateOverride = 0;
            if (originalVSync is not null)
                EngineWindow.SetVSyncMode(VSyncMode.Off);
            StartPass();
        }

        internal string Status => "RG_ShadowProfiler.Status".Translate(pass + 1, 2 * modes.Length, ShadowProfiler.Name(current.Mode));

        internal bool Update()
        {
            long now = Stopwatch.GetTimestamp();
            if (now < ready)
                return false;
            if (firstFrame == 0)
            {
                current.EngineCap = EngineApplication.FrameRateCapDescription;
                firstFrame = lastFrame = now;
                return false;
            }

            current.AddFrame(Stopwatch.GetElapsedTime(lastFrame, now).TotalMilliseconds);
            lastFrame = now;
            if (now - firstFrame < 2 * Stopwatch.Frequency)
                return false;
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
            pass++;
            current = samples[modes[pass < modes.Length ? pass : 2 * modes.Length - 1 - pass]];
            ShadowRenderer.Mode = current.Mode;
            current.Rebuild(map);
            firstFrame = 0;
            ready = Stopwatch.GetTimestamp() + Stopwatch.Frequency;
        }

        internal void Restore()
        {
            ShadowRenderer.Mode = originalMode;
            EngineWindow.TargetFrameRateOverride = originalCap;
            if (originalVSync is { } mode)
                EngineWindow.SetVSyncMode(mode);
            ShadowRenderer.Invalidate(ShadowSystem.All);
        }
    }
}
