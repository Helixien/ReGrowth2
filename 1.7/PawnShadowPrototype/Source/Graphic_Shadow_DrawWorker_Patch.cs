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
            // Replace only the draw call after the game's posture, roof, biome and visibility checks.
            var codes = new List<CodeInstruction>(instructions);
            var draw = AccessTools.Method(typeof(Graphics), nameof(Graphics.DrawMesh),
                [typeof(Mesh), typeof(Vector3), typeof(Quaternion), typeof(Material), typeof(int)]);
            int index = codes.FindIndex(code => code.Calls(draw));
            if (index < 0 || index != codes.FindLastIndex(code => code.Calls(draw)))
            {
                Log.Warning("[ReGrowth] Could not identify the shadow draw call. Keeping vanilla pawn shadows.");
                return codes;
            }

            codes[index].opcode = OpCodes.Ldarg_S;
            codes[index].operand = (byte)4; // Thing passed to Graphic_Shadow.DrawWorker
            codes.Insert(index + 1, new CodeInstruction(OpCodes.Ldarg_0));
            codes.Insert(index + 2, CodeInstruction.LoadField(typeof(Graphic_Shadow), "shadowInfo"));
            codes.Insert(index + 3, CodeInstruction.Call(typeof(Graphic_Shadow_DrawWorker_Patch), nameof(DrawShadow)));
            return codes;
        }

        private static void DrawShadow(Mesh mesh, Vector3 position, Quaternion rotation, Material material,
            int layer, Thing thing, ShadowData data)
        {
            // PawnRenderer also draws independent shadows supplied by graphics. Leave those alone.
            if (thing is Pawn pawn && pawn.RaceProps.Humanlike && data == pawn.RaceProps.specialShadowData
                && pawn.story?.bodyType is { } type && PawnShadow.Get(type, data) is { } shadow)
            {
                mesh = shadow.Mesh;
                position.x += shadow.Foot.x - data.offset.x;
                position.z += shadow.Foot.y - data.offset.z;
                rotation = PawnShadow.CastRotation();
            }
            Graphics.DrawMesh(mesh, position, rotation, material, layer);
        }
    }
}
