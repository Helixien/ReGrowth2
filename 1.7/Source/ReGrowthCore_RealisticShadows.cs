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
            ("Buildings", ShadowSystem.Buildings),
            // Keep the original save key for existing settings.
            ("Torches", ShadowSystem.LightSources)
        ];

        internal ShadowSystem Selected { get; private set; } = ShadowSystem.Defaults;

        public override void ExposeData()
        {
            foreach (var (name, systems) in options)
            {
                bool enabled = (Selected & systems) != 0;
                Scribe_Values.Look(ref enabled, name, (ShadowSystem.Defaults & systems) != 0);
                Set(systems, enabled);
            }
        }

        public override void DoSettings(ModSettingsContainer container, Listing_Standard list)
        {
            foreach (var (name, systems) in options)
            {
                string key = "RG_RealisticShadows." + name;
                bool enabled = (Selected & systems) != 0;
                DoCheckbox(list, key.Translate(), ref enabled, (key + ".Desc").Translate());
                Set(systems, enabled);
            }
        }

        private void Set(ShadowSystem systems, bool enabled)
        {
            Selected = enabled ? Selected | systems : Selected & ~systems;
        }

        public override void CopyFrom(PatchOperationWorker savedWorker)
        {
            if (savedWorker is ReGrowthCore_RealisticShadows saved)
                Selected = saved.Selected;
        }

        public override void Reset() => Selected = ShadowSystem.Defaults;

        public override void ApplySettings()
        {
            base.ApplySettings();
            ShadowRenderer.Configure(Selected);
        }
    }
}
