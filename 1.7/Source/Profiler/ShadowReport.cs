using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Verse;

namespace ReGrowthCore
{
    internal static class ShadowReport
    {
        internal static string Create(Map map, Dictionary<ShadowSystem, ShadowSample> results)
        {
            var report = new StringBuilder();
            var culture = CultureInfo.CurrentCulture;
            report.AppendLine(culture, $"ReGrowth shadow profiler | {ShadowProfiler.Name(ShadowRenderer.Mode)} active | Map {map.uniqueID} | {map.Size.x} x {map.Size.z}");
            report.AppendLine(culture, $"Shadow patch setup (ms)\t{ShadowProfiler.PatchMs:F2}\tEnabled systems\t{ShadowRenderer.Configured}");
            report.AppendLine("Baseline keeps the mod loaded with all ReGrowth shadow replacements off. Each row enables only the named features.");
            if (ShadowProfiler.Rebuilds is { Seconds: > 0 } count && count.MapId == map.uniqueID)
                report.AppendLine("Live section rebuilds (elapsed time includes pauses)\t" + count);
            if (results != null)
            {
                report.AppendLine("Paused, fixed view | 2 passes per mode, reverse order | 1 s warm-up + 2 s measured per pass | FPS override 0");
                report.AppendLine("Mode\tFPS\tMean ms\tP95 ms\tDelta ms\tThings ms\tDelta things ms\tSun ms\tDelta sun ms\tFrames\tEngine limit during test");
                var baseline = results[ShadowSystem.None];
                foreach (var s in results.Values)
                    report.AppendLine(culture, $"{ShadowProfiler.Name(s.Mode)}\t{s.Fps:F1}\t{s.MeanMs:F3}\t{s.P95Ms:F3}\t{s.MeanMs - baseline.MeanMs:F3}\t{s.ThingsMs:F2}\t{s.ThingsMs - baseline.ThingsMs:F2}\t{s.SunMs:F2}\t{s.SunMs - baseline.SunMs:F2}\t{s.FrameCount}\t{s.EngineCap ?? "Unknown"}");
                foreach (var s in results.Values)
                    if (s.NoOutput)
                        report.AppendLine(culture, $"No custom output for {ShadowProfiler.Name(s.Mode)}. Treat this row as untested.");
                Details(results, false);
            }

            var loads = ShadowProfiler.Loads;
            if (loads.Count > 0)
            {
                report.AppendLine("Load through map meshes, all maps / " + (ShadowProfiler.LoadName ?? "New colony"));
                report.AppendLine("Mode\tSeconds\tDelta seconds");
                loads.TryGetValue(ShadowSystem.None, out var baseline);
                foreach (var s in loads.Values)
                    report.AppendLine(culture, $"{ShadowProfiler.Name(s.Mode)}\t{s.LoadSeconds:F3}\t{(s.LoadSeconds - baseline?.LoadSeconds)?.ToString("F3", culture) ?? "—"}");
                Details(loads, true);
            }
            return report.ToString();

            void Details(Dictionary<ShadowSystem, ShadowSample> samples, bool load)
            {
                report.AppendLine(load
                    ? "Shadow setup during load, included in total load time"
                    : "Shadow setup per full map rebuild, included in layer times | Real-time draws per measured frame");
                report.AppendLine("Mode\tSystem\tSetup ms\tPrints" + (load ? "" : "\tDraws/frame"));
                foreach (var sample in samples.Values)
                {
                    var c = sample.Counters;
                    string name = ShadowProfiler.Name(sample.Mode);
                    if (c.VanillaTrees != 0)
                        report.AppendLine(culture, $"{name}\tVanilla trees\t{c.VanillaTreeMs / sample.Builds:F3}\t{(double)c.VanillaTrees / sample.Builds:F1}{(load ? "" : "\t—")}");
                    foreach (var system in ShadowProfiler.Modes)
                    {
                        if (system is ShadowSystem.None or ShadowSystem.All or ShadowSystem.TreePair || (sample.Mode & system) == 0)
                            continue;
                        string draws = load ? "" : $"\t{(double)c.Draws(system) / sample.FrameCount:F2}";
                        report.AppendLine(culture, $"{name}\t{ShadowProfiler.Name(system)}\t{c.Milliseconds(system) / sample.Builds:F3}\t{(double)c.Prints(system) / sample.Builds:F1}{draws}");
                    }
                    if (c.FailedCasts > 0)
                        report.AppendLine(culture, $"{name} had {c.FailedCasts} failed tree or boulder casts.");
                }
                report.AppendLine("Prints count static outlines or masks. Moving shadows count submissions, including separate door parts. Zero means no measured output on that path.");
            }
        }
    }
}
