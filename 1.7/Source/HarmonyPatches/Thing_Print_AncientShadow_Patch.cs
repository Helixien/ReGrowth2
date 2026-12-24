using HarmonyLib;
using Verse;

namespace ReGrowthCore
{
    // Print once at the building root, including multi-cell wrecks and random debris.
    [HarmonyPatch(typeof(Thing), nameof(Thing.Print))]
    internal static class Thing_Print_AncientShadow_Patch
    {
        private static void Postfix(Thing __instance, SectionLayer __0)
        {
            float height = ShadowEligibility.AncientShadowHeight(__instance);
            if (height > 0f)
                ShadowRenderer.TryRenderStructure(__instance, __instance.Graphic, ShadowSystem.Ancients,
                    height, __instance.Rotation, 0f, __0, default);
        }
    }
}
