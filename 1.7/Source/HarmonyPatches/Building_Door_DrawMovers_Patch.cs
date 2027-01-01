using HarmonyLib;
using RimWorld;
using System.Collections.Generic;
using System.Reflection.Emit;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    [HarmonyPatch(typeof(Building_Door), "DrawMovers")]
    internal static class Building_Door_DrawMovers_Patch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var draw = AccessTools.Method(typeof(Graphics), nameof(Graphics.DrawMesh),
                [typeof(Mesh), typeof(Matrix4x4), typeof(Material), typeof(int)]);
            CodeInstruction previous = null, mesh = null, position = null;
            var patched = false;
            foreach (var instruction in instructions)
            {
                yield return instruction;
                if (instruction.IsLdloc() && previous.IsLdloc())
                {
                    (mesh, position) = (previous, instruction);
                }
                if (patched is false && instruction.IsLdarg(6) && previous.Calls(draw))
                {
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    yield return mesh.Clone();
                    yield return position.Clone();
                    yield return new CodeInstruction(OpCodes.Ldarg_3);
                    yield return new CodeInstruction(OpCodes.Ldarg_S, (byte)5);
                    yield return CodeInstruction.Call(typeof(Building_Door_DrawMovers_Patch), nameof(ReplaceShadow));
                    patched = true;
                }
                previous = instruction;
            }
            if (patched is false)
            {
                Log.Error("[ReGrowth] Door panel shadow not found in Building_Door.DrawMovers");
            }
        }

        private static Graphic_Shadow ReplaceShadow(Graphic_Shadow vanillaShadow, Building_Door door, Mesh mesh,
            Vector3 position, Graphic graphic, Vector3 scale)
        {
            if (!ShadowEligibility.DoorVisible(door))
            {
                return vanillaShadow;
            }

            var height = door.def.staticSunShadowHeight;
            var fade = height <= 0f;
            if (fade)
            {
                var cell = position.ToIntVec3();
                if (vanillaShadow is null || door.def.graphicData.shadowData is not { } data
                    || cell.InBounds(door.Map) && cell.Roofed(door.Map))
                {
                    return vanillaShadow;
                }
                height = data.volume.y;
            }
            else if (!DoorShadow.CanDraw(door))
            {
                return vanillaShadow;
            }

            var outline = ShadowAtlas.ForMaterial(graphic.MatAt(door.Rotation, door));
            if (outline is null)
            {
                return vanillaShadow;
            }

            position.y = AltitudeLayer.Shadows.AltitudeFor();
            var size = new Vector3(door.def.size.x * scale.x, scale.y, door.def.size.z * scale.z);
            Graphics.DrawMesh(outline.GetMesh(height, fade, mesh == MeshPool.plane10Flip),
                Matrix4x4.TRS(position, door.Rotation.AsQuat, size), fade ? MatBases.SunShadowFade : MatBases.SunShadow, 0);
            return null;
        }
    }
}
