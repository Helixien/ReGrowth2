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
    public static class Plant_Print_Patch
    {
        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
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
            // overlay. Only the base sprite should cast a shadow.
            if (planes.Count != 2 || shadowIndex <= codes.IndexOf(planes[1])
                || shadowIndex != codes.FindLastIndex(code => code.Calls(shadow)))
            {
                Log.Warning("[ReGrowth] Could not identify the tree and shadow calls in Plant.Print. Keeping vanilla shadows.");
                return codes;
            }

            // Keep the result local to this Plant.Print call, including multi-sprite trees.
            var printed = generator.DeclareLocal(typeof(bool));
            var source = generator.DeclareLocal(typeof(Material));
            int planeIndex = codes.IndexOf(planes[0]);
            codes[shadowIndex].opcode = OpCodes.Ldloc;
            codes[shadowIndex].operand = printed;
            codes.Insert(shadowIndex + 1, new CodeInstruction(OpCodes.Ldarg_0));
            codes.Insert(shadowIndex + 2, CodeInstruction.Call(typeof(Plant_Print_Patch), nameof(PrintFallbackShadow)));

            // Both layers protect the tree at their own depth. Only the base casts.
            for (int i = planes.Count - 1; i >= 0; i--)
            {
                int index = codes.IndexOf(planes[i]);
                codes[index].opcode = OpCodes.Ldarg_0;
                codes[index].operand = null;
                codes.Insert(index + 1, new CodeInstruction(OpCodes.Ldloca, printed));
                codes.Insert(index + 2, new CodeInstruction(OpCodes.Ldloc, source));
                codes.Insert(index + 3, new CodeInstruction(i == 0 ? OpCodes.Ldc_I4_1 : OpCodes.Ldc_I4_0));
                codes.Insert(index + 4, CodeInstruction.Call(typeof(Plant_Print_Patch), nameof(PrintPlant)));
            }

            // Hold on to the chosen variant before the game replaces it with a
            // shared atlas. Only the base sprite determines the trunk position.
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
            Plant plant, ref bool printed, Material source, bool baseSprite)
        {
            Printer_Plane.PrintPlane(layer, center, size, material, rotation, flip, uvs, colors, altitudeBias, windSeed);
            if (!TreeShadowProfiler.UsePrototype || !plant.def.plant.IsTree || !DebugViewSettings.drawShadows)
                return;

            bool maskOnly = !baseSprite || rotation != 0f;
            var sample = TreeShadowProfiler.Recording;
            long start = sample == null ? 0 : Stopwatch.GetTimestamp();
            bool cast = TreeShadow.TryPrint(layer, plant, size, material, source, maskOnly);
            sample?.RecordShadow(start, cast, maskOnly);
            printed |= cast;
        }

        private static void PrintFallbackShadow(SectionLayer layer, Vector3 center, Vector3 volume, Rot4 rotation,
            bool printed, Plant plant)
        {
            if (printed)
                return;

            var sample = TreeShadowProfiler.Recording;
            bool measure = sample != null && plant.def.plant.IsTree && DebugViewSettings.drawShadows;
            long start = measure ? Stopwatch.GetTimestamp() : 0;
            Printer_Shadow.PrintShadow(layer, center, volume, rotation);
            if (measure)
                sample.RecordShadow(start, true);
        }
    }
}
