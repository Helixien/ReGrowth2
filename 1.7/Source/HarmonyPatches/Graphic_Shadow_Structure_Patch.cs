using HarmonyLib;
using RimWorld;
using System.Collections.Generic;
using System.Reflection.Emit;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    // Intercept the existing shadow rather than adding one to every ruin. A
    // shadowless prop, attachment or deactivated variant must stay shadowless.
    [HarmonyPatch(typeof(Graphic_Shadow), nameof(Graphic_Shadow.Print))]
    internal static class Graphic_Shadow_Print_Structure_Patch
    {
        private static bool Prefix(Graphic_Shadow __instance, SectionLayer __0, Thing __1, float __2, ShadowData ___shadowInfo)
        {
            if (!DebugViewSettings.drawShadows || !Matches(__1, ___shadowInfo))
                return true;
            if (AlreadyDrawn(__1, __instance, ___shadowInfo))
                return false;
            if (!StructureShadow.TryGet(__1, __1.Graphic, __1.Rotation, __2, out var shadow))
                return true;

            shadow.Print(__0.GetSubMesh(MatBases.SunShadowFade), __1, ___shadowInfo.volume.y, true);
            return false;
        }

        internal static bool Matches(Thing thing, ShadowData data)
        {
            return thing is Building && data != null && data.volume.y > 0f
                && (thing is Building_Door || StructureShadow.AppliesTo(thing.def))
                && (data == thing.def.graphicData?.shadowData || data == thing.Graphic?.data?.shadowData);
        }

        internal static bool AlreadyDrawn(Thing thing, Graphic_Shadow current, ShadowData data)
        {
            // Graphic_Random prints its selected graphic first. The collection
            // then asks for the same shadow again if both inherited shadowData.
            return thing.Graphic is Graphic_Random random && random.ShadowGraphic == current
                && random.SubGraphicFor(thing)?.data?.shadowData == data;
        }
    }

    [HarmonyPatch(typeof(Graphic_Shadow), nameof(Graphic_Shadow.DrawWorker))]
    internal static class Graphic_Shadow_DrawWorker_Structure_Patch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
        {
            // Insert after the vanilla roof, biome and visibility checks. Leave
            // the final DrawMesh call intact for the independent pawn prototype.
            var codes = new List<CodeInstruction>(instructions);
            var mesh = AccessTools.Field(typeof(Graphic_Shadow), "shadowMesh");
            int index = codes.FindLastIndex(c => c.LoadsField(mesh)) - 1;
            if (index <= 0 || !codes[index].IsLdarg(0) || codes.FindIndex(c => c.LoadsField(mesh)) >= index)
            {
                Log.Warning("[ReGrowth] Could not identify the realtime shadow mesh. Keeping vanilla building shadows.");
                return codes;
            }

            var vanilla = generator.DefineLabel();
            codes[index].labels.Add(vanilla);
            codes.InsertRange(index, [
                new CodeInstruction(OpCodes.Ldarg_S, (byte)4),
                new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(OpCodes.Ldarg_0),
                CodeInstruction.LoadField(typeof(Graphic_Shadow), "shadowInfo"),
                new CodeInstruction(OpCodes.Ldarg_1),
                new CodeInstruction(OpCodes.Ldarg_2),
                new CodeInstruction(OpCodes.Ldarg_S, (byte)5),
                CodeInstruction.Call(typeof(Graphic_Shadow_DrawWorker_Structure_Patch), nameof(TryDraw)),
                new CodeInstruction(OpCodes.Brfalse, vanilla),
                new CodeInstruction(OpCodes.Ret)
            ]);
            return codes;
        }

        private static bool TryDraw(Thing thing, Graphic_Shadow current, ShadowData data, Vector3 position,
            Rot4 facing, float extraRotation)
        {
            if (!Graphic_Shadow_Print_Structure_Patch.Matches(thing, data))
                return false;
            if (Graphic_Shadow_Print_Structure_Patch.AlreadyDrawn(thing, current, data))
                return true;
            if (!StructureShadow.TryGet(thing, thing.Graphic, facing, extraRotation, out var shadow))
                return false;

            // Graphic.DrawWorker already applied the sprite's directional offset.
            shadow.Draw(position, data.volume.y, true, false);
            return true;
        }
    }
}
