using HarmonyLib;
using Verse;

namespace ReGrowthCore
{
    [HarmonyPatch(typeof(GlowGrid), nameof(GlowGrid.GlowGridUpdate_First))]
    internal static class GlowGrid_GlowGridUpdate_First_Patch
    {
        // The game clears both flags after updating its light buffers.
        private static void Prefix(bool ___anyDirtyLight, bool ___anyDirtyCell)
        {
            if ((___anyDirtyLight || ___anyDirtyCell) && ShadowRenderer.Enabled(ShadowSystem.LightSources))
                LightMix.Invalidate();
        }
    }
}
