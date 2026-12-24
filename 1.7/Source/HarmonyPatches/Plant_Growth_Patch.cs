using HarmonyLib;
using RimWorld;
using System.Collections.Generic;
using System.Reflection;
using Verse;

namespace ReGrowthCore
{
    // Wild plants can cross a threshold between ordinary section rebuilds.
    // TickLong writes growthInt directly. Plant.Growth covers explicit changes.
    [HarmonyPatch]
    internal static class Plant_Growth_Patch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(Plant), nameof(Plant.TickLong));
            yield return AccessTools.PropertySetter(typeof(Plant), nameof(Plant.Growth));
        }

        private static void Prefix(Plant __instance, out float __state) => __state = __instance.Growth;

        private static void Postfix(Plant __instance, float __state)
        {
            if (!ShadowRenderer.Enabled(ShadowSystem.Trees) || __state == __instance.Growth || !__instance.Spawned
                || __instance.def.drawerType == DrawerType.RealtimeOnly)
                return;

            var settings = __instance.def.GetModExtension<ShadowExtensionPlants>();
            if (settings?.minimumGrowth is not { } threshold || (__state < threshold) == (__instance.Growth < threshold)
                || !ShadowEligibility.Casts(__instance.def, settings, out _))
                return;

            __instance.Map.mapDrawer?.MapMeshDirty(__instance.Position, MapMeshFlagDefOf.Things);
        }
    }
}
