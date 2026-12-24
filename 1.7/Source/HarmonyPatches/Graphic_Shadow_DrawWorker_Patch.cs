using HarmonyLib;
using System.Collections.Generic;
using System.Reflection.Emit;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    [HarmonyPatch(typeof(Graphic_Shadow), nameof(Graphic_Shadow.DrawWorker))]
    public static class Graphic_Shadow_DrawWorker_Patch
    {
        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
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
            return codes;
        }

        private static void DrawShadow(Mesh mesh, Vector3 position, Quaternion rotation, Material material,
            int layer, Thing thing, Graphic_Shadow current, ShadowData data, Vector3 origin, Rot4 facing, float angle)
        {
            if (thing is Building && ShadowRenderer.TryReplaceStructure(thing, current, data, facing, angle, null, origin))
                return;

            // PawnRenderer also draws independent shadows supplied by graphics. Leave those alone.
            if (thing is Pawn pawn && ShadowRenderer.SystemFor(pawn, ShadowSystem.Pawns) != ShadowSystem.None
                && pawn.RaceProps.Humanlike && data == pawn.RaceProps.specialShadowData
                && pawn.story?.bodyType is { } type && PawnShadow.Get(type, data) is { } shadow)
            {
                ShadowProfiling.Drawing?.RecordDraw(ShadowSystem.Pawns);
                mesh = shadow.Mesh;
                position.x += shadow.Foot.x - data.offset.x;
                position.z += shadow.Foot.y - data.offset.z;
                rotation = PawnShadow.CastRotation();
            }
            Graphics.DrawMesh(mesh, position, rotation, material, layer);
        }
    }
}
