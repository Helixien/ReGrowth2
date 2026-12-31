using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    [HarmonyPatch]
    public static class BoulderMiningDesignations
    {
        private static Mineable BoulderAt(Map map, IntVec3 cell)
        {
            if (!cell.InBounds(map)) return null;
            Mineable rock = cell.GetFirstMineable(map);
            return rock != null && rock.def.size != IntVec2.One && rock.def.HasModExtension<BoulderProperties>()
                ? rock : null;
        }

        [HarmonyPatch(typeof(DesignationManager), nameof(DesignationManager.AddDesignation))]
        [HarmonyPrefix]
        public static bool BeforeAdd(DesignationManager __instance, Designation newDes)
        {
            if (newDes.def != DesignationDefOf.Mine) return true;

            var rock = BoulderAt(__instance.map, newDes.target.Cell);
            if (rock == null) return true;
            if (__instance.DesignationAt(rock.Position, newDes.def) != null) return false;

            newDes.target = rock.Position;
            return true;
        }

        private static Matrix4x4 MarkerMatrix(Mineable rock, Designation order)
        {
            var rect = rock.OccupiedRect();
            var center = rect.CenterVector3;
            center.y = order.DesignationDrawAltitude;
            return Matrix4x4.TRS(center, Quaternion.identity, new Vector3(rect.Width, 1f, rect.Height));
        }

        // RimWorld caches one transform per cell order. Resize it only when the mining batch changes.
        [HarmonyPatch(typeof(DesignationManager), nameof(DesignationManager.CalculateCellDesignationDrawMatricies))]
        [HarmonyPrefix]
        public static void BeforeBatch(DesignationManager __instance, DesignationDef def, out bool __state)
        {
            __state = def == DesignationDefOf.Mine && __instance.designationMatriciesDirty[def];
        }

        [HarmonyPatch(typeof(DesignationManager), nameof(DesignationManager.CalculateCellDesignationDrawMatricies))]
        [HarmonyPostfix]
        public static void AfterBatch(DesignationManager __instance, DesignationDef def, bool __state)
        {
            if (!__state) return;

            var orders = __instance.designationsByDef[def];
            int i = 0;
            foreach (var batch in __instance.cellDesignationDrawMatricies[def])
            {
                for (int j = 0; j < batch.Length; j++, i++)
                {
                    if (i >= orders.Count) return;
                    var rock = BoulderAt(__instance.map, orders[i].target.Cell);
                    if (rock != null) batch[j] = MarkerMatrix(rock, orders[i]);
                }
            }
        }

        // The non-instanced renderer draws each designation directly.
        [HarmonyPatch(typeof(Designation), nameof(Designation.DesignationDraw))]
        [HarmonyPrefix]
        public static bool BeforeDraw(Designation __instance)
        {
            if (__instance.def != DesignationDefOf.Mine || __instance.designationManager == null) return true;
            var rock = BoulderAt(__instance.designationManager.map, __instance.target.Cell);
            if (rock == null) return true;

            Graphics.DrawMesh(MeshPool.plane10, MarkerMatrix(rock, __instance), __instance.IconMat, 0);
            return false;
        }

        [HarmonyPatch(typeof(Map), nameof(Map.FinalizeInit))]
        [HarmonyPostfix]
        public static void AfterMapInit(Map __instance)
        {
            // Loading bypasses AddDesignation. Collapse partial orders from older saves after rocks spawn.
            var manager = __instance.designationManager;
            foreach (var order in manager.SpawnedDesignationsOfDef(DesignationDefOf.Mine).ToList())
            {
                var rock = BoulderAt(__instance, order.target.Cell);
                if (rock == null || order.target.Cell == rock.Position) continue;

                manager.RemoveDesignation(order);
                if (manager.DesignationAt(rock.Position, order.def) == null)
                    manager.AddDesignation(new Designation(rock.Position, order.def, order.colorDef));
            }
        }
    }
}
