using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    [HarmonyPatch]
    internal static class DoorGraphic_Draw_Patch
    {
        private static List<MethodBase> targets;

        private static bool Prepare()
        {
            targets ??= PatchTargets.Find(
                (typeof(Building_SupportedDoor), "DrawAt"),
                (typeof(Building_VacBarrier), "DrawAt"),
                (typeof(CompLabyrinthDoor), nameof(CompLabyrinthDoor.DrawJammed)));
            return targets.Count > 0;
        }

        private static IEnumerable<MethodBase> TargetMethods() => targets;

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
        {
            var draw = AccessTools.Method(typeof(Graphic), nameof(Graphic.Draw));
            var arguments = new Type[] { typeof(Graphic), typeof(Vector3), typeof(Rot4), typeof(Thing), typeof(float) }
                .Select(generator.DeclareLocal).ToList();
            var store = Enumerable.Reverse(arguments).Select(local => new CodeInstruction(OpCodes.Stloc, local));
            var load = arguments.Select(local => new CodeInstruction(OpCodes.Ldloc, local));
            var patched = false;
            foreach (var instruction in instructions)
            {
                var draws = instruction.Calls(draw);
                if (draws)
                {
                    foreach (var code in store.Concat(load))
                    {
                        yield return code;
                    }
                }
                yield return instruction;
                if (draws)
                {
                    foreach (var code in load)
                    {
                        yield return code;
                    }
                    yield return CodeInstruction.Call(typeof(DoorGraphic_Draw_Patch), nameof(DrawShadow));
                    patched = true;
                }
            }
            if (patched is false)
            {
                Log.Error("[ReGrowth] Graphic.Draw not found in a door's draw method");
            }
        }

        private static void DrawShadow(Graphic graphic, Vector3 position, Rot4 facing, Thing thing, float angle)
        {
            if (thing is Building_Door door && door.def.staticSunShadowHeight > 0f
                && ShadowEligibility.DoorVisible(door) && !DoorShadow.IsBarrierField(door, graphic) && DoorShadow.CanDraw(door)
                && StructureShadow.TryGet(door, graphic, facing, angle, out var shadow))
            {
                shadow.DrawPart(position, door.def.staticSunShadowHeight);
            }
        }
    }
}
