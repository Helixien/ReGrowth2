using System.Collections.Generic;
using HarmonyLib;
using RimWorld.Planet;

namespace ReGrowthCore
{
    // Keep the marker in the world object holder so references and tile lookups still resolve.
    [HarmonyPatch]
    internal static class AbandonedSettlementVisibility
    {
        [HarmonyPrefix]
        [HarmonyPatch(typeof(WorldObject), nameof(WorldObject.Print))]
        private static bool Print(WorldObject __instance) => !AbandonedSettlementGizmo.IsHidden(__instance);

        [HarmonyPostfix]
        [HarmonyPatch(typeof(ExpandableWorldObjectsUtility), nameof(ExpandableWorldObjectsUtility.HiddenByRules))]
        private static void HideIcon(WorldObject __0, ref bool __result)
        {
            if (!__result && AbandonedSettlementGizmo.IsHidden(__0))
                __result = true;
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(WorldObject), nameof(WorldObject.SelectableNow), MethodType.Getter)]
        private static void SelectableNow(WorldObject __instance, ref bool __result)
        {
            if (__result && AbandonedSettlementGizmo.IsHidden(__instance))
                __result = false;
        }

        // Mouse picking also collects objects by tile without consulting SelectableNow.
        [HarmonyPostfix]
        [HarmonyPatch(typeof(GenWorldUI), nameof(GenWorldUI.WorldObjectsUnderMouse))]
        private static void WorldObjectsUnderMouse(List<WorldObject> __result)
        {
            __result.RemoveAll(AbandonedSettlementGizmo.IsHidden);
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(WorldSelector), nameof(WorldSelector.Select))]
        private static bool Select(WorldObject __0) => !AbandonedSettlementGizmo.IsHidden(__0);
    }
}
