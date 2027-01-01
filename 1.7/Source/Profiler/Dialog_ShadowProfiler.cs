using System.Linq;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    internal sealed class Dialog_ShadowProfiler : Window
    {
        private const float RowHeight = 25f;
        private const float LabelWidth = 161f;

        private readonly Map map = Find.CurrentMap;
        private ShadowBenchmark benchmark;
        private string notice = "RG_ShadowProfiler.Method".Translate();

        public override Vector2 InitialSize => new(844f, 654f);
        public override bool IsDebug => true;

        internal Dialog_ShadowProfiler()
        {
            optionalTitle = "RG_ShadowProfiler.Title".Translate();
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
            if (Application.isFocused is false || Find.CurrentMap != map)
            {
                StopBenchmark("RG_ShadowProfiler.Cancelled");
            }
            else if (benchmark.Update())
            {
                StopBenchmark("RG_ShadowProfiler.Complete");
            }
        }

        private void StopBenchmark(string message)
        {
            benchmark.Restore();
            benchmark = null;
            notice = message.Translate();
        }

        public override void PostClose()
        {
            base.PostClose();
            benchmark?.Restore();
        }

        public override void DoWindowContents(Rect rect)
        {
            var list = new Listing_Standard();
            list.Begin(rect);
            if (benchmark != null)
            {
                list.Label(benchmark.Status);
                list.Label("RG_ShadowProfiler.Running".Translate());
                if (list.ButtonText("RG_ShadowProfiler.Cancel".Translate()))
                {
                    StopBenchmark("RG_ShadowProfiler.Cancelled");
                }
                list.End();
                return;
            }

            list.Label("RG_ShadowProfiler.Session".Translate(ShadowProfiler.Name(ShadowRenderer.Mode), ShadowProfiler.LoadLabel()));
            DoButtons(list.GetRect(34f));
            list.Gap(6f);
            list.Label(notice);

            var header = list.GetRect(RowHeight);
            Widgets.DrawHighlight(header);
            DoRow(header, ShadowProfiler.Columns.Select(column => $"RG_ShadowProfiler.Column.{column}".Translate().ToString()).ToArray());
            foreach (var mode in ShadowProfiler.Modes)
            {
                var row = list.GetRect(RowHeight);
                if (mode == ShadowRenderer.Mode)
                {
                    Widgets.DrawHighlight(row);
                }
                DoRow(row, ShadowProfiler.Row(mode, map));
            }

            list.GapLine();
            list.Label("RG_ShadowProfiler.Explanation".Translate());
            if (list.ButtonText("RG_ShadowProfiler.CountRebuilds".Translate()))
            {
                ShadowProfiler.Rebuilds = new ShadowRebuildCount();
                Close();
            }
            list.Label(ShadowProfiler.RebuildLabel(map) ?? "RG_ShadowProfiler.CountRebuilds.Desc".Translate());
            list.End();
        }

        private void DoButtons(Rect rect)
        {
            var modes = ShadowProfiler.Modes;
            var width = rect.width / 4f;
            var button = new Rect(rect.x, rect.y, width - 6f, rect.height);
            if (Widgets.ButtonText(button, "RG_ShadowProfiler.ChooseMode".Translate()))
            {
                Find.WindowStack.Add(new FloatMenu(modes.Select(mode => new FloatMenuOption(ShadowProfiler.Name(mode), () =>
                {
                    ShadowProfiler.SwitchMode(mode);
                    notice = "RG_ShadowProfiler.ModeChanged".Translate();
                })).ToList()));
            }
            button.x += width;
            if (Widgets.ButtonText(button, "RG_ShadowProfiler.CompareAll".Translate(modes.Length * 6)))
            {
                StartBenchmark(modes);
            }
            button.x += width;
            if (Widgets.ButtonText(button, "RG_ShadowProfiler.CompareBaseline".Translate(12)))
            {
                StartBenchmark([ShadowSystem.None, ShadowSystem.All]);
            }
            button.x += width;
            if (Widgets.ButtonText(button, "RG_ShadowProfiler.CopyReport".Translate()))
            {
                GUIUtility.systemCopyBuffer = ShadowProfiler.Report(map);
                notice = "RG_ShadowProfiler.Copied".Translate();
            }
        }

        private void StartBenchmark(ShadowSystem[] modes)
        {
            if (ShadowRenderer.Configured == ShadowSystem.None)
            {
                notice = "RG_ShadowProfiler.NothingEnabled".Translate();
            }
            else if (map.Biome.disableShadows || DebugViewSettings.drawShadows is false)
            {
                notice = "RG_ShadowProfiler.ShadowsOff".Translate();
            }
            else
            {
                benchmark = new ShadowBenchmark(map, modes);
            }
        }

        private void DoRow(Rect rect, string[] values)
        {
            Widgets.LabelEllipses(new Rect(rect.x + 5f, rect.y, LabelWidth - 5f, rect.height), values[0]);
            Text.Anchor = TextAnchor.UpperRight;
            var width = (rect.width - LabelWidth - 6f) / (values.Length - 1);
            for (int i = 1; i < values.Length; i++)
            {
                Widgets.Label(new Rect(rect.x + LabelWidth + width * (i - 1), rect.y, width, rect.height), values[i]);
            }
            Text.Anchor = TextAnchor.UpperLeft;
        }
    }
}
