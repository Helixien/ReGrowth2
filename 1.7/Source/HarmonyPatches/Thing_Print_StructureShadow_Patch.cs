using HarmonyLib;
using Verse;

namespace ReGrowthCore
{
    [HarmonyPatch(typeof(Thing), nameof(Thing.Print))]
    internal static class Thing_Print_StructureShadow_Patch
    {
        private static void Postfix(Thing __instance, SectionLayer layer)
        {
            var def = __instance.def;
            if (!DebugViewSettings.drawShadows || def.dontPrint || def.modExtensions == null || __instance is not Building)
                return;

            if (ShadowEligibility.BuildingExtension(def) is { } building)
            {
                ShadowRenderer.TryRenderStructure(__instance, __instance.Graphic, building.HeightFor(def),
                    __instance.Rotation, 0f, layer, default, building);
            }
            else if (ShadowRenderer.Enabled(ShadowSystem.Ancients)
                && def.GetModExtension<ShadowExtensionAncients>() is { } extension && ShadowEligibility.NeedsShadow(def))
            {
                ShadowRenderer.TryRenderStructure(__instance, __instance.Graphic, extension.shadowHeight,
                    __instance.Rotation, 0f, layer, default, shadowMaskPath: extension.shadowMaskPath);
            }
        }
    }
}
