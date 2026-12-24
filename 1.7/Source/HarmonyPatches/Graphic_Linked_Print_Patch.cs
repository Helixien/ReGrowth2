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
            if (__1 is not Building || __1.def.defName != "AncientRazorWire" || !DebugViewSettings.drawShadows)
                return;

            // Let the usual replacement path handle shadows supplied by other mods.
            if (__1.def.staticSunShadowHeight > 0f || __1.def.graphicData?.shadowData != null
                || __instance.ShadowGraphic != null || __1.Graphic != __instance)
                return;

            var system = ShadowRenderer.SystemFor(__1, ShadowSystem.Ancients);
            if (system != ShadowSystem.None)
                ShadowRenderer.TryRenderStructure(__1, __instance, system, RazorWireHeight, __1.Rotation, 0f, __0, default);
        }
    }
}
