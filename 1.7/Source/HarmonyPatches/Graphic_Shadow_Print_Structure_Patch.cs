using HarmonyLib;
using Verse;

namespace ReGrowthCore
{
    // Intercept the existing shadow rather than adding one to every ruin. A
    // shadowless prop, attachment or deactivated variant must stay shadowless.
    [HarmonyPatch(typeof(Graphic_Shadow), nameof(Graphic_Shadow.Print))]
    internal static class Graphic_Shadow_Print_Structure_Patch
    {
        private static bool Prefix(Graphic_Shadow __instance, SectionLayer __0, Thing __1, float __2, ShadowData ___shadowInfo)
        {
            return !DebugViewSettings.drawShadows || __1 is not Building ||
                !ShadowRenderer.TryReplaceStructure(__1, __instance, ___shadowInfo, __1.Rotation, __2, __0, default);
        }
    }
}
