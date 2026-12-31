using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using Verse;

namespace ReGrowthCore
{
    [HarmonyPatch]
    public static class BoulderMiningDesignations
    {
        // Only the origin belongs in the designation manager. The remaining tiles are draw-only.
        private static readonly ConditionalWeakTable<DesignationManager, Dictionary<Designation, Designation[]>> overlays = new();

        private static Mineable BoulderAt(Map map, IntVec3 cell)
        {
            if (!cell.InBounds(map)) return null;
            Mineable rock = cell.GetFirstMineable(map);
            return rock != null && rock.def.size != IntVec2.One && rock.def.HasModExtension<BoulderProperties>()
                ? rock : null;
        }

        [HarmonyPatch(typeof(DesignationManager), nameof(DesignationManager.AddDesignation))]
        [HarmonyPrefix]
        public static bool BeforeAdd(DesignationManager __instance, Designation newDes, out Mineable __state)
        {
            __state = null;
            if (newDes.def != DesignationDefOf.Mine) return true;

            var rock = BoulderAt(__instance.map, newDes.target.Cell);
            if (rock == null) return true;
            if (__instance.DesignationAt(rock.Position, newDes.def) != null) return false;

            newDes.target = rock.Position;
            __state = rock;
            return true;
        }

        [HarmonyPatch(typeof(DesignationManager), nameof(DesignationManager.AddDesignation))]
        [HarmonyPostfix]
        public static void AfterAdd(DesignationManager __instance, Designation newDes, Mineable __state)
        {
            if (__state != null && newDes.designationManager == __instance)
                CacheOverlay(__instance, newDes, __state);
        }

        private static void CacheOverlay(DesignationManager manager, Designation order, Mineable rock)
        {
            var markers = new Designation[rock.def.size.Area - 1];
            int index = 0;
            foreach (var cell in rock.OccupiedRect())
            {
                if (cell == rock.Position) continue;
                markers[index++] = new Designation(cell, order.def, order.colorDef) { designationManager = manager };
            }
            overlays.GetOrCreateValue(manager)[order] = markers;
        }

        [HarmonyPatch(typeof(DesignationManager), nameof(DesignationManager.RemoveDesignation))]
        [HarmonyPostfix]
        public static void AfterRemove(DesignationManager __instance, Designation des)
        {
            if (des.def == DesignationDefOf.Mine && overlays.TryGetValue(__instance, out var orders))
                orders.Remove(des);
        }

        [HarmonyPatch(typeof(DesignationManager), nameof(DesignationManager.DrawDesignations))]
        [HarmonyPostfix]
        public static void DrawOverlays(DesignationManager __instance)
        {
            if (!overlays.TryGetValue(__instance, out var orders) || orders.Count == 0) return;
            var view = Find.CameraDriver.CurrentViewRect.ExpandedBy(3);
            foreach (var pair in orders)
            {
                if (!view.Contains(pair.Key.target.Cell)) continue;
                foreach (var marker in pair.Value)
                    marker.DesignationDraw();
            }
        }

        [HarmonyPatch(typeof(Map), nameof(Map.FinalizeInit))]
        [HarmonyPostfix]
        public static void AfterMapInit(Map __instance)
        {
            // Loading bypasses AddDesignation. Collapse partial orders from older saves after rocks spawn.
            var manager = __instance.designationManager;
            overlays.Remove(manager);
            foreach (var order in manager.SpawnedDesignationsOfDef(DesignationDefOf.Mine).ToList())
            {
                var rock = BoulderAt(__instance, order.target.Cell);
                if (rock == null) continue;
                if (order.target.Cell == rock.Position)
                {
                    CacheOverlay(manager, order, rock);
                    continue;
                }

                manager.RemoveDesignation(order);
                if (manager.DesignationAt(rock.Position, order.def) == null)
                    manager.AddDesignation(new Designation(rock.Position, order.def, order.colorDef));
            }
        }
    }
}
