using HarmonyLib;
using LudeonTK;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using Verse;

namespace ReGrowthCore
{
    internal static class ShadowProfiler
    {
        private static readonly ShadowSystem[] allModes = [
            ShadowSystem.None, ShadowSystem.TreePair, ShadowSystem.Trees, ShadowSystem.TreeMask, ShadowSystem.Boulders,
            ShadowSystem.Rocks, ShadowSystem.Pawns, ShadowSystem.Ancients, ShadowSystem.Exostriders,
            ShadowSystem.Walls, ShadowSystem.Doors, ShadowSystem.All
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
            ShadowProfiling.Building = null;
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
            ShadowProfiling.Building = sample.Counters;
            sample.StartLoad();
            return sample;
        }

        internal static void FinishLoad(ShadowSample sample)
        {
            if (ShadowProfiling.Building != sample.Counters)
                return;

            ShadowProfiling.Building = null;
            sample.FinishLoad();
            Loads[sample.Mode] = sample;
        }
    }

    [HarmonyPatch]
    internal static class ShadowLoad_Patch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(SavedGameLoaderNow), nameof(SavedGameLoaderNow.LoadGameFromSaveFileNow));
            yield return AccessTools.Method(typeof(Game), nameof(Game.InitNewGame));
        }

        private static void Prefix(object[] __args, out ShadowSample __state)
        {
            __state = ShadowProfiler.BeginLoad(__args.Length == 0 ? null : (string)__args[0]);
        }

        private static void Postfix(ShadowSample __state)
        {
            // Map.FinalizeInit queues RegenerateEverythingNow. Time through that
            // work on the main thread, including all maps in the save.
            if (__state != null)
                LongEventHandler.ExecuteWhenFinished(() => ShadowProfiler.FinishLoad(__state));
        }

        private static void Finalizer(Exception __exception, ShadowSample __state)
        {
            if (__exception != null && ShadowProfiling.Building == __state?.Counters)
                ShadowProfiling.Building = null;
        }
    }

    // Count completed section rebuilds during ordinary play. Opening the profiler
    // freezes the counters before any mode switches or forced rebuilds can run.
    internal sealed class ShadowRebuildCount
    {
        private readonly long started;

        internal ShadowRebuildCount()
        {
            ShadowRenderer.CountRebuilds(true);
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
            ShadowRenderer.CountRebuilds(false);
        }

        public override string ToString()
        {
            double elapsed = Seconds.GetValueOrDefault();
            return $"{ShadowProfiler.Name(Mode)} in {elapsed:F1} s    Things {Things} ({Things / elapsed:F2}/s)    Sun {Sun} ({Sun / elapsed:F2}/s)";
        }
    }

    [HarmonyPatch]
    internal static class ShadowRebuildCount_Patch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(SectionLayer_ThingsGeneral), nameof(SectionLayer.Regenerate));
            yield return AccessTools.Method(ShadowProfiler.SunLayer, nameof(SectionLayer.Regenerate));
        }

        private static void Postfix(SectionLayer __instance, Section ___section)
        {
            if (ShadowProfiler.Rebuilds is not { Seconds: null } count || ___section.map.uniqueID != count.MapId)
                return;
            if (__instance is SectionLayer_ThingsGeneral)
                count.Things++;
            else if (__instance.GetType() == ShadowProfiler.SunLayer)
                count.Sun++;
        }
    }
}
