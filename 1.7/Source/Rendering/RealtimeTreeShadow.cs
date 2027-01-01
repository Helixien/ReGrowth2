using RimWorld;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    internal static class RealtimeTreeShadow
    {
        private readonly record struct DrawPart(Mesh Mesh, Material Material);
        private static readonly Dictionary<(ThingDef, Mesh, Material), (DrawPart mask, DrawPart cast)> cache = [];

        internal static void Clear()
        {
            foreach (var (mask, cast) in cache.Values)
            {
                if (mask.Mesh != null)
                    Object.Destroy(mask.Mesh);
                if (cast.Mesh != null)
                    Object.Destroy(cast.Mesh);
            }
            cache.Clear();
        }

        internal static bool TryDraw(Plant plant, Vector3 position, Rot4 facing)
        {
            if (!ShadowEligibility.RealtimePlantVisible(plant))
                return false;
            var selection = ShadowEligibility.ForPlant(plant);
            if (selection.Cast is false && selection.Mask is false)
            {
                return false;
            }

            bool first = selection.Extension.useFirstGraphicForShadow;
            var sprite = plant.Graphic switch
            {
                Graphic_StackCount stack => first ? stack.SubGraphicForStackCount(1, plant.def) : stack.SubGraphicFor(plant),
                Graphic_Random random => first ? random.SubGraphicAtIndex(0) : random.SubGraphicFor(plant),
                var graphic => graphic
            };
            if (sprite is not (Graphic_Single or Graphic_Multi) || sprite.QuatFromRot(facing) != Quaternion.identity)
                return false;

            var key = (plant.def, sprite.MeshAt(facing), sprite.MatAt(facing, plant));
            if (key.Item2 == null || key.Item3 == null)
                return false;
            if (!cache.TryGetValue(key, out var parts))
            {
                parts = Build(plant.def, key.Item2, key.Item3, selection);
                cache.Add(key, parts);
            }

            position += sprite.DrawOffset(facing);
            if (selection.Mask && parts.mask.Mesh != null)
            {
                var rotation = sprite.data?.addTopAltitudeBias == true
                    ? Quaternion.Euler(Vector3.left * 2f) : Quaternion.identity;
                Graphics.DrawMesh(parts.mask.Mesh, position, rotation, parts.mask.Material, 0);
            }
            if (!selection.Cast || parts.cast.Mesh == null)
                return false;
            position.y = 0f;
            Graphics.DrawMesh(parts.cast.Mesh, position, Quaternion.identity, parts.cast.Material, 0);
            return true;
        }

        private static (DrawPart mask, DrawPart cast) Build(ThingDef def, Mesh spriteMesh, Material sprite, PlantSelection selection)
        {
            if (!ShadowPlane.TryGet(spriteMesh, sprite, out var plane))
                return default;
            DrawPart mask = default;
            if (selection.Mask)
            {
                var mesh = new LayerSubMesh(new Mesh { name = "ReGrowth plant mask" },
                    TreeShadow.GetMaterial(ShadowDefOf.RG_TreeShadowMask, plane, sprite));
                TreeShadow.PrintMask(plane, mesh);
                mesh.FinalizeMesh(MeshParts.All);
                mask = new DrawPart(mesh.mesh, mesh.material);
            }

            DrawPart cast = default;
            if (selection.Cast)
            {
                var mesh = new LayerSubMesh(new Mesh { name = "ReGrowth plant shadow" },
                    TreeShadow.GetMaterial(ShadowDefOf.RG_TreeShadow, plane, sprite));
                var scale = plane.Mesh.verts[1].z - plane.Mesh.verts[0].z;
                TreeShadow.PrintCast(plane, mesh, def, selection, sprite, scale, TreeShadow.Height(def, selection.Extension, scale));
                mesh.FinalizeMesh(MeshParts.All);
                mesh.mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1000f);
                cast = new DrawPart(mesh.mesh, mesh.material);
            }
            return (mask, cast);
        }
    }
}
