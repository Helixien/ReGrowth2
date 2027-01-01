using HarmonyLib;
using System.Collections.Generic;
using System.Reflection.Emit;
using Verse;

namespace ReGrowthCore
{
    [HarmonyPatch("Verse.SectionLayer_SunShadows", nameof(SectionLayer.Regenerate), MethodType.Normal)]
    internal static class SectionLayer_SunShadows_Regenerate_Patch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var height = AccessTools.Field(typeof(ThingDef), nameof(ThingDef.staticSunShadowHeight));
            CodeInstruction previous = null, x = null, z = null, building = null;
            var patched = false;
            foreach (var instruction in instructions)
            {
                if (patched is false && instruction.LoadsConstant(0d) && previous.LoadsField(height))
                {
                    yield return building.Clone();
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    yield return x.Clone();
                    yield return z.Clone();
                    yield return CodeInstruction.Call(typeof(SectionShadow), nameof(SectionShadow.PrintShadowOrGetHeight));
                    patched = true;
                }
                yield return instruction;
                if (instruction.IsLdloc())
                {
                    if (previous.IsLdloc())
                    {
                        (x, z) = (previous, instruction);
                    }
                    building = instruction;
                }
                previous = instruction;
            }
            if (patched is false)
            {
                Log.Error("[ReGrowth] Shadow height check not found in SectionLayer_SunShadows.Regenerate");
            }
        }

        private static void Prefix(SectionLayer __instance) => SectionShadow.Begin(__instance);

        private static void Postfix(SectionLayer __instance) => SectionShadow.Finish(__instance);
    }

    [HarmonyPatch("Verse.SectionLayer_SunShadows", nameof(SectionLayer.Regenerate), MethodType.Normal)]
    internal static class SectionLayer_SunShadows_Door_Patch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            // Only replace the neighbor comparisons that decide whether to skip an edge.
            var neighborHeight = AccessTools.Method(typeof(SectionShadow), nameof(SectionShadow.NeighborHeight));
            return new CodeMatcher(instructions)
                .MatchStartForward(
                    CodeMatch.LoadsField(AccessTools.Field(typeof(Thing), nameof(Thing.def))),
                    CodeMatch.LoadsField(AccessTools.Field(typeof(ThingDef), nameof(ThingDef.staticSunShadowHeight))),
                    CodeMatch.IsLdloc(),
                    new CodeMatch(i => i.opcode == OpCodes.Bge_Un || i.opcode == OpCodes.Bge_Un_S))
                .Repeat(match => match.SetAndAdvance(OpCodes.Ldarg_0, null).SetAndAdvance(OpCodes.Call, neighborHeight),
                    _ => Log.Error("[ReGrowth] Neighbor shadow height checks not found in SectionLayer_SunShadows.Regenerate"))
                .InstructionEnumeration();
        }
    }
}
