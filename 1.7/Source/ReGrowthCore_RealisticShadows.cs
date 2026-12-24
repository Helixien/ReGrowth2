using ModSettingsFramework;
using Verse;

namespace ReGrowthCore
{
    public sealed class ReGrowthCore_RealisticShadows : PatchOperationWorker
    {
        private static readonly (string name, ShadowSystem systems)[] options = [
            ("Rocks", ShadowSystem.Rocks),
            ("Boulders", ShadowSystem.Boulders),
            ("Trees", ShadowSystem.TreePair),
            ("Pawns", ShadowSystem.Pawns),
            ("Ancients", ShadowSystem.AncientStructures),
            ("Buildings", ShadowSystem.Buildings)
        ];

        internal ShadowSystem Selected { get; private set; } = ShadowSystem.All;

        private bool fadeTreeShadows;
        internal bool FadeTreeShadows => fadeTreeShadows;

        public override void ExposeData()
        {
            foreach (var (name, systems) in options)
            {
                bool enabled = (Selected & systems) != 0;
                Scribe_Values.Look(ref enabled, name, true);
                Set(systems, enabled);
            }
            Scribe_Values.Look(ref fadeTreeShadows, "FadeTreeShadows", false);
        }

        public override void DoSettings(ModSettingsContainer container, Listing_Standard list)
        {
            foreach (var (name, systems) in options)
            {
                string key = "RG_RealisticShadows." + name;
                bool enabled = (Selected & systems) != 0;
                DoCheckbox(list, key.Translate(), ref enabled, (key + ".Desc").Translate());
                Set(systems, enabled);
                if (systems == ShadowSystem.TreePair && enabled)
                    DoCheckbox(list, "RG_RealisticShadows.FadeTreeShadows".Translate(), ref fadeTreeShadows,
                        "RG_RealisticShadows.FadeTreeShadows.Desc".Translate());
            }
        }

        private void Set(ShadowSystem systems, bool enabled)
        {
            Selected = enabled ? Selected | systems : Selected & ~systems;
        }

        public override void CopyFrom(PatchOperationWorker savedWorker)
        {
            if (savedWorker is ReGrowthCore_RealisticShadows saved)
            {
                Selected = saved.Selected;
                fadeTreeShadows = saved.fadeTreeShadows;
            }
        }

        public override void Reset()
        {
            Selected = ShadowSystem.All;
            fadeTreeShadows = false;
        }

        public override void ApplySettings()
        {
            base.ApplySettings();
            ShadowRenderer.Configure(Selected, fadeTreeShadows);
        }
    }
}
