using HarmonyLib;
using Verse;

namespace ReGrowthCore
{
    [HarmonyPatch(typeof(Graphic_Linked), nameof(Graphic_Linked.Print))]
    internal static class Graphic_Linked_Print_Patch
    {
        private const float RazorWireHeight = 0.5f; // Same height as AncientFence.

        private static void Postfix(Graphic_Linked __instance, SectionLayer __0, Thing __1)
        {
            if (ShadowEligibility.NeedsRazorWireShadow(__1, __instance))
                ShadowRenderer.TryRenderStructure(__1, __instance, ShadowSystem.Ancients,
                    RazorWireHeight, __1.Rotation, 0f, __0, default);
        }
    }
}
