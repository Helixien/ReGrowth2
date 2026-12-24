using HarmonyLib;
using System.Collections.Generic;
using System.Reflection.Emit;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    [HarmonyPatch(typeof(Graphic_Shadow), nameof(Graphic_Shadow.DrawWorker))]
    internal static class Graphic_Shadow_DrawWorker_Patch
    {
        internal static bool Installed { get; private set; }

        private static List<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            Installed = false;
            // Replace only the draw call after the game's roof, biome and visibility checks.
            var codes = new List<CodeInstruction>(instructions);
            var draw = AccessTools.Method(typeof(Graphics), nameof(Graphics.DrawMesh),
                [typeof(Mesh), typeof(Vector3), typeof(Quaternion), typeof(Material), typeof(int)]);
            int index = codes.FindIndex(code => code.Calls(draw));
            if (index < 0 || index != codes.FindLastIndex(code => code.Calls(draw)))
            {
                Log.Warning("[ReGrowth] Could not identify the shadow draw call. Keeping vanilla shadows.");
                return codes;
            }

            // The original arguments stay on the stack, so ineligible or
            // unreadable sprites use precisely the original DrawMesh call.
            codes[index].opcode = OpCodes.Ldarg_S;
            codes[index].operand = (byte)4;
            codes.InsertRange(index + 1, [
                new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(OpCodes.Ldarg_0),
                CodeInstruction.LoadField(typeof(Graphic_Shadow), "shadowInfo"),
                new CodeInstruction(OpCodes.Ldarg_1),
                new CodeInstruction(OpCodes.Ldarg_2),
                new CodeInstruction(OpCodes.Ldarg_S, (byte)5),
                CodeInstruction.Call(typeof(Graphic_Shadow_DrawWorker_Patch), nameof(DrawShadow))
            ]);
            Installed = true;
            return codes;
        }

        private static void DrawShadow(Mesh mesh, Vector3 position, Quaternion rotation, Material material,
            int layer, Thing thing, Graphic_Shadow current, ShadowData data, Vector3 origin, Rot4 facing, float angle)
        {
            if (thing is RimWorld.Plant && thing == Thing_DrawAt_Patch.ReplacedPlant)
                return;

            if (thing is Building && ShadowRenderer.TryReplaceStructure(thing, current, data, facing, angle, null, origin))
                return;

            if (thing is Pawn pawn && ShadowEligibility.PawnBody(pawn, data) is { } type
                && PawnShadow.Get(type, data) is { } shadow)
            {
                ShadowProfiler.Drawing?.RecordDraw(ShadowSystem.Pawns);
                mesh = shadow.Mesh;
                position.x = origin.x + shadow.Foot.x;
                position.z = origin.z + shadow.Foot.y;
                rotation = PawnShadow.CastRotation();
            }
            Graphics.DrawMesh(mesh, position, rotation, material, layer);
        }
    }
}
