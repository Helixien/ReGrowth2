using HarmonyLib;
using RimWorld;
using System.Collections.Generic;
using System.Reflection.Emit;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    [HarmonyPatch(typeof(Graphic_Shadow), nameof(Graphic_Shadow.DrawWorker))]
    internal static class Graphic_Shadow_DrawWorker_Patch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var drawShadows = AccessTools.Field(typeof(DebugViewSettings), nameof(DebugViewSettings.drawShadows));
            CodeInstruction previous = null;
            var patched = false;
            foreach (var instruction in instructions)
            {
                yield return instruction;
                if (patched is false && instruction.Branches(out var skip) && previous.LoadsField(drawShadows))
                {
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    yield return CodeInstruction.LoadField(typeof(Graphic_Shadow), "shadowInfo");
                    yield return new CodeInstruction(OpCodes.Ldarg_1);
                    yield return new CodeInstruction(OpCodes.Ldarg_2);
                    yield return new CodeInstruction(OpCodes.Ldarg_S, (byte)4);
                    yield return new CodeInstruction(OpCodes.Ldarg_S, (byte)5);
                    yield return CodeInstruction.Call(typeof(Graphic_Shadow_DrawWorker_Patch), nameof(TryDrawShadow));
                    yield return new CodeInstruction(OpCodes.Brtrue, skip);
                    patched = true;
                }
                previous = instruction;
            }
            if (patched is false)
            {
                Log.Error("[ReGrowth] Shadow visibility check not found in Graphic_Shadow.DrawWorker");
            }
        }

        private static bool TryDrawShadow(Graphic_Shadow graphic, ShadowData data, Vector3 loc, Rot4 rot,
            Thing thing, float extraRotation)
        {
            switch (thing)
            {
                case Plant:
                    return thing == Thing_DrawAt_Patch.ReplacedPlant;
                case Building:
                    return ShadowRenderer.TryReplaceStructure(thing, graphic, data, rot, extraRotation, null, loc);
                case Pawn pawn when ShadowRenderer.Enabled(ShadowSystem.Pawns) && pawn.RaceProps.Humanlike
                    && data == pawn.RaceProps.specialShadowData:
                    if (PawnShadow.Get(pawn, data.volume.y) is not { } shadow)
                    {
                        return false;
                    }
                    var position = new Vector3(loc.x + shadow.Foot.x, AltitudeLayer.Shadows.AltitudeFor(), loc.z + shadow.Foot.y);
                    Graphics.DrawMesh(shadow.Mesh, position, PawnShadow.CastRotation(), MatBases.SunShadowFade, 0);
                    return true;
                default:
                    return false;
            }
        }
    }
}
