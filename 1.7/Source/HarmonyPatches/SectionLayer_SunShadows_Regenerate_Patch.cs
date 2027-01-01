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

        private static void Prefix(SectionLayer __instance)
        {
            __instance.GetSubMesh(ShadowDefOf.RG_RockShadowStencil.Material).Clear(MeshParts.All);
        }

        private static void Postfix(SectionLayer __instance)
        {
            var stencil = __instance.GetSubMesh(ShadowDefOf.RG_RockShadowStencil.Material);
            if (stencil.verts.Count > 0)
            {
                stencil.FinalizeMesh(MeshParts.Verts | MeshParts.Tris);
            }
        }
    }
}
