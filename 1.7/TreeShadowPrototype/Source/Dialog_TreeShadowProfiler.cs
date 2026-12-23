using System;
using System.Text;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    internal sealed class Dialog_TreeShadowProfiler : Window
    {
        private readonly Map map = Find.CurrentMap;
        private TreeShadowBenchmark benchmark;
        private string notice;
        private bool stopRequested;

        public override Vector2 InitialSize => new(670f, 642f);
        public override bool IsDebug => true;

        internal Dialog_TreeShadowProfiler()
        {
            doCloseX = true;
            draggable = true;
            forcePause = true;
            preventCameraMotion = true;
            absorbInputAroundWindow = true;
            closeOnAccept = false;
        }

        public override void WindowUpdate()
        {
            base.WindowUpdate();
            if (benchmark == null)
                return;

            if (stopRequested || !Application.isFocused || Find.CurrentMap != map || !DebugViewSettings.drawShadows)
            {
                StopBenchmark("Comparison cancelled. Previous results kept.");
                return;
            }

            try
            {
                if (benchmark.Update())
                    StopBenchmark("Comparison complete. Original shadow mode restored.");
            }
            catch (Exception ex)
            {
                StopBenchmark("Comparison failed. See the log for details.");
                Log.Error("[ReGrowth] Shadow comparison failed. " + ex);
            }
        }

        private void StopBenchmark(string message)
        {
            var running = benchmark;
            benchmark = null;
            stopRequested = false;
            notice = message;
            running?.Restore();
        }

        public override void PostClose()
        {
            StopBenchmark(null);
            base.PostClose();
        }

        public override void DoWindowContents(Rect rect)
        {
            float w = rect.width;
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0, 0, w, 36), "ReGrowth   /   Tree and boulder shadow profiler");
            Text.Font = GameFont.Small;

            if (benchmark != null)
            {
                Widgets.Label(new Rect(0, 46, w, 28), benchmark.Status);
                Widgets.Label(new Rect(0, 80, w, 28), "Keep RimWorld in focus. Closing this window cancels the comparison.");
                if (Widgets.ButtonText(new Rect(0, 120, 190, 36), "Cancel comparison"))
                    stopRequested = true;
                return;
            }

            bool prototype = TreeShadowProfiler.UsePrototype;
            string mode = prototype ? "Prototype" : "Vanilla";
            var results = TreeShadowProfiler.ResultsMap == map.uniqueID ? TreeShadowProfiler.Results : null;
            var loads = TreeShadowProfiler.Loads;
            string loadName = TreeShadowProfiler.LoadName ?? (loads[0] == null && loads[1] == null ? "No load recorded" : "New colony");
            Widgets.Label(new Rect(0, 37, w, 26), $"{mode} active for this session   /   Patch setup {TreeShadowProfiler.PatchMilliseconds:F1} ms");

            if (Widgets.ButtonText(new Rect(0, 70, 193, 35), prototype ? "Switch to vanilla" : "Switch to prototype"))
            {
                TreeShadowProfiler.SwitchMode();
                notice = "Mode changed. Reload the same save to record a load time.";
            }
            if (Widgets.ButtonText(new Rect(202, 70, 224, 35), "Compare both (~20 s)"))
            {
                if (DebugViewSettings.drawShadows)
                    benchmark = new TreeShadowBenchmark(map);
                else
                    notice = "Enable Draw shadows in the debug settings first.";
            }
            bool copy = Widgets.ButtonText(new Rect(435, 70, w - 435, 35), "Copy report");
            StringBuilder report = null;
            if (copy)
            {
                report = new StringBuilder();
                report.AppendLine($"ReGrowth tree and boulder shadows | {mode} active | Map {map.uniqueID} | {map.Size.x} x {map.Size.z}");
                report.AppendLine($"Patch setup {TreeShadowProfiler.PatchMilliseconds:F2} ms");
                report.AppendLine("Metric\tVanilla\tPrototype\tPrototype minus vanilla");
            }

            string warning = null;
            if (results?[1]?.FailedCasts > 0 || loads[1]?.FailedCasts > 0)
                warning = "Some prototype shadows failed. Check the game log and shadow settings.";
            else if (results?[1]?.Shadows == 0 && results[1].Boulders == 0)
                warning = "No shadows were printed. Try a map with trees or ReGrowth boulders.";
            if (warning != null)
                report?.AppendLine(warning);
            Widgets.Label(new Rect(0, 113, w, 28), warning ?? notice ?? "The comparison pauses the game and holds the camera still.");
            Widgets.DrawHighlight(new Rect(0, 147, w, 27));
            Row(148, "Last comparison", "Vanilla", "Prototype", "Difference");
            Metric(177, "Frames / second", results, s => 1000 / s.FrameMilliseconds, 1);
            Metric(200, "Mean frame (ms)", results, s => s.FrameMilliseconds);
            Metric(223, "95th percentile frame (ms)", results, s => s.SlowFrameMilliseconds);
            Metric(246, "Things layer rebuild (ms)", results, s => s.BuildMilliseconds);
            ShadowMetrics(269, results);

            Widgets.DrawHighlight(new Rect(0, 367, w, 27));
            Row(368, "Load / " + loadName, "Vanilla", "Prototype", "Difference");
            report?.AppendLine("Load / " + loadName);
            Metric(397, "Load through map meshes (s)", loads, s => s.BuildMilliseconds / 1000);
            ShadowMetrics(420, loads);
            Widgets.DrawLineHorizontal(0, 520, w);
            Widgets.Label(new Rect(0, 530, w, 74),
                "With Dev Mode on, load the same save in both modes. Differences show prototype minus vanilla. " +
                "Totals include shadow setup. Frame times include waiting for the frame cap.");
            if (copy)
            {
                GUIUtility.systemCopyBuffer = report.ToString();
                notice = "Report copied to clipboard.";
            }

            void ShadowMetrics(float y, TreeShadowSample[] samples)
            {
                Metric(y, "Tree shadows (ms)", samples, s => s.ShadowMilliseconds);
                Metric(y + 23, "Tree shadow prints", samples, s => s.Shadows, 0);
                Metric(y + 46, "Boulder shadows (ms)", samples, s => s.BoulderMilliseconds);
                Metric(y + 69, "Boulder shadow prints", samples, s => s.Boulders, 0);
            }

            void Metric(float y, string label, TreeShadowSample[] samples, Func<TreeShadowSample, double> read, int digits = 2)
            {
                double? vanilla = samples?[0] == null ? null : read(samples[0]);
                double? custom = samples?[1] == null ? null : read(samples[1]);
                double? delta = custom - vanilla;
                string Format(double? value) => value?.ToString("F" + digits) ?? "—";
                string difference = (delta > 0 ? "+" : "") + Format(delta);
                Row(y, label, Format(vanilla), Format(custom), difference);
                report?.AppendLine($"{label}\t{Format(vanilla)}\t{Format(custom)}\t{difference}");
            }

            void Row(float y, string label, string vanilla, string custom, string difference)
            {
                Widgets.LabelEllipses(new Rect(6, y, 247, 26), label);
                Text.Anchor = TextAnchor.UpperRight;
                Widgets.Label(new Rect(254, y, 111, 26), vanilla);
                Widgets.Label(new Rect(373, y, 120, 26), custom);
                Widgets.Label(new Rect(501, y, w - 508, 26), difference);
                Text.Anchor = TextAnchor.UpperLeft;
            }
        }
    }
}
