using HarmonyLib;
using RimWorld;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    [HarmonyPatch(typeof(Building_Door), "DrawMovers")]
    internal static class Building_Door_DrawMovers_Patch
    {
        private static List<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            DoorShadow.MoversPatched = false;
            var codes = new List<CodeInstruction>(instructions);
            var draw = AccessTools.Method(typeof(Graphics), nameof(Graphics.DrawMesh),
                [typeof(Mesh), typeof(Matrix4x4), typeof(Material), typeof(int)]);
            int index = codes.FindIndex(c => c.Calls(draw));
            if (index < 0 || index + 1 >= codes.Count || !codes[index + 1].IsLdarg(6)
                || index != codes.FindLastIndex(c => c.Calls(draw)))
            {
                Log.Warning("[ReGrowth] Could not identify the door panels. Using stationary door shadows.");
                return codes;
            }

            // The original null check still decides whether to draw a fallback
            // fading shadow for this panel (e.g. a fence gate).
            codes[index].opcode = OpCodes.Ldarg_0;
            codes[index].operand = null;
            codes.Insert(index + 2, CodeInstruction.Call(typeof(Building_Door_DrawMovers_Patch), nameof(DrawPanel)));
            DoorShadow.MoversPatched = true;
            return codes;
        }

        private static Graphic_Shadow DrawPanel(Mesh mesh, Matrix4x4 transform, Material material, int layer,
            Building_Door door, Graphic_Shadow fallback)
        {
            Graphics.DrawMesh(mesh, transform, material, layer);
            if (!ShadowEligibility.DoorVisible(door))
                return fallback;

            float height = door.def.staticSunShadowHeight;
            bool fade = height <= 0f;
            if (fade)
            {
                if (fallback == null || door.def.graphicData?.shadowData is not { } data || data.volume.y <= 0f)
                    return fallback;
                var cell = new Vector3(transform.m03, 0f, transform.m23).ToIntVec3();
                if (cell.InBounds(door.Map) && cell.Roofed(door.Map))
                    return fallback;
                height = data.volume.y;
            }
            else if (!DoorShadow.CanDraw(door))
                return fallback;

            var outline = ShadowAtlas.ForMaterial(material);
            if (outline == null)
                return fallback;

            transform.m13 = AltitudeLayer.Shadows.AltitudeFor();
            var shadow = outline.GetMesh(height, fade, mesh == MeshPool.plane10Flip);
            Graphics.DrawMesh(shadow, transform, fade ? MatBases.SunShadowFade : MatBases.SunShadow, layer);
            ShadowProfiler.Drawing?.RecordDraw(ShadowSystem.Doors);
            return null;
        }
    }

    // Fixed supports, jammed panels and vacuum barriers use Graphic.Draw
    // instead of the sliding panel loop. Reuse the game's actual graphic.
    [HarmonyPatch]
    internal static class DoorGraphic_Draw_Patch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(Building_SupportedDoor), "DrawAt");
            yield return AccessTools.Method(typeof(Building_VacBarrier), "DrawAt");
            yield return AccessTools.Method(typeof(CompLabyrinthDoor), "DrawJammed");
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var draw = AccessTools.Method(typeof(Graphic), nameof(Graphic.Draw),
                [typeof(Vector3), typeof(Rot4), typeof(Thing), typeof(float)]);
            foreach (var code in instructions)
            {
                if (code.Calls(draw))
                {
                    code.opcode = OpCodes.Call;
                    code.operand = AccessTools.Method(typeof(DoorGraphic_Draw_Patch), nameof(DrawPart));
                }
                yield return code;
            }
        }

        private static void DrawPart(Graphic graphic, Vector3 position, Rot4 facing, Thing thing, float angle)
        {
            graphic.Draw(position, facing, thing, angle);
            if (thing is Building_Door door && door.def.staticSunShadowHeight > 0f
                && ShadowEligibility.DoorVisible(door) && !DoorShadow.IsBarrierField(door, graphic) && DoorShadow.CanDraw(door)
                && StructureShadow.TryGet(door, graphic, facing, angle, out var shadow))
            {
                shadow.Draw(position, door.def.staticSunShadowHeight, false, true);
                ShadowProfiler.Drawing?.RecordDraw(ShadowSystem.Doors);
            }
        }
    }
}
