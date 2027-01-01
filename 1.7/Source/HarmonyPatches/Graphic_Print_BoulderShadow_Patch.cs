using HarmonyLib;
using System.Collections.Generic;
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
            var plane = AccessTools.Method(typeof(Printer_Plane), nameof(Printer_Plane.PrintPlane));
            LocalBuilder material = null;
            var patched = false;
            foreach (var instruction in instructions)
            {
                yield return instruction;
                if (instruction.operand is LocalBuilder local && local.LocalType == typeof(Material))
                {
                    material = local;
                }
                if (patched is false && instruction.Calls(plane))
                {
                    yield return new CodeInstruction(OpCodes.Ldarg_1);
                    yield return new CodeInstruction(OpCodes.Ldarg_2);
                    yield return new CodeInstruction(OpCodes.Ldloc, material);
                    yield return CodeInstruction.Call(typeof(Graphic_Print_BoulderShadow_Patch), nameof(PrintShadow));
                    patched = true;
                }
            }
            if (patched is false)
            {
                Log.Error("[ReGrowth] Sprite not found in Graphic.Print");
            }
        }

        private static void PrintShadow(SectionLayer layer, Thing thing, Material material)
        {
            if (ShadowEligibility.IsBoulder(thing))
            {
                BoulderShadow.Print(layer, material, thing.def.fillPercent);
            }
        }
    }
}
