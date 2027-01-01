using HarmonyLib;
using Verse;

namespace ReGrowthCore
{
    [HarmonyPatch(typeof(Thing), nameof(Thing.Print))]
    internal static class Thing_Print_AncientShadow_Patch
    {
        private static void Postfix(Thing __instance, SectionLayer layer)
        {
            var def = __instance.def;
            if (ShadowRenderer.Enabled(ShadowSystem.Ancients) && DebugViewSettings.drawShadows && def.dontPrint is false
                && def.GetModExtension<ShadowExtensionAncients>() is { } extension && ShadowEligibility.NeedsShadow(def))
            {
                ShadowRenderer.TryRenderStructure(__instance, __instance.Graphic, extension.shadowHeight,
                    __instance.Rotation, 0f, layer, default);
            }
        }
    }
}
