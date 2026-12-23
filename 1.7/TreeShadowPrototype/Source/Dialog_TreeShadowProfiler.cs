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

        public override Vector2 InitialSize => new(670f, 602f);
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
                Log.Error("[ReGrowth] Tree shadow comparison failed. " + ex);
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
            Widgets.Label(new Rect(0, 0, w, 36), "ReGrowth   /   Tree shadow profiler");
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
                report.AppendLine($"ReGrowth tree shadows | {mode} active | Map {map.uniqueID} | {map.Size.x} x {map.Size.z}");
                report.AppendLine($"Patch setup {TreeShadowProfiler.PatchMilliseconds:F2} ms");
                report.AppendLine("Metric\tVanilla\tPrototype\tPrototype minus vanilla");
            }

            string warning = null;
            if (results?[1]?.FailedCasts > 0 || loads[1]?.FailedCasts > 0)
                warning = "Some prototype shadows failed. The totals include fallback work.";
            else if (results?[1]?.Shadows == 0)
                warning = "No tree shadows were printed. Try a forested map with shadows enabled.";
            if (warning != null)
                report?.AppendLine(warning);
            Widgets.Label(new Rect(0, 113, w, 28), warning ?? notice ?? "The comparison pauses the game and holds the camera still.");
            Widgets.DrawHighlight(new Rect(0, 147, w, 27));
            Row(148, "Last comparison", "Vanilla", "Prototype", "Difference");
            Metric(180, "Frames / second", results, s => 1000 / s.FrameMilliseconds, 1);
            Metric(205, "Mean frame (ms)", results, s => s.FrameMilliseconds);
            Metric(230, "95th percentile frame (ms)", results, s => s.SlowFrameMilliseconds);
            Metric(255, "Things layer rebuild (ms)", results, s => s.BuildMilliseconds);
            Metric(280, "Tree shadows in rebuild (ms)", results, s => s.ShadowMilliseconds);
            Metric(305, "Shadow prints per rebuild", results, s => s.Shadows, 0);

            Widgets.DrawHighlight(new Rect(0, 340, w, 27));
            Row(341, "Load / " + loadName, "Vanilla", "Prototype", "Difference");
            report?.AppendLine("Load / " + loadName);
            Metric(373, "Load through map meshes (s)", loads, s => s.BuildMilliseconds / 1000);
            Metric(398, "Tree shadows in load (ms)", loads, s => s.ShadowMilliseconds);
            Metric(423, "Shadow prints in load", loads, s => s.Shadows, 0);
            Widgets.DrawLineHorizontal(0, 455, w);
            Widgets.Label(new Rect(0, 465, w, 95),
                "For load times, switch modes and load the same save once in each mode with Dev Mode on. " +
                "The difference is prototype minus vanilla. Shadow time is included in each total. " +
                "Frame times include waiting for the frame cap.");
            if (copy)
            {
                GUIUtility.systemCopyBuffer = report.ToString();
                notice = "Report copied to clipboard.";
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
