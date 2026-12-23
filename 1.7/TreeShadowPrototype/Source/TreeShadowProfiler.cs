using HarmonyLib;
using LudeonTK;
using RimWorld;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using Verse;

namespace ReGrowthCore
{
    internal static class TreeShadowProfiler
    {
        // Session only. Never write a test mode or benchmark results into a save.
        internal static bool UsePrototype = true;
        internal static double PatchMilliseconds;
        internal static TreeShadowSample Recording;
        internal static readonly TreeShadowSample[] Loads = new TreeShadowSample[2];
        internal static string LoadName;
        internal static TreeShadowSample[] Results;
        internal static int ResultsMap;

        [DebugAction("ReGrowth", "ReGrowth - Tree shadow profiler + boulders", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void Open()
        {
            Find.WindowStack.Add(new Dialog_TreeShadowProfiler());
        }

        internal static void SwitchMode()
        {
            UsePrototype = !UsePrototype;
            foreach (var map in Find.Maps)
                map.mapDrawer.WholeMapChanged(MapMeshFlagDefOf.Things);
        }

        internal static void BeginLoad(string name)
        {
            Results = null;
            Recording = null;
            if (!Prefs.DevMode)
            {
                Array.Clear(Loads);
                LoadName = null;
                UsePrototype = true;
                return;
            }

            // A new colony has no matching baseline. Only pair reloads of the same save.
            if (name == null || LoadName != name)
                Array.Clear(Loads);
            LoadName = name;
            Recording = new TreeShadowSample();
        }

        internal static void FinishLoad(TreeShadowSample sample)
        {
            if (Recording != sample)
                return;

            Recording = null;
            sample.FinishBuild();
            Loads[UsePrototype ? 1 : 0] = sample;
        }
    }

    [HarmonyPatch]
    internal static class TreeShadowLoad_Patch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(SavedGameLoaderNow), nameof(SavedGameLoaderNow.LoadGameFromSaveFileNow));
            yield return AccessTools.Method(typeof(Game), nameof(Game.InitNewGame));
        }

        private static void Prefix(object[] __args)
        {
            TreeShadowProfiler.BeginLoad(__args.Length == 0 ? null : (string)__args[0]);
        }

        private static void Postfix()
        {
            // Map.FinalizeInit queues RegenerateEverythingNow. Time through that
            // work on the main thread, including all maps in the save.
            var sample = TreeShadowProfiler.Recording;
            if (sample != null)
                LongEventHandler.ExecuteWhenFinished(() => TreeShadowProfiler.FinishLoad(sample));
        }

        private static void Finalizer(Exception __exception)
        {
            if (__exception != null)
                TreeShadowProfiler.Recording = null;
        }
    }

    internal sealed class TreeShadowSample
    {
        private long started = Stopwatch.GetTimestamp();
        private long shadowTicks;
        private long boulderTicks;
        private int builds;
        private int shadows;
        private int boulders;
        private double buildTotal;
        private readonly List<double> frames = new();

        internal double BuildMilliseconds => buildTotal / builds;
        internal double ShadowMilliseconds => shadowTicks * 1000d / Stopwatch.Frequency / builds;
        internal double Shadows => (double)shadows / builds;
        internal double BoulderMilliseconds => boulderTicks * 1000d / Stopwatch.Frequency / builds;
        internal double Boulders => (double)boulders / builds;
        internal double FrameMilliseconds { get; private set; }
        internal double SlowFrameMilliseconds { get; private set; }
        internal int FailedCasts { get; private set; }

        internal void RecordShadow(long start, bool cast, bool maskOnly = false)
        {
            shadowTicks += Stopwatch.GetTimestamp() - start;
            if (maskOnly)
                return;
            if (cast)
                shadows++;
            else
                FailedCasts++;
        }

        internal void RecordBoulder(long start, bool cast)
        {
            boulderTicks += Stopwatch.GetTimestamp() - start;
            if (cast)
                boulders++;
            else
                FailedCasts++;
        }

        internal void BeginBuild() => started = Stopwatch.GetTimestamp();

        internal void FinishBuild()
        {
            buildTotal += Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            builds++;
        }

        internal void AddFrame(double ms) => frames.Add(ms);

        internal void FinishFrames()
        {
            frames.Sort();
            double total = 0;
            foreach (double frame in frames)
                total += frame;
            FrameMilliseconds = total / frames.Count;
            SlowFrameMilliseconds = frames[(int)Math.Ceiling(frames.Count * 0.95) - 1];
        }
    }

    internal sealed class TreeShadowBenchmark
    {
        // Reverse the order in round two to reduce bias from the first pass.
        private static readonly int[] modes = [0, 1, 1, 0];
        private readonly bool originalMode = TreeShadowProfiler.UsePrototype;
        private readonly TreeShadowSample[] samples = [new(), new()];
        private readonly Map map;
        private int pass = -1;
        private long ready;
        private long firstFrame;
        private long lastFrame;

        internal TreeShadowBenchmark(Map map)
        {
            this.map = map;
        }

        internal string Status => pass < 0 ? "Preparing" :
            $"Pass {pass + 1} of 4   /   {(TreeShadowProfiler.UsePrototype ? "Prototype" : "Vanilla")}   /   " +
            (firstFrame == 0 ? "Warming up" : "Sampling frames");

        internal bool Update()
        {
            if (pass < 0)
            {
                StartPass();
                return false;
            }

            long now = Stopwatch.GetTimestamp();
            if (now < ready)
                return false;
            if (firstFrame == 0)
            {
                firstFrame = lastFrame = now;
                return false;
            }

            samples[modes[pass]].AddFrame(Stopwatch.GetElapsedTime(lastFrame, now).TotalMilliseconds);
            lastFrame = now;
            if (now - firstFrame < 4 * Stopwatch.Frequency)
                return false;

            if (pass + 1 < modes.Length)
            {
                StartPass();
                return false;
            }

            foreach (var sample in samples)
                sample.FinishFrames();
            TreeShadowProfiler.Results = samples;
            TreeShadowProfiler.ResultsMap = map.uniqueID;
            return true;
        }

        private void StartPass()
        {
            int mode = modes[++pass];
            TreeShadowProfiler.UsePrototype = mode == 1;
            var sample = samples[mode];
            TreeShadowProfiler.Recording = sample;
            try
            {
                sample.BeginBuild();
                map.mapDrawer.RegenerateLayerNow(typeof(SectionLayer_ThingsGeneral));
                sample.FinishBuild();
            }
            finally
            {
                TreeShadowProfiler.Recording = null;
            }
            firstFrame = 0;
            ready = Stopwatch.GetTimestamp() + Stopwatch.Frequency;
        }

        internal void Restore()
        {
            TreeShadowProfiler.UsePrototype = originalMode;
            if (Find.CurrentMap == map)
                map.mapDrawer.RegenerateLayerNow(typeof(SectionLayer_ThingsGeneral));
        }
    }
}
