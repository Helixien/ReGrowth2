using LudeonTK;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReGrowthCore;

// RimWorld discovers SectionLayer subclasses automatically. Keep the 1.7 stencil
// pass separate from the shared assembly and from the gravship mask baker.
public sealed class SectionLayer_RockShadows : SectionLayer
{
    private static bool enabled = true;

    public SectionLayer_RockShadows(Section section) : base(section)
    {
        relevantChangeTypes = MapMeshFlagDefOf.Buildings | MapMeshFlagDefOf.FogOfWar | MapMeshFlagDefOf.Terrain;
    }

    public override bool Visible => DebugViewSettings.drawShadows && !Map.info.disableSunShadows && !Map.Biome.disableShadows;

    [DebugAction("ReGrowth", "Toggle rock shadow prototype", allowedGameStates = AllowedGameStates.PlayingOnMap)]
    private static void Toggle()
    {
        enabled = !enabled;
        Messages.Message($"ReGrowth rock shadow prototype {(enabled ? "on" : "off")}", MessageTypeDefOf.SilentInput, historical: false);
    }

    // Keep tracking mesh changes while the player compares the two views.
    public override void DrawLayer()
    {
        if (enabled)
            base.DrawLayer();
    }

    public override void Regenerate()
    {
        ClearSubMeshes(MeshParts.All);
        Material stencil = null;
        foreach (var cell in section.CellRect)
        {
            var rock = cell.GetEdifice(Map);
            if (rock?.def.building?.isNaturalRock != true || cell.Fogged(Map) || cell.GetTerrain(Map).dontRender)
                continue;

            if (rock.Graphic is not Graphic_Linked linked || !UsesRockAtlas(linked.data?.texPath))
                continue;

            // Reuse the depth silhouette of the actual linked sprite, including its corner fillers.
            stencil ??= DefDatabase<MaterialDef>.GetNamed("RG_RockShadowStencil").Material;
            Printer_Plane.PrintPlane(this, cell.ToVector3ShiftedWithAltitude(AltitudeLayer.Shadows),
                Vector2.one, stencil, topVerticesAltitudeBias: 0f);
        }
        FinalizeMesh(MeshParts.Verts | MeshParts.Tris);
    }

    private static bool UsesRockAtlas(string path) => path is
        "Things/Building/Linked/RG_Rock_Atlas" or
        "Things/Building/Linked/RG_RockFlecked_Atlas" or
        "Things/Building/Linked/RG_CrystalRockFleck_Atlas";
}
