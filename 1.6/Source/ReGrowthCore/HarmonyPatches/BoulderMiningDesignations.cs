using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using UnityEngine.Rendering;
using Verse;

namespace ReGrowthCore
{
    [HarmonyPatch]
    public static class BoulderMiningDesignations
    {
        private static readonly ConditionalWeakTable<Matrix4x4[], MarkerBatch> markerBatches = new();

        private sealed class MarkerBatch
        {
            public readonly List<Matrix4x4> regular = new();
            public readonly List<Matrix4x4> medium = new();
            public readonly List<Matrix4x4> large = new();

            public void Clear()
            {
                regular.Clear();
                medium.Clear();
                large.Clear();
            }
        }

        private static class Markers
        {
            public static readonly Material Medium = Load("Designations/RG_Mine2x2");
            public static readonly Material Large = Load("Designations/RG_Mine3x3");

            private static Material Load(string path)
            {
                var material = MaterialPool.MatFrom(path, ShaderDatabase.MetaOverlay);
                material.enableInstancing = true;
                return material;
            }
        }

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

        private static int MarkerSize(Mineable rock)
        {
            var size = rock.def.size;
            return size.x == size.z ? size.x : 1;
        }

        // Rebuild the material groups only when RimWorld rebuilds the corresponding matrix array.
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
                if (i >= orders.Count) break;
                markerBatches.TryGetValue(batch, out var markers);
                markers?.Clear();
                for (int j = 0; j < batch.Length && i < orders.Count; j++, i++)
                {
                    var rock = BoulderAt(__instance.map, orders[i].target.Cell);
                    if (rock != null) batch[j] = MarkerMatrix(rock, orders[i]);
                    int size = rock == null ? 1 : MarkerSize(rock);
                    if (size != 2 && size != 3)
                    {
                        markers?.regular.Add(batch[j]);
                        continue;
                    }

                    if (markers == null)
                    {
                        markers = new MarkerBatch();
                        markerBatches.Add(batch, markers);
                        for (int k = 0; k < j; k++) markers.regular.Add(batch[k]);
                    }
                    (size == 2 ? markers.medium : markers.large).Add(batch[j]);
                }
                if (markers != null && markers.medium.Count == 0 && markers.large.Count == 0)
                    markerBatches.Remove(batch);
            }
        }

        // Only redirect the designation renderer's instanced calls. Other renderers are untouched.
        [HarmonyPatch(typeof(DesignationManager), nameof(DesignationManager.DrawDesignations))]
        [HarmonyTranspiler]
        public static IEnumerable<CodeInstruction> DrawBatches(IEnumerable<CodeInstruction> instructions)
        {
            var replacement = AccessTools.Method(typeof(BoulderMiningDesignations), nameof(DrawBatch));
            var original = AccessTools.Method(typeof(Graphics), nameof(Graphics.DrawMeshInstanced),
                replacement.GetParameters().Select(p => p.ParameterType).ToArray());
            return instructions.MethodReplacer(original, replacement);
        }

        private static void DrawBatch(Mesh mesh, int submesh, Material material, Matrix4x4[] matrices,
            int count, MaterialPropertyBlock properties, ShadowCastingMode shadows, bool receive, int layer)
        {
            if (!markerBatches.TryGetValue(matrices, out var markers))
            {
                Graphics.DrawMeshInstanced(mesh, submesh, material, matrices, count, properties, shadows, receive, layer);
                return;
            }

            if (markers.regular.Count > 0) Draw(material, markers.regular);
            if (markers.medium.Count > 0) Draw(Markers.Medium, markers.medium);
            if (markers.large.Count > 0) Draw(Markers.Large, markers.large);

            void Draw(Material mat, List<Matrix4x4> group) =>
                Graphics.DrawMeshInstanced(mesh, submesh, mat, group, properties, shadows, receive, layer);
        }

        // The non-instanced renderer draws each designation directly.
        [HarmonyPatch(typeof(Designation), nameof(Designation.DesignationDraw))]
        [HarmonyPrefix]
        public static bool BeforeDraw(Designation __instance)
        {
            if (__instance.def != DesignationDefOf.Mine || __instance.designationManager == null) return true;
            var rock = BoulderAt(__instance.designationManager.map, __instance.target.Cell);
            if (rock == null) return true;

            var material = MarkerSize(rock) switch
            {
                2 => Markers.Medium,
                3 => Markers.Large,
                _ => __instance.IconMat
            };
            Graphics.DrawMesh(MeshPool.plane10, MarkerMatrix(rock, __instance), material, 0);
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
