using Verse;

namespace ReGrowthCore
{
    public sealed class LightShadowExtension : DefModExtension
    {
        public bool isOpenFlame;
        public bool? flickers;
        public float movementSpeed = 1f;
        public bool affectedByWind;

        internal bool Moves => isOpenFlame && movementSpeed > 0f;
        internal bool Flickers => flickers ?? isOpenFlame;
        internal bool Valid { get; private set; }

        public override void ResolveReferences(Def parent)
        {
            base.ResolveReferences(parent);
            // RimWorld only runs the full ConfigErrors pass in developer mode.
            // Report invalid XML here in normal play as well, once per definition.
            Valid = false;
            if (parent is not ThingDef { category: ThingCategory.Building } def)
                Log.Error($"Config error in {parent}: LightShadowExtension can only be used on buildings.");
            else if (def.comps == null || !def.HasAssignableCompFrom(typeof(CompGlower)))
                Log.Error($"Config error in {parent}: LightShadowExtension requires a CompGlower.");
            else if (!float.IsFinite(movementSpeed) || movementSpeed < 0f)
                Log.Error($"Config error in {parent}: LightShadowExtension movementSpeed must be a finite, non-negative number.");
            else
                Valid = true;
        }
    }
}
