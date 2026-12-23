using HarmonyLib;
using RimWorld;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection.Emit;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    [HarmonyPatch(typeof(Graphic), nameof(Graphic.Print))]
    internal static class Graphic_Print_BoulderShadow_Patch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var codes = new List<CodeInstruction>(instructions);
            var plane = AccessTools.Method(typeof(Printer_Plane), nameof(Printer_Plane.PrintPlane));
            int index = codes.FindIndex(code => code.Calls(plane));
            if (index < 0 || index != codes.FindLastIndex(code => code.Calls(plane)))
            {
                Log.Warning("[ReGrowth] Could not identify the sprite in Graphic.Print. Skipping boulder shadows.");
                return codes;
            }

            // Graphic_Random has already selected a variant. Keep the actual material
            // used by PrintPlane, including its atlas replacement and colour.
            codes[index].opcode = OpCodes.Ldarg_2;
            codes[index].operand = null;
            codes.Insert(index + 1, CodeInstruction.Call(typeof(Graphic_Print_BoulderShadow_Patch), nameof(PrintPlane)));
            return codes;
        }

        private static void PrintPlane(MapDrawLayer layer, Vector3 center, Vector2 size, Material material,
            float rotation, bool flip, Vector2[] uvs, Color32[] colors, float altitudeBias, float windSeed, Thing thing)
        {
            Printer_Plane.PrintPlane(layer, center, size, material, rotation, flip, uvs, colors, altitudeBias, windSeed);
            if (thing is not Mineable || !TreeShadowProfiler.UsePrototype || !DebugViewSettings.drawShadows)
                return;

            var def = thing.def;
            if (def.defName?.StartsWith("RG_BoulderRock", StringComparison.Ordinal) != true
                || def.staticSunShadowHeight > 0f || def.graphicData?.shadowData != null)
                return;

            var sample = TreeShadowProfiler.Recording;
            long start = sample == null ? 0 : Stopwatch.GetTimestamp();
            bool cast = BoulderShadow.TryPrint(layer, material, Mathf.Clamp01(def.fillPercent));
            sample?.RecordBoulder(start, cast);
        }
    }
}
