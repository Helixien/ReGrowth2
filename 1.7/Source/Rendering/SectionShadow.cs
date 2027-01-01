using RimWorld;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    internal static class SectionShadow
    {
        internal static float PrintShadowOrGetHeight(float height, Building building, SectionLayer layer, int x, int z)
        {
            if (height <= 0f)
                return height;
            var system = ShadowEligibility.ForBuilding(building);
            if (system == ShadowSystem.None)
                return height;

            layer.relevantChangeTypes |= MapMeshFlagDefOf.FogOfWar;
            var map = building.Map;
            if (building.Position.Fogged(map))
                return height;

            layer.relevantChangeTypes |= MapMeshFlagDefOf.Terrain;
            var cell = new IntVec3(x, 0, z);
            var root = cell == building.Position;
            if (root && system == ShadowSystem.Walls && building.def == ShadowDefOf.VGE_GravshipArmor)
            {
                GravshipArmorShadow.Print(building, layer);
            }

            var moving = building is Building_Door door && DoorShadow.CanDraw(door);
            StructureShadow shadow = default;
            if (moving is false && !StructureShadow.TryGet(building, building.Graphic, building.Rotation, 0f, out shadow))
                return height;

            if (!cell.GetTerrain(map).dontRender)
            {
                Printer_Plane.PrintPlane(layer, cell.ToVector3ShiftedWithAltitude(AltitudeLayer.Shadows), Vector2.one,
                    ShadowDefOf.RG_RockShadowStencil.Material, topVerticesAltitudeBias: 0f);
            }
            if (moving is false && root)
            {
                shadow.Print(layer.GetSubMesh(MatBases.SunShadow), building, height, false);
            }
            return 0f;
        }
    }
}
