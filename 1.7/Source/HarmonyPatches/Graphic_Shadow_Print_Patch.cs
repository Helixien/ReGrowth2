using HarmonyLib;
using Verse;

namespace ReGrowthCore
{
    [HarmonyPatch(typeof(Graphic_Shadow), nameof(Graphic_Shadow.Print))]
    internal static class Graphic_Shadow_Print_Patch
    {
        private static bool Prefix(Graphic_Shadow __instance, SectionLayer layer, Thing thing, float extraRotation,
            ShadowData ___shadowInfo)
        {
            return DebugViewSettings.drawShadows is false || thing is not Building
                || !ShadowRenderer.TryReplaceStructure(thing, __instance, ___shadowInfo, thing.Rotation, extraRotation, layer, default);
        }
    }
}
