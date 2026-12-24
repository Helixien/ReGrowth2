using HarmonyLib;
using RimWorld;
using System.Collections.Generic;
using System.Reflection.Emit;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    [HarmonyPatch(typeof(Thing), "DrawAt")]
    internal static class Thing_DrawAt_Patch
    {
        [System.ThreadStatic]
        internal static Plant ReplacedPlant;

        private static List<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var codes = new List<CodeInstruction>(instructions);
            var draw = AccessTools.Method(typeof(Graphic), nameof(Graphic.Draw),
                [typeof(Vector3), typeof(Rot4), typeof(Thing), typeof(float)]);
            int index = codes.FindIndex(code => code.Calls(draw));
            if (index < 0 || index != codes.FindLastIndex(code => code.Calls(draw)))
            {
                Log.Warning("[ReGrowth] Could not identify the sprite in Thing.DrawAt. Skipping real-time plant shadows.");
                return codes;
            }

            codes[index].opcode = OpCodes.Call;
            codes[index].operand = AccessTools.Method(typeof(Thing_DrawAt_Patch), nameof(DrawGraphic));
            return codes;
        }

        private static void DrawGraphic(Graphic graphic, Vector3 position, Rot4 facing, Thing thing, float angle)
        {
            if (thing is not Plant plant || angle != 0f || !ShadowEligibility.RealtimePlantVisible(plant)
                || !RealtimeTreeShadow.TryDraw(plant, graphic, position, facing))
            {
                graphic.Draw(position, facing, thing, angle);
                return;
            }

            // Keep the original sprite, including any cursor transparency. A collection
            // and its selected child can both submit shadows during this one draw.
            var previous = ReplacedPlant;
            ReplacedPlant = plant;
            try
            {
                graphic.Draw(position, facing, thing, angle);
            }
            finally
            {
                ReplacedPlant = previous;
            }
        }
    }
}
