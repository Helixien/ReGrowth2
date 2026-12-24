using HarmonyLib;
using RimWorld;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    // SectionLayer_SunShadows is internal in RimWorld 1.7.
    [HarmonyPatch("Verse.SectionLayer_SunShadows", nameof(SectionLayer.Regenerate), MethodType.Normal)]
    public static class SectionLayer_SunShadows_Regenerate_Patch
    {
        private static Material rockShadowStencil;
        private sealed class LayerState
        {
            internal ulong addedFlags;
        }

        // These layers outlive the setting. Remember only the change flags
        // we added so that disabling the last feature also removes its work.
        private static readonly ConditionalWeakTable<SectionLayer, LayerState> layers = new();

        internal static void ClearStencils()
        {
            foreach (var (layer, state) in layers)
            {
                GetStencilMesh(layer)?.Clear(MeshParts.All);
                layer.relevantChangeTypes &= ~state.addedFlags;
            }
            layers.Clear();
        }

        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var codes = new List<CodeInstruction>(instructions);
            int index = FindShadowHeightCheck(codes);
            // Read the same cell coordinates as the edifice lookup. Multi-cell
            // structures must contribute their outline only at the root cell.
            var cellIndex = AccessTools.Method(typeof(CellIndices), nameof(CellIndices.CellToIndex),
                [typeof(int), typeof(int)]);
            int lookup = index < 0 ? -1 : codes.FindLastIndex(index, c => c.Calls(cellIndex));
            if (lookup < 2 || !codes[lookup - 2].IsLdloc() || !codes[lookup - 1].IsLdloc())
            {
                Log.Warning("[ReGrowth] Could not identify the rock shadow height check. Keeping vanilla sun shadows.");
                return codes;
            }

            // The edifice is already on the stack. Pass it and this layer to the
            // replacement, preserving labels and the original branch for zero height.
            codes[index].opcode = OpCodes.Ldarg_0;
            codes[index].operand = null;
            codes[index + 1].opcode = OpCodes.Call;
            codes[index + 1].operand = AccessTools.Method(typeof(SectionLayer_SunShadows_Regenerate_Patch), nameof(PrintShadowOrGetHeight));
            codes.Insert(index + 1, codes[lookup - 1].Clone());
            codes.Insert(index + 1, codes[lookup - 2].Clone());
            DoorShadow.StaticShadowsPatched = true;
            return codes;
        }

        private static int FindShadowHeightCheck(List<CodeInstruction> codes)
        {
            var thingDef = AccessTools.Field(typeof(Thing), nameof(Thing.def));
            var shadowHeight = AccessTools.Field(typeof(ThingDef), nameof(ThingDef.staticSunShadowHeight));
            int match = -1;

            // Vanilla checks height > 0 and immediately reads the same edifice's
            // height again. Leave comparisons against neighboring edifices alone.
            for (int i = 1; i + 6 < codes.Count; i++)
            {
                if (!codes[i].LoadsField(thingDef) || !codes[i + 1].LoadsField(shadowHeight)
                    || codes[i + 2].opcode != OpCodes.Ldc_R4 || codes[i + 2].operand is not 0f
                    || (codes[i + 3].opcode != OpCodes.Ble_Un && codes[i + 3].opcode != OpCodes.Ble_Un_S)
                    || !codes[i - 1].IsLdloc() || !codes[i + 4].IsLdloc()
                    || codes[i - 1].LocalIndex() != codes[i + 4].LocalIndex()
                    || !codes[i + 5].LoadsField(thingDef) || !codes[i + 6].LoadsField(shadowHeight))
                {
                    continue;
                }

                if (match >= 0)
                    return -1;

                match = i;
            }
            return match;
        }

        // Vanilla clears and finalizes only its own submesh. Clear our stencil
        // even if the last rock in this section has been mined.
        public static void Prefix(SectionLayer __instance, out ulong __state)
        {
            var state = layers.GetOrCreateValue(__instance);
            __instance.relevantChangeTypes &= ~state.addedFlags;
            __state = __instance.relevantChangeTypes;
            GetStencilMesh(__instance)?.Clear(MeshParts.All);
        }

        public static void Postfix(SectionLayer __instance, ulong __state)
        {
            layers.GetOrCreateValue(__instance).addedFlags = __instance.relevantChangeTypes & ~__state;
            var mesh = GetStencilMesh(__instance);
            if (mesh != null && mesh.verts.Count > 0)
                mesh.FinalizeMesh(MeshParts.Verts | MeshParts.Tris);
        }

        private static LayerSubMesh GetStencilMesh(SectionLayer layer)
        {
            if (rockShadowStencil != null)
            {
                foreach (var mesh in layer.subMeshes)
                {
                    if (mesh.material == rockShadowStencil)
                        return mesh;
                }
            }
            return null;
        }

        private static float PrintShadowOrGetHeight(Thing thing, SectionLayer layer, int x, int z)
        {
            var def = thing.def;
            float height = def.staticSunShadowHeight;
            if (height <= 0f)
                return height;

            var system = ShadowRenderer.SystemFor(thing, ShadowSystem.SunLayer);
            if (system == ShadowSystem.None)
                return height;

            var map = thing.Map;
            var root = thing.Position;
            layer.relevantChangeTypes |= MapMeshFlagDefOf.FogOfWar;
            if (map == null || root.Fogged(map))
                return height;

            var sample = ShadowProfiling.Building;
            long start = sample == null ? 0 : Stopwatch.GetTimestamp();
            var cell = new IntVec3(x, 0, z);
            float result = PrintCell(thing, layer, cell, map, height, system == ShadowSystem.Rocks,
                thing as Building_Door, out bool moving);
            // Each occupied cell can need a stencil, but only the root prints
            // an outline. Sliding panels are counted during frame sampling.
            sample?.RecordBuild(system, start, result == 0f && cell == root && !moving);
            return result;
        }

        private static float PrintCell(Thing thing, SectionLayer layer, IntVec3 cell, Map map, float height,
            bool rock, Building_Door door, out bool moving)
        {
            // Doors draw their moving panels in real time. Only remove the
            // stationary box when the replacement can draw the current art.
            moving = door != null && DoorShadow.CanDraw(door);
            ShadowOutline rockOutline = null;
            StructureShadow shadow = default;
            if (rock)
            {
                if (thing.Graphic is not Graphic_Linked linked)
                    return height;
                rockOutline = ShadowAtlas.GetOutline(thing, linked);
                if (rockOutline == null)
                    return height;
            }
            else if (!moving && !StructureShadow.TryGet(thing, thing.Graphic, thing.Rotation, 0f, out shadow))
                return height;

            // Let the sun reach exposed terrain through the sprite's cutouts.
            layer.relevantChangeTypes |= MapMeshFlagDefOf.Terrain;
            if (!cell.GetTerrain(map).dontRender)
            {
                rockShadowStencil ??= ShadowDefOf.RG_RockShadowStencil?.Material;
                if (rockShadowStencil == null)
                    return height;

                Printer_Plane.PrintPlane(layer, cell.ToVector3ShiftedWithAltitude(AltitudeLayer.Shadows),
                    Vector2.one, rockShadowStencil, topVerticesAltitudeBias: 0f);
            }

            if (rockOutline != null)
                rockOutline.Print(layer.GetSubMesh(MatBases.SunShadow), cell, height);
            else if (!moving && cell == thing.Position)
                shadow.Print(layer.GetSubMesh(MatBases.SunShadow), thing, height, false);
            return 0f;
        }
    }
}
