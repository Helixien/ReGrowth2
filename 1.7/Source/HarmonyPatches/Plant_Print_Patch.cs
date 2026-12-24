using HarmonyLib;
using RimWorld;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection.Emit;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    [HarmonyPatch(typeof(Plant), nameof(Plant.Print))]
    internal static class Plant_Print_Patch
    {
        private static List<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
        {
            var codes = new List<CodeInstruction>(instructions);
            var atlas = AccessTools.Method(typeof(Graphic), nameof(Graphic.TryGetTextureAtlasReplacementInfo));
            var plane = AccessTools.Method(typeof(Printer_Plane), nameof(Printer_Plane.PrintPlane));
            var shadow = AccessTools.Method(typeof(Printer_Shadow), nameof(Printer_Shadow.PrintShadow),
                [typeof(SectionLayer), typeof(Vector3), typeof(Vector3), typeof(Rot4)]);
            var planes = codes.FindAll(code => code.Calls(plane));
            int atlasIndex = codes.FindIndex(code => code.Calls(atlas));
            int shadowIndex = codes.FindIndex(code => code.Calls(shadow));

            // Plant.Print draws the selected plant sprite, then an optional snow
            // overlay. Project both from the same trunk.
            if (planes.Count != 2 || shadowIndex <= codes.IndexOf(planes[1])
                || shadowIndex != codes.FindLastIndex(code => code.Calls(shadow)))
            {
                Log.Warning("[ReGrowth] Could not identify the tree and shadow calls in Plant.Print. Keeping vanilla shadows.");
                return codes;
            }

            // Keep the result local to this Plant.Print call, including multi-sprite trees.
            var state = generator.DeclareLocal(typeof(TreeShadow));
            var source = generator.DeclareLocal(typeof(Material));
            int planeIndex = codes.IndexOf(planes[0]);
            codes[shadowIndex].opcode = OpCodes.Ldloca;
            codes[shadowIndex].operand = state;
            codes.Insert(shadowIndex + 1, new CodeInstruction(OpCodes.Ldarg_0));
            codes.Insert(shadowIndex + 2, CodeInstruction.Call(typeof(Plant_Print_Patch), nameof(PrintFallbackShadow)));

            // The second layer contributes snow pixels to the same silhouette.
            for (int i = planes.Count - 1; i >= 0; i--)
            {
                int index = codes.IndexOf(planes[i]);
                codes[index].opcode = OpCodes.Ldarg_0;
                codes[index].operand = null;
                codes.Insert(index + 1, new CodeInstruction(OpCodes.Ldloca, state));
                codes.Insert(index + 2, new CodeInstruction(OpCodes.Ldloc, source));
                codes.Insert(index + 3, new CodeInstruction(i == 0 ? OpCodes.Ldc_I4_0 : OpCodes.Ldc_I4_1));
                codes.Insert(index + 4, CodeInstruction.Call(typeof(Plant_Print_Patch), nameof(PrintPlant)));
            }

            // Hold on to the chosen variant before the game replaces it with a
            // shared atlas. This includes the polluted variant on polluted cells.
            if (atlasIndex >= 0 && atlasIndex < planeIndex)
            {
                codes[atlasIndex].opcode = OpCodes.Ldloca;
                codes[atlasIndex].operand = source;
                codes.Insert(atlasIndex + 1, CodeInstruction.Call(typeof(Plant_Print_Patch), nameof(GetAtlasInfo)));
            }
            return codes;
        }

        private static bool GetAtlasInfo(Material original, TextureAtlasGroup group, bool flip, bool vertexColors,
            out Material replacement, out Vector2[] uvs, out Color32 color, out Material source)
        {
            source = original;
            return Graphic.TryGetTextureAtlasReplacementInfo(original, group, flip, vertexColors,
                out replacement, out uvs, out color);
        }

        private static void PrintPlant(MapDrawLayer layer, Vector3 center, Vector2 size, Material material,
            float rotation, bool flip, Vector2[] uvs, Color32[] colors, float altitudeBias, float windSeed,
            Plant plant, ref TreeShadow state, Material source, bool snow)
        {
            Printer_Plane.PrintPlane(layer, center, size, material, rotation, flip, uvs, colors, altitudeBias, windSeed);
            state.Print(layer, material, plant, size, source, snow, rotation);
        }

        private static void PrintFallbackShadow(SectionLayer layer, Vector3 center, Vector3 volume, Rot4 rotation,
            ref TreeShadow state, Plant plant)
        {
            if (state.SkipVanilla)
                return;

            var sample = ShadowProfiler.Building;
            bool measure = sample != null && DebugViewSettings.drawShadows
                && ShadowEligibility.IsShadowTree(plant.def, plant.def.GetModExtension<ShadowExtensionPlants>());
            long start = measure ? Stopwatch.GetTimestamp() : 0;
            Printer_Shadow.PrintShadow(layer, center, volume, rotation);
            if (measure)
                sample.RecordVanillaTree(start);
        }
    }
}
