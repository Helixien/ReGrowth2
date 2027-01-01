using RimWorld;
using System.Runtime.CompilerServices;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    internal static class SectionShadow
    {
        private sealed class LayerState
        {
            public ulong AddedFlags;
            public LayerSubMesh Stencil;

            public void Require(SectionLayer layer, ulong flags)
            {
                AddedFlags |= flags & ~layer.relevantChangeTypes;
                layer.relevantChangeTypes |= flags;
            }

            public void Reset(SectionLayer layer)
            {
                layer.relevantChangeTypes &= ~AddedFlags;
                AddedFlags = 0;
                Stencil?.Clear(MeshParts.All);
            }

            public void ReleaseStencil(SectionLayer layer)
            {
                if (Stencil != null && layer.subMeshes.Remove(Stencil))
                    Object.Destroy(Stencil.mesh);
                Stencil = null;
            }
        }

        private static readonly ConditionalWeakTable<SectionLayer, LayerState> layers = new();

        internal static void Begin(SectionLayer layer)
        {
            if (layers.TryGetValue(layer, out var state))
                state.Reset(layer);
        }

        internal static void Finish(SectionLayer layer)
        {
            if (!layers.TryGetValue(layer, out var state))
                return;
            if (state.Stencil?.verts.Count > 0)
                state.Stencil.FinalizeMesh(MeshParts.Verts | MeshParts.Tris);
            else
                state.ReleaseStencil(layer);
        }

        internal static void Clear()
        {
            foreach (var (layer, state) in layers)
            {
                state.Reset(layer);
                state.ReleaseStencil(layer);
            }
            layers.Clear();
        }

        private static LayerState VisibleState(Building building, SectionLayer layer)
        {
            var state = layers.GetOrCreateValue(layer);
            state.Require(layer, MapMeshFlagDefOf.FogOfWar);
            return building.Position.Fogged(building.Map) ? null : state;
        }

        internal static float NeighborHeight(Building neighbor, SectionLayer layer)
        {
            // A moving door panel leaves the end of the adjacent wall exposed, even when closed.
            float height = neighbor.def.staticSunShadowHeight;
            return neighbor is Building_Door door && height > 0f
                && VisibleState(door, layer) != null && DoorShadow.CanDraw(door) ? 0f : height;
        }

        internal static float PrintShadowOrGetHeight(float height, Building building, SectionLayer layer, int x, int z)
        {
            if (height <= 0f)
                return height;
            // Opted-in buildings print one shadow with their graphic, even for rectangular walls.
            if (ShadowEligibility.BuildingExtension(building.def) != null)
                return 0f;
            var system = ShadowEligibility.ForBuilding(building);
            if (system == ShadowSystem.None)
                return height;

            var state = VisibleState(building, layer);
            if (state == null)
                return height;

            var map = building.Map;
            state.Require(layer, MapMeshFlagDefOf.Terrain);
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
                state.Stencil ??= layer.GetSubMesh(ShadowDefOf.RG_RockShadowStencil.Material);
                Printer_Plane.PrintPlane(layer, cell.ToVector3ShiftedWithAltitude(AltitudeLayer.Shadows), Vector2.one,
                    state.Stencil.material, topVerticesAltitudeBias: 0f);
            }
            if (moving is false && root)
            {
                shadow.Print(layer, building, height, false);
            }
            return 0f;
        }
    }
}
