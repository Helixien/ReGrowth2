using HarmonyLib;
using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    internal struct TreeShadow
    {
        private const float DefaultHeight = 0.35f;
        private const float AlphaCutoff = 0.35f;
        private const float RootNarrowing = 0.85f;

        private readonly record struct Trunk(Vector2? Point, float Width);

        private readonly record struct Span(int Left, int Right, int Row)
        {
            public int Width => Right - Left;
            public float Center => (Left + Right) * 0.5f;
            public bool Touches(Span other) => Left < other.Right && Right > other.Left;
        }

        private static readonly HashSet<Material> windMaterials = new();
        private static readonly ConditionalWeakTable<Texture2D, Dictionary<Rect, Trunk>> trunks = new();

        [ThreadStatic] private static SectionLayer activeLayer;
        [ThreadStatic] private static Dictionary<(Texture2D, ShaderDef, Material), LayerSubMesh> meshes;

        private PlantSelection? selection;
        private LayerSubMesh cast;
        private int castFirst;
        private float cropHeight;

        internal readonly bool SkipVanilla => cast is not null;

        internal static float Height(ThingDef def, ShadowExtensionPlants extension, float scale) =>
            (extension?.shadowHeight ?? def.graphicData.shadowData?.volume.y ?? DefaultHeight) * scale;

        internal void Print(SectionLayer layer, Material material, Plant plant, Material source, bool snow)
        {
            selection ??= ShadowEligibility.ForPlant(plant);
            var plantSelection = selection.Value;
            if (plantSelection.Cast is false && plantSelection.Mask is false)
                return;

            if (!snow)
                cast = null;
            if (!ShadowPlane.TryGet(layer, material, out var quad) || quad.Mesh.colors.Count != quad.Mesh.verts.Count)
                return;
            if (plantSelection.Mask)
            {
                PrintMask(quad, GetMesh(layer, ShadowDefOf.RG_TreeShadowMask, quad, material));
            }
            if (plantSelection.Cast is false)
                return;
            if (snow)
            {
                if (cast != null)
                {
                    PrintSnow(quad, layer, source);
                }
                return;
            }

            float scale = plant.def.plant.visualSizeRange.LerpThroughRange(plant.Growth);
            var height = Mathf.Clamp01(Height(plant.def, plantSelection.Extension, scale));
            if (height <= 0f)
            {
                return;
            }

            cast = GetMesh(layer, ShadowDefOf.RG_TreeShadow, quad, material);
            castFirst = cast.verts.Count;
            cropHeight = PrintCast(quad, cast, plant.def, plantSelection, source, scale, height);
        }

        internal static void PrintMask(in ShadowPlane quad, LayerSubMesh silhouette)
        {
            var plane = quad.Mesh;
            var sways = Sways(plane.material);
            for (int i = quad.First; i < quad.First + 4; i++)
            {
                var uv = plane.uvs[i];
                silhouette.verts.Add(plane.verts[i]);
                silhouette.uvs.Add(quad.MapUV(uv, uv.z));
                silhouette.colors.Add(sways ? plane.colors[i] : default);
            }
            ShadowPlane.AddQuad(silhouette);
        }

        internal static float PrintCast(in ShadowPlane quad, LayerSubMesh mesh, ThingDef def,
            PlantSelection selection, Material source, float scale, float height)
        {
            var plane = quad.Mesh;
            int first = quad.First;
            var sways = Sways(plane.material);
            var data = def.graphicData.shadowData;
            var origin = plane.verts[first];
            var width = plane.verts[first + 3].x - origin.x;
            var depth = plane.verts[first + 1].z - origin.z;

            var trunk = GetTrunk(source);
            var crop = trunk.Point.HasValue;
            var rootU = trunk.Point?.x ?? (0.5f + (data?.offset.x ?? 0f) * scale / width);
            var rootV = trunk.Point?.y ?? (data?.offset.z < 0f
                ? Mathf.Clamp(0.5f + data.offset.z * scale / depth, 0f, 0.25f)
                : 0f);
            if (plane.uvs[first].x > plane.uvs[first + 3].x)
                rootU = 1f - rootU;
            var rootX = origin.x + rootU * width;
            var rootZ = origin.z + rootV * depth;
            float bottom = crop ? 0f : -height * rootV / (1f - rootV);
            float cropHeight = crop ? rootV : 0f;

            for (int i = 0; i < 4; i++)
            {
                bool top = i == 1 || i == 2;
                var vertex = plane.verts[first + i];
                float across = vertex.x - rootX;
                float exposure = sways ? plane.colors[first + i].a / 255f : 0f;
                if (!top && crop && plane.colors[first + i].a == 0)
                {
                    vertex = plane.verts[first + 2];
                    exposure = sways ? rootV * plane.colors[first + 2].a / 255f : 0f;
                }

                mesh.verts.Add(new Vector3(rootX, top ? height : bottom, rootZ));
                mesh.uvs.Add(ShadowUV(quad, i, cropHeight, across));
                mesh.uvsChannelTwo.Add(new Vector3(vertex.x, vertex.z, exposure));
            }
            AddCastQuad(mesh, selection.IsTree);
            if (selection.IsTree && trunk.Width > 0f)
            {
                PrintContact(mesh, rootX, rootZ, width * trunk.Width);
            }
            return cropHeight;
        }

        private static void AddCastQuad(LayerSubMesh mesh, bool fade)
        {
            if (ShadowRenderer.FadeTreeShadows)
            {
                var tip = fade ? new Color32(255, 0, 0, 0) : default;
                mesh.colors.Add(default);
                mesh.colors.Add(tip);
                mesh.colors.Add(tip);
                mesh.colors.Add(default);
            }
            ShadowPlane.AddQuad(mesh);
        }

        private static void PrintContact(LayerSubMesh mesh, float x, float z, float width)
        {
            for (int i = 0; i < 4; i++)
            {
                float u = i < 2 ? -1f : 1f;
                float v = i == 1 || i == 2 ? 1f : -1f;
                mesh.verts.Add(new Vector3(x, 0f, z));
                mesh.uvs.Add(new Vector3(u, v, width * 0.5f));
                mesh.uvsChannelTwo.Add(new Vector3(0f, 0f, -1f));
            }
            AddCastQuad(mesh, false);
        }

        private readonly void PrintSnow(in ShadowPlane quad, SectionLayer layer, Material source)
        {
            var mesh = GetMesh(layer, ShadowDefOf.RG_TreeShadow, quad, source);
            for (int i = 0; i < 4; i++)
            {
                int index = castFirst + i;
                mesh.verts.Add(cast.verts[index]);
                mesh.uvs.Add(ShadowUV(quad, i, cropHeight, cast.uvs[index].z));
                mesh.uvsChannelTwo.Add(cast.uvsChannelTwo[index]);
            }
            AddCastQuad(mesh, selection.Value.IsTree);
        }

        private static Vector3 ShadowUV(in ShadowPlane quad, int corner, float crop, float across)
        {
            var uv = quad.Mesh.uvs[quad.First + corner];
            if (crop > 0f && (corner == 0 || corner == 3))
                uv = Vector3.Lerp(uv, quad.Mesh.uvs[quad.First + (corner == 0 ? 1 : 2)], crop);
            return quad.MapUV(uv, across);
        }

        internal static void SetLayer(SectionLayer layer)
        {
            // Only reuse mesh destinations within a single section rebuild.
            meshes?.Clear();
            activeLayer = layer;
        }

        private static LayerSubMesh GetMesh(SectionLayer layer, ShaderDef def, in ShadowPlane quad, Material windSource)
        {
            var cache = ReferenceEquals(layer, activeLayer) ? meshes ??= [] : null;
            // Snow can share a texture but use a different material for wind registration.
            var key = (quad.Texture, def, windSource);
            if (cache != null && cache.TryGetValue(key, out var mesh))
                return mesh;

            mesh = layer.GetSubMesh(GetMaterial(def, quad, windSource));
            cache?.Add(key, mesh);
            return mesh;
        }

        internal static Material GetMaterial(ShaderDef def, in ShadowPlane quad, Material windSource)
        {
            var material = quad.MaterialFor(def);
            if (Sways(windSource) && windMaterials.Add(material))
            {
                material.SetFloat(ShaderPropertyIDs.SwayHead, windSource.GetFloat(ShaderPropertyIDs.SwayHead));
                WindManager.Notify_PlantMaterialCreated(material);
            }
            return material;
        }

        private static bool Sways(Material material) => material != null && material.HasProperty(ShaderPropertyIDs.SwayHead);

        internal static void StopWind()
        {
            if (windMaterials.Count == 0)
                return;
            // RimWorld exposes registration only. Leave all other plant materials in place.
            if (AccessTools.Field(typeof(WindManager), "plantMaterials")?.GetValue(null) is List<Material> materials)
                materials.RemoveAll(windMaterials.Contains);
            windMaterials.Clear();
        }

        private static Trunk GetTrunk(Material source)
        {
            if (!ShadowPixels.TryGetRegion(source, out var texture, out var region))
                return default;

            var cache = trunks.GetOrCreateValue(texture);
            if (!cache.TryGetValue(region, out var trunk))
            {
                trunk = MeasureTrunk(texture, region);
                cache.Add(region, trunk);
            }
            return trunk;
        }

        private static Trunk MeasureTrunk(Texture2D texture, Rect region)
        {
            var pixels = ShadowPixels.ReadTrunk(texture, region, out var width, out var height);
            if (pixels == null)
                return default;

            var rows = pixels.Length / width - 1;
            var band = Math.Max(2, height / 64);
            var first = -1;
            Span foot = default;
            for (int row = 0; row < rows && (first < 0 || row < first + band); row++)
            {
                foreach (var span in SpansAt(pixels, width, row))
                {
                    if (first < 0)
                    {
                        first = row;
                    }
                    if (span.Width > foot.Width)
                    {
                        foot = span;
                    }
                }
            }
            if (first < 0)
            {
                return default;
            }

            foot = RootJoint(pixels, width, foot, Math.Min(rows, first + height * 30 / 256 + 1)) ?? foot;
            var column = (int)foot.Center;
            var anchor = foot.Row;
            while (anchor > first && pixels[(anchor - 1) * width + column].a >= AlphaCutoff)
            {
                anchor--;
            }
            anchor += Math.Max(1, height / 128);
            var trunkWidth = Enumerable.Range(anchor, band).Where(row => row < rows)
                .SelectMany(row => SpansAt(pixels, width, row))
                .Where(span => span.Left <= column && span.Right > column)
                .Select(span => span.Width).DefaultIfEmpty(foot.Width).Max();
            return new Trunk(new Vector2(foot.Center / width, (anchor + 0.5f) / height), (float)trunkWidth / width);
        }

        private static Span? RootJoint(Color[] pixels, int width, Span foot, int end)
        {
            Span? joint = null;
            var current = foot;
            var below = SpansAt(pixels, width, foot.Row);
            for (int row = foot.Row + 1; row < end; row++)
            {
                var spans = SpansAt(pixels, width, row);
                var next = spans.Where(current.Touches).OrderByDescending(span => span.Width).FirstOrDefault();
                if (next.Width == 0)
                {
                    return null;
                }
                if (below.Count(next.Touches) > 1)
                {
                    joint = next;
                }
                else if (next.Width <= joint?.Width * RootNarrowing)
                {
                    return joint;
                }
                current = next;
                below = spans;
            }
            return null;
        }

        private static List<Span> SpansAt(Color[] pixels, int width, int row)
        {
            List<Span> spans = [];
            var left = -1;
            for (int col = 0; col <= width; col++)
            {
                var i = row * width + col;
                var solid = col < width && pixels[i].a >= AlphaCutoff && pixels[i + width].a >= AlphaCutoff;
                if (solid && left < 0)
                {
                    left = col;
                }
                else if (solid is false && left >= 0)
                {
                    spans.Add(new Span(left, col, row));
                    left = -1;
                }
            }
            return spans;
        }
    }
}
