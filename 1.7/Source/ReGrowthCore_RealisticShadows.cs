using ModSettingsFramework;
using Verse;

namespace ReGrowthCore
{
    public sealed class ReGrowthCore_RealisticShadows : PatchOperationWorker
    {
        private static readonly (string name, ShadowSystem systems)[] options = [
            ("Rocks", ShadowSystem.Rocks),
            ("Boulders", ShadowSystem.Boulders),
            ("Trees", ShadowSystem.Trees),
            ("Pawns", ShadowSystem.Pawns),
            ("Ancients", ShadowSystem.Ancients),
            ("Buildings", ShadowSystem.Buildings),
            ("GlassWalls", ShadowSystem.GlassWalls)
        ];

        private ShadowSystem selected = ShadowSystem.All;
        private bool fadeTreeShadows;
        private bool profiler;

        public override void ExposeData()
        {
            foreach (var (name, systems) in options)
            {
                var enabled = (selected & systems) != 0;
                // Older profiles controlled glass through Buildings. Save the separate choice explicitly.
                bool glass = systems == ShadowSystem.GlassWalls;
                bool defaultValue = !glass || (selected & ShadowSystem.Buildings) != 0;
                Scribe_Values.Look(ref enabled, name, defaultValue, forceSave: glass);
                Set(systems, enabled);
            }
            Scribe_Values.Look(ref fadeTreeShadows, "FadeTreeShadows");
            Scribe_Values.Look(ref profiler, "Profiler");
        }

        public override void DoSettings(ModSettingsContainer container, Listing_Standard list)
        {
            foreach (var (name, systems) in options)
            {
                if (systems == ShadowSystem.GlassWalls && !ShadowEligibility.HasGlassWalls)
                    continue;
                string key = "RG_RealisticShadows." + name;
                var enabled = (selected & systems) != 0;
                DoCheckbox(list, key.Translate(), ref enabled, (key + ".Desc").Translate());
                Set(systems, enabled);
                if (systems == ShadowSystem.Trees && enabled)
                    DoCheckbox(list, "RG_RealisticShadows.FadeTreeShadows".Translate(), ref fadeTreeShadows,
                        "RG_RealisticShadows.FadeTreeShadows.Desc".Translate());
            }
            DoCheckbox(list, "RG_RealisticShadows.Profiler".Translate(), ref profiler,
                "RG_RealisticShadows.Profiler.Desc".Translate());
        }

        private void Set(ShadowSystem systems, bool enabled)
        {
            selected = enabled ? selected | systems : selected & ~systems;
        }

        public override void CopyFrom(PatchOperationWorker savedWorker)
        {
            var saved = (ReGrowthCore_RealisticShadows)savedWorker;
            selected = saved.selected;
            fadeTreeShadows = saved.fadeTreeShadows;
            profiler = saved.profiler;
        }

        public override void Reset()
        {
            selected = ShadowSystem.All;
            fadeTreeShadows = false;
            profiler = false;
        }

        public override void ApplySettings()
        {
            base.ApplySettings();
            ShadowRenderer.Configure(selected, fadeTreeShadows, profiler);
        }
    }
}
