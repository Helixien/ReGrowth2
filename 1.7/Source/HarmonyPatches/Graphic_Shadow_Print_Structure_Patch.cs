using HarmonyLib;
using Verse;

namespace ReGrowthCore
{
    // Replace existing shadows here. Ancient razor wire has no shadow data
    // and is handled separately when its linked graphic is printed.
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
