using LudeonTK;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using Verse;

namespace ReGrowthCore
{
    internal static class ShadowProfiler
    {
        internal static ShadowCounters Building;
        internal static ShadowCounters Drawing;
        internal static double PatchMs;
        internal static long StartBuild() => Building == null ? 0 : Stopwatch.GetTimestamp();

        private static readonly ShadowSystem[] allModes = [
            ShadowSystem.None, ShadowSystem.TreePair, ShadowSystem.Trees, ShadowSystem.TreeMask, ShadowSystem.Boulders,
            ShadowSystem.Rocks, ShadowSystem.Pawns, ShadowSystem.Ancients, ShadowSystem.Exostriders,
            ShadowSystem.Walls, ShadowSystem.Doors, ShadowSystem.LightSources, ShadowSystem.All
        ];
        internal static readonly Type SunLayer = typeof(SectionLayer).Assembly.GetType("Verse.SectionLayer_SunShadows", true);

        // Session only. Never write a test mode or benchmark results into a save.
        internal static ShadowSystem[] Modes = [ShadowSystem.None];
        internal static readonly Dictionary<ShadowSystem, ShadowSample> Loads = new();
        internal static string LoadName;
        internal static Dictionary<ShadowSystem, ShadowSample> Results;
        internal static int ResultsMap;
        internal static ShadowRebuildCount Rebuilds;

        internal static string Name(ShadowSystem mode) => mode switch
        {
            ShadowSystem.None => "Baseline",
            ShadowSystem.TreePair => "Trees + mask",
            ShadowSystem.Trees => "Tree casts",
            ShadowSystem.TreeMask => "Tree mask",
            ShadowSystem.Rocks => "Rocks / ores",
            ShadowSystem.Ancients => "Ancients / wrecks",
            ShadowSystem.LightSources => "Light sources",
            ShadowSystem.Walls => "Walls / fences",
            ShadowSystem.All => ShadowRenderer.Configured == ShadowSystem.All ? "All together" : "All enabled",
            _ => mode.ToString()
        };

        [DebugAction("ReGrowth", "ReGrowth - Shadow profiler", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void Open()
        {
            Rebuilds?.Stop();
            Find.WindowStack.Add(new Dialog_ShadowProfiler());
        }

        internal static void Reset(ShadowSystem selected)
        {
            Rebuilds?.Stop();
            Rebuilds = null;
            Results = null;
            Loads.Clear();
            LoadName = null;
            Modes = Array.FindAll(allModes, system => (system & selected) == system || (system == ShadowSystem.All && selected != ShadowSystem.None));
        }

        internal static void SwitchMode(ShadowSystem mode)
        {
            var previous = ShadowRenderer.Active;
            ShadowRenderer.Mode = mode;
            ShadowRenderer.Invalidate(previous ^ ShadowRenderer.Active);
        }

        internal static ShadowSample BeginLoad(string name)
        {
            Results = null;
            Rebuilds?.Stop();
            Rebuilds = null;
            Building = null;
            if (!Prefs.DevMode)
            {
                Loads.Clear();
                LoadName = null;
                ShadowRenderer.Mode = ShadowSystem.All;
                return null;
            }

            // Only pair reloads of the same save, never two new colonies.
            if (name == null || LoadName != name)
                Loads.Clear();
            LoadName = name;
            var sample = new ShadowSample(ShadowRenderer.Mode);
            Building = sample.Counters;
            sample.StartLoad();
            return sample;
        }

        internal static void FinishLoad(ShadowSample sample)
        {
            if (Building != sample.Counters)
                return;

            Building = null;
            sample.FinishLoad();
            Loads[sample.Mode] = sample;
        }
    }
}
