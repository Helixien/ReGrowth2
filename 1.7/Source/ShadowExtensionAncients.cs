using Verse;

namespace ReGrowthCore
{
    // Supply a height for ruins without a vanilla shadow. Leave ThingDef's
    // shadow fields untouched so disabling the setting restores the original art.
    public sealed class ShadowExtensionAncients : DefModExtension
    {
        public float shadowHeight;

        internal static bool HasHeights { get; private set; }

        public override void ResolveReferences(Def parentDef)
        {
            if (parentDef is not ThingDef { category: ThingCategory.Building })
                Log.Error($"Config error in {parentDef.defName}: ShadowExtensionAncients requires a building.");
            else if (!(shadowHeight > 0f && shadowHeight <= 1f))
                Log.Error($"Config error in {parentDef.defName}: shadowHeight must be greater than 0 and at most 1.");
            else
                HasHeights = true;
        }
    }
}
