using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using LudeonTK;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReGrowthCore;

[StaticConstructorOnStartup]
internal static class RockShadowStartup
{
    static RockShadowStartup()
    {
        new Harmony("ReGrowthCore.RockShadows").CreateClassProcessor(typeof(RockShadowPatch)).Patch();
    }
}

[HarmonyPatch("Verse.SectionLayer_SunShadows", nameof(SectionLayer.Regenerate), MethodType.Normal)]
internal static class RockShadowPatch
{
    private static bool enabled = true;
    private static Material stencil;

    [DebugAction("ReGrowth", "Toggle rock shadow prototype", allowedGameStates = AllowedGameStates.PlayingOnMap)]
    private static void Toggle()
    {
        enabled = !enabled;
        RockAtlas.Clear();
        foreach (var map in Find.Maps)
            map.mapDrawer.WholeMapChanged(MapMeshFlagDefOf.Buildings);
        Messages.Message($"ReGrowth rock shadow prototype {(enabled ? "on" : "off")}", MessageTypeDefOf.SilentInput, historical: false);
    }

    // Replace just the per-cell height > 0 test. Leave the vanilla neighbor tests,
    // sun projection, mesh finalization and bounds calculation intact.
    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var code = new List<CodeInstruction>(instructions);
        var def = AccessTools.Field(typeof(Thing), nameof(Thing.def));
        var height = AccessTools.Field(typeof(ThingDef), nameof(ThingDef.staticSunShadowHeight));
        for (int i = 0; i + 3 < code.Count; i++)
        {
            if (!code[i].LoadsField(def) || !code[i + 1].LoadsField(height)
                || code[i + 2].opcode != OpCodes.Ldc_R4 || (float)code[i + 2].operand != 0f
                || (code[i + 3].opcode != OpCodes.Ble_Un && code[i + 3].opcode != OpCodes.Ble_Un_S))
                continue;

            code[i].opcode = OpCodes.Ldarg_0;
            code[i].operand = null;
            code[i + 1].opcode = OpCodes.Call;
            code[i + 1].operand = AccessTools.Method(typeof(RockShadowPatch), nameof(DrawOrGetHeight));
            return code;
        }
        Log.Warning("[ReGrowth] Sun shadow layout changed. Keeping vanilla rock shadows.");
        return code;
    }

    // The stencil uses its own material in this layer. Clear it even when the last
    // rock was mined or the prototype was turned off.
    private static void Prefix(SectionLayer __instance)
    {
        __instance.relevantChangeTypes |= MapMeshFlagDefOf.FogOfWar | MapMeshFlagDefOf.Terrain;
        if (stencil != null)
            foreach (var mesh in __instance.subMeshes)
                if (mesh.material == stencil)
                    mesh.Clear(MeshParts.All);
    }

    private static void Postfix(SectionLayer __instance)
    {
        if (stencil != null)
            foreach (var mesh in __instance.subMeshes)
                if (mesh.material == stencil && mesh.verts.Count > 0)
                    mesh.FinalizeMesh(MeshParts.Verts | MeshParts.Tris);
    }

    private static float DrawOrGetHeight(Thing thing, SectionLayer layer)
    {
        var def = thing.def;
        float height = def.staticSunShadowHeight;
        if (!enabled || height <= 0f || def.building?.isNaturalRock != true
            || def.size.x != 1 || def.size.z != 1)
            return height;

        var cell = thing.Position;
        var map = thing.Map;
        if (map == null || cell.Fogged(map) || thing.Graphic is not Graphic_Linked linked)
            return height;

        var outline = RockAtlas.GetOutline(thing, linked);
        if (outline == null)
            return height;

        // Open only the exposed ground pixels for incoming shadows. The actual
        // caster below follows the selected sprite, so there is no square base.
        if (!cell.GetTerrain(map).dontRender)
        {
            stencil ??= DefDatabase<MaterialDef>.GetNamed("RG_RockShadowStencil").Material;
            Printer_Plane.PrintPlane(layer, cell.ToVector3ShiftedWithAltitude(AltitudeLayer.Shadows),
                Vector2.one, stencil, topVerticesAltitudeBias: 0f);
        }
        outline.Print(layer.GetSubMesh(MatBases.SunShadow), cell, height);
        return 0f;
    }
}
