using RimWorld;
using System.Runtime.CompilerServices;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    internal static class SectionShadow
    {
        private static Material stencil;
        private sealed class LayerState
        {
            internal ulong addedFlags;
        }

        // These layers outlive the setting. Remember only the change flags
        // we added so that disabling the last feature also removes its work.
        private static readonly ConditionalWeakTable<SectionLayer, LayerState> layers = new();

        internal static void ClearStencils()
        {
            foreach (var (layer, state) in layers)
            {
                GetStencilMesh(layer)?.Clear(MeshParts.All);
                layer.relevantChangeTypes &= ~state.addedFlags;
            }
            layers.Clear();
        }

        // Vanilla clears only its own submesh. Clear our stencil even after
        // the last rock in a section has been mined.
        internal static void Begin(SectionLayer layer)
        {
            var state = layers.GetOrCreateValue(layer);
            layer.relevantChangeTypes &= ~state.addedFlags;
            state.addedFlags = 0;
            GetStencilMesh(layer)?.Clear(MeshParts.All);
        }

        internal static void Finish(SectionLayer layer)
        {
            var mesh = GetStencilMesh(layer);
            if (mesh != null && mesh.verts.Count > 0)
                mesh.FinalizeMesh(MeshParts.Verts | MeshParts.Tris);
        }

        // Track only the flags we set. Other mods may subscribe to unrelated
        // changes while the same layer is regenerating.
        private static void Require(SectionLayer layer, ulong flags)
        {
            ulong added = flags & ~layer.relevantChangeTypes;
            if (added == 0)
                return;
            layers.GetOrCreateValue(layer).addedFlags |= added;
            layer.relevantChangeTypes |= added;
        }

        private static LayerSubMesh GetStencilMesh(SectionLayer layer)
        {
            if (stencil != null)
            {
                foreach (var mesh in layer.subMeshes)
                {
                    if (mesh.material == stencil)
                        return mesh;
                }
            }
            return null;
        }

        internal static float PrintShadowOrGetHeight(Thing thing, SectionLayer layer, int x, int z)
        {
            float height = thing.def.staticSunShadowHeight;
            if (height <= 0f)
                return height;

            var system = ShadowEligibility.ForBuilding(thing, ShadowSystem.SunLayer);
            if (system == ShadowSystem.None)
                return height;

            var map = thing.Map;
            var root = thing.Position;
            Require(layer, MapMeshFlagDefOf.FogOfWar);
            if (map == null || root.Fogged(map))
                return height;

            long start = ShadowProfiler.StartBuild();
            var cell = new IntVec3(x, 0, z);
            bool corner = false;
            if (system == ShadowSystem.Walls && cell == root && thing.def.defName == "VGE_GravshipArmor")
            {
                Require(layer, MapMeshFlagDefOf.Terrain);
                corner = GravshipArmorShadow.Print(thing, layer);
            }
            float result = PrintCell(thing, layer, cell, map, height, out bool moving);
            // Each occupied cell can need a stencil, but only the root prints
            // an outline. Sliding panels are counted during frame sampling.
            ShadowProfiler.Building?.RecordBuild(system, start, corner || (result == 0f && cell == root && !moving));
            return result;
        }

        private static float PrintCell(Thing thing, SectionLayer layer, IntVec3 cell, Map map, float height,
            out bool moving)
        {
            // Doors draw their moving panels in real time. Only remove the
            // stationary box when the replacement can draw the current art.
            moving = thing is Building_Door door && DoorShadow.CanDraw(door);
            StructureShadow shadow = default;
            if (!moving && !StructureShadow.TryGet(thing, thing.Graphic, thing.Rotation, 0f, out shadow))
                return height;

            // Let the sun reach exposed terrain through the sprite's cutouts.
            Require(layer, MapMeshFlagDefOf.Terrain);
            if (!cell.GetTerrain(map).dontRender)
            {
                stencil ??= ShadowDefOf.RG_RockShadowStencil?.Material;
                if (stencil == null)
                    return height;

                Printer_Plane.PrintPlane(layer, cell.ToVector3ShiftedWithAltitude(AltitudeLayer.Shadows),
                    Vector2.one, stencil, topVerticesAltitudeBias: 0f);
            }

            if (!moving && cell == thing.Position)
                shadow.Print(layer.GetSubMesh(MatBases.SunShadow), thing, height, false);
            return 0f;
        }
    }
}
