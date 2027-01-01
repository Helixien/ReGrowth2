using LudeonTK;
using RimWorld.Planet;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Verse;

namespace ReGrowthCore
{
    internal static class ShadowProfiler
    {
        private static readonly ShadowSystem[] allModes = [
            ShadowSystem.None, ShadowSystem.Trees, ShadowSystem.Boulders, ShadowSystem.Rocks, ShadowSystem.Pawns,
            ShadowSystem.Ancients, ShadowSystem.Walls, ShadowSystem.Doors, ShadowSystem.GlassWalls, ShadowSystem.All
        ];
        internal static readonly string[] Columns = ["Mode", "Fps", "Mean", "P95", "Delta", "Things", "Sun", "Load"];
        internal static readonly Type SunLayer = typeof(SectionLayer).Assembly.GetType("Verse.SectionLayer_SunShadows", true);

        internal static bool Enabled { get; private set; }
        internal static ShadowSystem[] Modes { get; private set; }
        internal static readonly Dictionary<ShadowSystem, ShadowSample> Loads = new();
        internal static string LoadName;
        internal static Dictionary<ShadowSystem, ShadowSample> Results;
        internal static int ResultsMap;
        internal static ShadowRebuildCount Rebuilds { get; private set; }

        [DebugActionYielder]
        private static IEnumerable<DebugActionNode> DebugActions()
        {
            yield return new DebugActionNode("Shadow profiler", DebugActionType.Action, Open)
            {
                category = "ReGrowth",
                visibilityGetter = () => Enabled && Current.ProgramState == ProgramState.Playing
                    && WorldRendererUtility.WorldSelected is false && Find.CurrentMap is not null
            };
        }

        private static void Open()
        {
            StopCounting();
            Find.WindowStack.Add(new Dialog_ShadowProfiler());
        }

        internal static void CountRebuilds()
        {
            if (!Enabled)
                return;
            ShadowPatches.CountRebuilds(true);
            Rebuilds = new ShadowRebuildCount();
        }

        private static void StopCounting()
        {
            if (Rebuilds is not { Seconds: null })
                return;
            Rebuilds.Stop();
            ShadowPatches.CountRebuilds(false);
        }

        internal static void Reset(bool enabled)
        {
            StopCounting();
            Enabled = enabled;
            Rebuilds = null;
            Results = null;
            Loads.Clear();
            LoadName = null;
            Modes = Array.FindAll(allModes, mode => mode == ShadowSystem.None || (ShadowRenderer.Configured & mode) != 0);
        }

        internal static void SwitchMode(ShadowSystem mode) => ShadowRenderer.Invalidate(ShadowRenderer.SetMode(mode));

        internal static ShadowSample BeginLoad(string name)
        {
            StopCounting();
            Results = null;
            Rebuilds = null;
            if (name == null || LoadName != name)
                Loads.Clear();
            LoadName = name;
            return new ShadowSample(ShadowRenderer.Mode);
        }

        internal static void FinishLoad(ShadowSample sample)
        {
            sample.FinishLoad();
            Loads[sample.Mode] = sample;
        }

        internal static string Report(Map map)
        {
            var report = new StringBuilder();
            report.AppendLine("RG_ShadowProfiler.ReportTitle".Translate(Name(ShadowRenderer.Mode), map.Size.x, map.Size.z, LoadLabel()));
            report.AppendLine("RG_ShadowProfiler.Method".Translate());
            if (ResultsMap == map.uniqueID && Results is not null)
            {
                report.AppendLine("RG_ShadowProfiler.EngineCap".Translate(Results[ShadowSystem.None].EngineCap));
            }
            report.AppendLine(string.Join("\t", Columns.Select(column => $"RG_ShadowProfiler.Column.{column}".Translate().ToString())));
            foreach (var mode in Modes)
            {
                report.AppendLine(string.Join("\t", Row(mode, map)));
            }
            if (RebuildLabel(map) is { } rebuilds)
            {
                report.AppendLine(rebuilds);
            }
            return report.ToString();
        }

        internal static string LoadLabel() =>
            LoadName ?? (Loads.Count == 0 ? "RG_ShadowProfiler.NoLoad" : "RG_ShadowProfiler.NewColony").Translate();

        internal static string RebuildLabel(Map map) =>
            Rebuilds is { Seconds: not null } count && count.MapId == map.uniqueID ? count.ToString() : null;

        internal static string[] Row(ShadowSystem mode, Map map)
        {
            var results = ResultsMap == map.uniqueID ? Results : null;
            var sample = results?.GetValueOrDefault(mode);
            return [
                Name(mode), Format(sample?.Fps, "F1"), Format(sample?.MeanMs), Format(sample?.P95Ms),
                Format(sample?.MeanMs - results?[ShadowSystem.None].MeanMs, "+0.00;-0.00;0.00"),
                Format(sample?.ThingsMs), Format(sample?.SunMs), Format(Loads.GetValueOrDefault(mode)?.LoadSeconds)
            ];
        }

        internal static string Name(ShadowSystem mode) => $"RG_ShadowProfiler.{mode}".Translate();
        private static string Format(double? value, string format = "F2") => value?.ToString(format) ?? "-";
    }
}
