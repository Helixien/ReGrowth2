using HarmonyLib;
using Verse;

namespace ReGrowthCore
{
    [HarmonyPatch(typeof(SectionLayer_Things), nameof(SectionLayer.Regenerate))]
    internal static class SectionLayer_Things_Regenerate_Patch
    {
        private static void Prefix(SectionLayer __instance) => TreeShadow.SetLayer(__instance);

        private static void Finalizer() => TreeShadow.SetLayer(null);
    }
}
