using HarmonyLib;
using RimWorld;
using System.Collections.Generic;
using System.Reflection.Emit;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    // SectionLayer_SunShadows is internal in RimWorld 1.7.
    [HarmonyPatch("Verse.SectionLayer_SunShadows", nameof(SectionLayer.Regenerate), MethodType.Normal)]
    public static class SectionLayer_SunShadows_Regenerate_Patch
    {
        private static Material rockShadowStencil;

        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var codes = new List<CodeInstruction>(instructions);
            int index = FindShadowHeightCheck(codes);
            if (index < 0)
            {
                Log.Warning("[ReGrowth] Could not identify the rock shadow height check. Keeping vanilla sun shadows.");
                return codes;
            }

            // The edifice is already on the stack. Pass it and this layer to the
            // replacement, preserving labels and the original branch for zero height.
            codes[index].opcode = OpCodes.Ldarg_0;
            codes[index].operand = null;
            codes[index + 1].opcode = OpCodes.Call;
            codes[index + 1].operand = AccessTools.Method(typeof(SectionLayer_SunShadows_Regenerate_Patch), nameof(PrintRockShadowOrGetHeight));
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

        // Vanilla manages only SunShadow. Clear both extra meshes even if the
        // last rock in this section has been mined.
        public static void Prefix(SectionLayer __instance)
        {
            FindMesh(__instance, rockShadowStencil)?.Clear(MeshParts.All);
            FindMesh(__instance, MatBases.SunShadowFade)?.Clear(MeshParts.All);
        }

        public static void Postfix(SectionLayer __instance)
        {
            var stencil = FindMesh(__instance, rockShadowStencil);
            if (stencil != null && stencil.verts.Count > 0)
                stencil.FinalizeMesh(MeshParts.Verts | MeshParts.Tris);

            var fade = FindMesh(__instance, MatBases.SunShadowFade);
            if (fade != null && fade.verts.Count > 0)
                fade.FinalizeMesh(MeshParts.Verts | MeshParts.Tris | MeshParts.Colors);
        }

        private static LayerSubMesh FindMesh(SectionLayer layer, Material material)
        {
            if (material != null)
            {
                foreach (var mesh in layer.subMeshes)
                {
                    if (mesh.material == material)
                        return mesh;
                }
            }
            return null;
        }

        private static float PrintRockShadowOrGetHeight(Thing thing, SectionLayer layer)
        {
            var def = thing.def;
            float height = def.staticSunShadowHeight;
            if (height <= 0f || def.building?.isNaturalRock != true || def.size.x != 1 || def.size.z != 1)
                return height;

            // A fogged rock needs another pass when it becomes visible.
            layer.relevantChangeTypes |= MapMeshFlagDefOf.FogOfWar;
            var cell = thing.Position;
            var map = thing.Map;
            if (map == null || cell.Fogged(map) || thing.Graphic is not Graphic_Linked graphic)
                return height;

            var outline = RockShadowAtlas.GetOutline(thing, graphic);
            if (outline == null)
                return height;

            // A solid interior tile has no exposed sides to fade.
            byte coveredSides = RockShadowOutline.GetCoveredSides(cell, map, height);
            if (outline == RockShadowOutline.FullCell && coveredSides == RockShadowOutline.AllSides)
                return height;

            // Let the sun reach exposed terrain through the sprite's cutouts.
            layer.relevantChangeTypes |= MapMeshFlagDefOf.Terrain;
            if (outline != RockShadowOutline.FullCell && !cell.GetTerrain(map).dontRender)
            {
                rockShadowStencil ??= RockShadowDefOf.RG_RockShadowStencil?.Material;
                if (rockShadowStencil == null)
                    return height;

                Printer_Plane.PrintPlane(layer, cell.ToVector3ShiftedWithAltitude(AltitudeLayer.Shadows),
                    Vector2.one, rockShadowStencil, topVerticesAltitudeBias: 0f);
            }

            var fade = MatBases.SunShadowFade;
            var fadeMesh = fade?.shader?.isSupported == true ? layer.GetSubMesh(fade) : null;
            outline.Print(layer.GetSubMesh(MatBases.SunShadow), fadeMesh, cell, height, coveredSides);
            return 0f;
        }
    }
}
