using HarmonyLib;
using RimWorld;
using System.Collections.Generic;
using System.Reflection.Emit;
using Verse;

namespace ReGrowthCore
{
    // SectionLayer_SunShadows is internal in RimWorld 1.7.
    [HarmonyPatch("Verse.SectionLayer_SunShadows", nameof(SectionLayer.Regenerate), MethodType.Normal)]
    internal static class SectionLayer_SunShadows_Regenerate_Patch
    {
        private static List<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            DoorShadow.StaticShadowsPatched = false;
            var codes = new List<CodeInstruction>(instructions);
            int index = FindShadowHeightCheck(codes);
            // Read the same cell coordinates as the edifice lookup. Multi-cell
            // structures must contribute their outline only at the root cell.
            var cellIndex = AccessTools.Method(typeof(CellIndices), nameof(CellIndices.CellToIndex),
                [typeof(int), typeof(int)]);
            int lookup = index < 0 ? -1 : codes.FindLastIndex(index, c => c.Calls(cellIndex));
            if (lookup < 2 || !codes[lookup - 2].IsLdloc() || !codes[lookup - 1].IsLdloc())
            {
                Log.Warning("[ReGrowth] Could not identify the static shadow height check. Keeping vanilla sun shadows.");
                return codes;
            }

            // The edifice is already on the stack. Pass it and this layer to the
            // replacement, preserving labels and the original branch for zero height.
            codes[index].opcode = OpCodes.Ldarg_0;
            codes[index].operand = null;
            codes[index + 1].opcode = OpCodes.Call;
            codes[index + 1].operand = AccessTools.Method(typeof(SectionShadow), nameof(SectionShadow.PrintShadowOrGetHeight));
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

        private static void Prefix(SectionLayer __instance) => SectionShadow.Begin(__instance);

        private static void Postfix(SectionLayer __instance) => SectionShadow.Finish(__instance);
    }
}
