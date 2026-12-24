using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    internal sealed class Dialog_ShadowProfiler : Window
    {
        private readonly Map map = Find.CurrentMap;
        private ShadowBenchmark benchmark;
        private string notice;
        private bool stopRequested;

        public override Vector2 InitialSize => new(844f, 654f);
        public override bool IsDebug => true;

        internal Dialog_ShadowProfiler()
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

            try
            {
                if (stopRequested || !Application.isFocused || Find.CurrentMap != map || !DebugViewSettings.drawShadows)
                {
                    StopBenchmark("Cancelled. Previous results kept.");
                    return;
                }

                if (benchmark.Update())
                    StopBenchmark("Complete. Shadow mode and frame limit restored.");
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
            Widgets.Label(new Rect(0, 0, w, 36), "ReGrowth   /   Shadow profiler");
            Text.Font = GameFont.Small;

            if (benchmark != null)
            {
                Widgets.Label(new Rect(0, 46, w, 28), benchmark.Status);
                Widgets.Label(new Rect(0, 80, w, 28), "FPS limit temporarily disabled. Keep RimWorld in focus. Closing this window cancels the comparison.");
                if (Widgets.ButtonText(new Rect(0, 120, 190, 36), "Cancel comparison"))
                    stopRequested = true;
                return;
            }

            var results = ShadowProfiler.ResultsMap == map.uniqueID ? ShadowProfiler.Results : null;
            var loads = ShadowProfiler.Loads;
            var loadName = ShadowProfiler.LoadName ?? (loads.Count == 0 ? "No load recorded" : "New colony");
            Widgets.LabelEllipses(new Rect(0, 36, w, 28), $"Session mode   /   {ShadowProfiler.Name(ShadowRenderer.Mode)}      •      Load   /   {loadName}");

            if (Widgets.ButtonText(new Rect(0, 68, 151, 34), "Choose mode"))
            {
                var options = new List<FloatMenuOption>();
                foreach (var mode in ShadowProfiler.Modes)
                    options.Add(new FloatMenuOption(ShadowProfiler.Name(mode), () =>
                    {
                        ShadowProfiler.SwitchMode(mode);
                        notice = "Mode changed. Reload the same save to record a load time.";
                    }));
                Find.WindowStack.Add(new FloatMenu(options));
            }
            if (Widgets.ButtonText(new Rect(158, 68, 210, 34), $"Compare all (~{ShadowProfiler.Modes.Length * 6} s)"))
                Start(true);
            if (Widgets.ButtonText(new Rect(375, 68, 243, 34), "Baseline vs enabled (~12 s)"))
                Start(false);
            if (Widgets.ButtonText(new Rect(625, 68, w - 625, 34), "Copy report"))
            {
                GUIUtility.systemCopyBuffer = ShadowReport.Create(map, results);
                notice = "Report copied, including setup times, shadow counts and the engine frame limit.";
            }
            Widgets.Label(new Rect(0, 109, w, 28), notice ?? "The comparison pauses the game, holds the camera still and temporarily removes the FPS limit.");
            Widgets.DrawHighlight(new Rect(0, 140, w, 27));
            Row(141, "Mode", "FPS", "Mean ms", "P95 ms", "Delta ms", "Things ms", "Sun ms", "Load s");
            float y = 169;
            double? baseline = results?[ShadowSystem.None].MeanMs;
            foreach (var mode in ShadowProfiler.Modes)
            {
                ShadowSample s = null;
                results?.TryGetValue(mode, out s);
                loads.TryGetValue(mode, out var load);
                if (mode == ShadowRenderer.Mode)
                    Widgets.DrawHighlight(new Rect(0, y, w, 25));
                string label = ShadowProfiler.Name(mode) + (s?.NoOutput == true ? " *" : "");
                Row(y, label, Format(s?.Fps, 1), Format(s?.MeanMs), Format(s?.P95Ms),
                    (s?.MeanMs - baseline)?.ToString("+0.00;-0.00;0.00", CultureInfo.CurrentCulture) ?? "—",
                    Format(s?.ThingsMs), Format(s?.SunMs), Format(load?.LoadSeconds));
                y += 25;
            }

            Widgets.DrawLineHorizontal(0, y + 2, w);
            Widgets.Label(new Rect(0, y + 8, w, 72),
                "Baseline turns off all ReGrowth shadow replacements. Delta is the change in mean frame time. " +
                "Things and Sun are whole-map rebuilds. For load times, choose a mode and reload the same save.\n" +
                "* No custom shadow or mask recorded. Copy the report for individual counts and timings.");
            if (Widgets.ButtonText(new Rect(0, y + 88, 206, 35), "Count live rebuilds"))
            {
                ShadowProfiler.Rebuilds = new ShadowRebuildCount();
                Close();
            }
            var count = ShadowProfiler.Rebuilds;
            Widgets.Label(new Rect(216, y + 85, w - 216, 52),
                count?.MapId == map.uniqueID && count.Seconds > 0 ? count.ToString()
                : "This closes the profiler. Play normally, then reopen it to stop and see section rebuilds per second. Pauses count toward elapsed time.");

            void Row(float top, string label, params string[] values)
            {
                Widgets.LabelEllipses(new Rect(5, top, 156, 25), label);
                Text.Anchor = TextAnchor.UpperRight;
                float col = (w - 167) / values.Length;
                for (int i = 0; i < values.Length; i++)
                    Widgets.Label(new Rect(161 + col * i, top, col, 25), values[i]);
                Text.Anchor = TextAnchor.UpperLeft;
            }

            static string Format(double? value, int digits = 2) => value?.ToString("F" + digits, CultureInfo.CurrentCulture) ?? "—";
        }

        private void Start(bool full)
        {
            if (ShadowRenderer.Configured == ShadowSystem.None)
                notice = "Enable a feature in ReGrowth's Realistic Shadows settings first.";
            else if (map.Biome?.disableShadows == true)
                notice = "This biome disables shadows. Use a map with sun shadows for the comparison.";
            else if (DebugViewSettings.drawShadows)
                benchmark = new ShadowBenchmark(map, full);
            else
                notice = "Enable Draw shadows in the debug settings first.";
        }
    }
}
