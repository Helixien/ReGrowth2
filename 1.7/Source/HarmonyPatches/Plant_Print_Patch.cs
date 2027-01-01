using HarmonyLib;
using RimWorld;
using System.Collections.Generic;
using System.Reflection.Emit;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    [HarmonyPatch(typeof(Plant), nameof(Plant.Print))]
    internal static class Plant_Print_Patch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
        {
            var atlas = AccessTools.Method(typeof(Graphic), nameof(Graphic.TryGetTextureAtlasReplacementInfo));
            var plane = AccessTools.Method(typeof(Printer_Plane), nameof(Printer_Plane.PrintPlane));
            var shadowData = AccessTools.Field(typeof(GraphicData), nameof(GraphicData.shadowData));
            var state = generator.DeclareLocal(typeof(TreeShadow));
            var source = generator.DeclareLocal(typeof(Material));
            CodeInstruction previous = null;
            LocalBuilder material = null;
            var sprites = 0;
            bool sourceSaved = false, patched = false;
            foreach (var instruction in instructions)
            {
                if (instruction.operand is LocalBuilder local && local.LocalType == typeof(Material))
                {
                    material = local;
                }
                if (sourceSaved is false && instruction.Calls(atlas))
                {
                    yield return new CodeInstruction(OpCodes.Ldloc, material);
                    yield return new CodeInstruction(OpCodes.Stloc, source);
                    sourceSaved = true;
                }
                yield return instruction;
                if (sprites < 2 && instruction.Calls(plane))
                {
                    yield return new CodeInstruction(OpCodes.Ldloca, state);
                    yield return new CodeInstruction(OpCodes.Ldarg_1);
                    yield return new CodeInstruction(OpCodes.Ldloc, material);
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    yield return new CodeInstruction(OpCodes.Ldloc, source);
                    yield return new CodeInstruction(sprites == 0 ? OpCodes.Ldc_I4_0 : OpCodes.Ldc_I4_1);
                    yield return CodeInstruction.Call(typeof(TreeShadow), nameof(TreeShadow.Print));
                    sprites++;
                }
                if (patched is false && instruction.Branches(out var skip) && previous.LoadsField(shadowData))
                {
                    yield return new CodeInstruction(OpCodes.Ldloca, state);
                    yield return new CodeInstruction(OpCodes.Call, AccessTools.PropertyGetter(typeof(TreeShadow), nameof(TreeShadow.SkipVanilla)));
                    yield return new CodeInstruction(OpCodes.Brtrue, skip);
                    patched = true;
                }
                previous = instruction;
            }
            if (sourceSaved is false || sprites < 2 || patched is false)
            {
                Log.Error("[ReGrowth] Atlas lookup, plant sprites or shadow check not found in Plant.Print");
            }
        }
    }
}
