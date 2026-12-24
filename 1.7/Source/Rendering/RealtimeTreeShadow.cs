using RimWorld;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    // RealtimeOnly skips Plant.Print. Share local meshes across every instance
    // of a sprite, applying the game's current draw position on submission.
    internal static class RealtimeTreeShadow
    {
        private readonly record struct DrawPart(Mesh Mesh, Material Material);
        private readonly record struct Parts(DrawPart Mask, DrawPart Cast, Material WindSource);
        private static readonly Dictionary<(ThingDef, Mesh, Material, ShadowSystem), Parts> cache = new();

        internal static bool TryDraw(Plant plant, Graphic graphic, Vector3 position, Rot4 facing)
        {
            var selection = ShadowEligibility.ForPlant(plant);
            if (selection.System == ShadowSystem.None)
                return selection.SuppressVanilla;

            bool first = selection.Extension.useFirstGraphicForShadow;
            var sprite = graphic switch
            {
                Graphic_StackCount stack => first ? stack.SubGraphicForStackCount(1, plant.def) : stack.SubGraphicFor(plant),
                Graphic_Random random => first ? random.SubGraphicAtIndex(0) : random.SubGraphicFor(plant),
                _ => graphic
            };
            if (sprite is not (Graphic_Single or Graphic_Multi) || sprite.QuatFromRot(facing) != Quaternion.identity)
                return false;

            var mesh = sprite.MeshAt(facing);
            var material = sprite.MatAt(facing, plant);
            if (mesh == null || material == null)
                return false;

            var key = (plant.def, mesh, material, selection.System);
            if (!cache.TryGetValue(key, out var parts))
            {
                parts = Build(plant.def, mesh, material, selection);
                cache.Add(key, parts);
            }

            position += sprite.DrawOffset(facing);
            if (parts.Mask.Mesh != null)
            {
                var rotation = sprite.data?.addTopAltitudeBias == true
                    ? Quaternion.Euler(Vector3.left * 2f) : Quaternion.identity;
                TreeShadow.TrackWind(parts.Mask.Material, parts.WindSource);
                Graphics.DrawMesh(parts.Mask.Mesh, position, rotation, parts.Mask.Material, 0);
                ShadowProfiler.Drawing?.RecordDraw(ShadowSystem.TreeMask);
            }
            if (parts.Cast.Mesh == null || !Graphic_Shadow_DrawWorker_Patch.Installed)
                return selection.SuppressVanilla;

            TreeShadow.TrackWind(parts.Cast.Material, parts.WindSource);
            position.y = 0f;
            Graphics.DrawMesh(parts.Cast.Mesh, position, Quaternion.identity, parts.Cast.Material, 0);
            ShadowProfiler.Drawing?.RecordDraw(ShadowSystem.Trees);
            return true;
        }

        private static Parts Build(ThingDef def, Mesh mesh, Material material, ShadowEligibility.PlantSelection selection)
        {
            if (!ShadowPlane.TryGet(mesh, material, out var plane, out var size))
                return default;

            bool sways = material.HasProperty(ShaderPropertyIDs.SwayHead);
            var wind = sways ? material : null;
            DrawPart mask = default;
            if ((selection.System & ShadowSystem.TreeMask) != 0)
            {
                var stencil = TreeShadow.GetMaterial(ShadowDefOf.RG_TreeShadowMask, plane, wind);
                if (stencil == null)
                    return default;
                var silhouette = new LayerSubMesh(new Mesh { name = "ReGrowth plant mask" }, stencil, null);
                TreeShadow.PrintMask(plane, silhouette, sways);
                silhouette.FinalizeMesh(MeshParts.All);
                mask = new DrawPart(silhouette.mesh, stencil);
            }

            // Real-time graphics already include their full size. Scaling by
            // visualSizeRange again would move the anchor as the plant grows.
            float height = TreeShadow.Height(def, selection.Extension, size.y);
            if ((selection.System & ShadowSystem.Trees) == 0 || height <= 0f
                || TreeShadow.GetMaterial(ShadowDefOf.RG_TreeShadow, plane, wind) is not { } shadow)
                return new Parts(mask, default, wind);

            var cast = new LayerSubMesh(new Mesh { name = "ReGrowth plant shadow" }, shadow, null);
            TreeShadow.PrintCast(plane, cast, def, selection, size, material, sways, size.y, height);
            cast.FinalizeMesh(MeshParts.All);
            // The shader projects beyond the trunk vertices as the sun moves.
            cast.mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1000f);
            return new Parts(mask, new DrawPart(cast.mesh, shadow), wind);
        }

        internal static void Clear()
        {
            foreach (var parts in cache.Values)
            {
                if (parts.Mask.Mesh != null)
                    UnityEngine.Object.Destroy(parts.Mask.Mesh);
                if (parts.Cast.Mesh != null)
                    UnityEngine.Object.Destroy(parts.Cast.Mesh);
            }
            cache.Clear();
        }
    }
}
