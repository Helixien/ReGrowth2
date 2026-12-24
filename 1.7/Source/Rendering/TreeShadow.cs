using HarmonyLib;
using RimWorld;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    internal struct TreeShadow
    {
        // TreeBase uses 0.35 as the cast height before growth scaling.
        private const float DefaultHeight = 0.35f;
        private static readonly HashSet<Material> windMaterials = new();

        // One instance per Plant.Print. Snow reuses the most recent base quad.
        // A requested growth threshold suppresses both shadows until it is met.
        internal bool SkipVanilla { get; private set; }
        private bool initialized;
        private ShadowSystem system;
        private ShadowExtensionPlants extension;
        private LayerSubMesh cast;
        private int castFirst;
        private float cropHeight;
        private float contactScale;

        // Look up the extension once per Plant.Print, including multi-quad plants.
        private void Select(Plant plant)
        {
            initialized = true;
            var enabled = ShadowRenderer.Active & ShadowSystem.TreePair;
            if (enabled == ShadowSystem.None || !DebugViewSettings.drawShadows)
                return;

            bool tree = plant.def.plant.IsTree;
            extension = plant.def.GetModExtension<ShadowExtensionPlants>();
            bool low = extension?.isLowPlant ?? !tree;
            if (!low)
                system = enabled & ShadowSystem.TreeMask;
            if ((enabled & ShadowSystem.Trees) == 0 || !(extension?.castRealisticShadow ?? tree))
                return;

            if (extension?.minimumGrowth is float minimum && plant.Growth < minimum)
            {
                SkipVanilla = true;
                return;
            }

            system |= ShadowSystem.Trees;
            if (tree && extension?.contactShadow != false)
                contactScale = extension?.contactShadowScale ?? 1f;
        }

        internal void Print(MapDrawLayer layer, Material material, Plant plant, Vector2 size, Material source,
            bool snow, float rotation)
        {
            if (!initialized)
                Select(plant);
            if (!snow)
                cast = null;
            if (!ShadowRenderer.TryGetSprite(system, layer, material, out var quad))
                return;

            bool maskOnly = rotation != 0f || (quad.System & ShadowSystem.Trees) == 0 || (snow && cast == null);
            if (maskOnly && (quad.System & ShadowSystem.TreeMask) == 0)
                return;

            long start = quad.Started;
            bool success = TryPrint(quad, plant, size, source, maskOnly, ref start);
            // Charge snow to the tree without counting a second tree.
            if (!maskOnly)
                ShadowProfiler.Building?.RecordBuild(ShadowSystem.Trees, start, success && !snow, !success);
        }

        private bool TryPrint(in ShadowPlane quad, Plant plant, Vector2 size, Material source,
            bool maskOnly, ref long start)
        {
            var plane = quad.Mesh;
            int first = quad.First;
            if (size.x <= 0f || size.y <= 0f || plane.colors.Count != plane.verts.Count)
                return false;

            // Protect the full sprite, even for snow overlays and trees with no cast height.
            // Depth testing keeps foreground objects eligible to receive shadows.
            bool sways = quad.Sprite.HasProperty(ShaderPropertyIDs.SwayHead);
            var windSource = sways ? quad.Sprite : null;
            if ((quad.System & ShadowSystem.TreeMask) != 0)
            {
                var mask = GetMaterial(ShadowDefOf.RG_TreeShadowMask, quad, windSource);
                if (mask == null)
                    return false;
                var silhouette = quad.Layer.GetSubMesh(mask);
                for (int i = first; i < first + 4; i++)
                {
                    var uv = plane.uvs[i];
                    silhouette.verts.Add(plane.verts[i]);
                    silhouette.uvs.Add(quad.MapUV(uv, uv.z));
                    silhouette.colors.Add(sways ? plane.colors[i] : default);
                }
                ShadowPlane.AddQuad(silhouette);
                // Charge shared sprite setup once, to the first operation.
                if (ShadowProfiler.Building is { } sample)
                {
                    sample.RecordBuild(ShadowSystem.TreeMask, start, true);
                    start = Stopwatch.GetTimestamp();
                }
            }
            if (maskOnly)
                return false;

            if (cast != null)
                return PrintSnow(quad);

            var data = plant.def.graphicData.shadowData;
            float scale = plant.def.plant.visualSizeRange.LerpThroughRange(plant.Growth);
            float height = Mathf.Clamp01((extension?.shadowHeight ?? data?.volume.y ?? DefaultHeight) * scale);
            if (height <= 0f)
                return false;

            var material = GetMaterial(ShadowDefOf.RG_TreeShadow, quad, windSource);
            if (material == null)
                return false;

            // Use the actual printed corners and UV order, including mirrored atlas tiles.
            var anchor = TreeShadowAnchor.Resolve(extension, plant.def.graphicData.texPath, source,
                contactScale > 0f, out bool crop, out float trunkWidth);
            float rootU = anchor?.x ?? (0.5f + (data?.offset.x ?? 0f) * scale / size.x);
            float rootV = anchor?.y ?? (data?.offset.z < 0f
                ? Mathf.Clamp(0.5f + data.offset.z * scale / size.y, 0f, 0.25f)
                : 0f);
            if (plane.uvs[first].x > plane.uvs[first + 3].x)
                rootU = 1f - rootU;
            var origin = plane.verts[first];
            float rootX = origin.x + rootU * (plane.verts[first + 3].x - origin.x);
            float rootZ = origin.z + rootV * (plane.verts[first + 1].z - origin.z);
            float bottom = crop ? 0f : -height * rootV / (1f - rootV);
            var mesh = quad.Layer.GetSubMesh(material);
            cast = mesh;
            castFirst = mesh.verts.Count;
            cropHeight = crop ? rootV : 0f;

            for (int i = 0; i < 4; i++)
            {
                bool top = i == 1 || i == 2;
                var vertex = plane.verts[first + i];
                float across = vertex.x - rootX;
                float exposure = sways ? plane.colors[first + i].a / 255f : 0f;
                if (!top && crop)
                {
                    // At the foot, the sprite's 0-2-3 triangle gets all its wind
                    // from corner 2, weighted by the height of the chosen row.
                    vertex = plane.verts[first + 2];
                    exposure = sways ? rootV * plane.colors[first + 2].a / 255f : 0f;
                }

                mesh.verts.Add(new Vector3(rootX, top ? height : bottom, rootZ));
                mesh.uvs.Add(ShadowUV(quad, i, cropHeight, across));
                mesh.uvsChannelTwo.Add(new Vector3(vertex.x, vertex.z, exposure));
            }
            ShadowPlane.AddQuad(mesh);
            if (contactScale > 0f && trunkWidth > 0f)
                PrintContact(mesh, rootX, rootZ, size.x * trunkWidth * contactScale);
            SkipVanilla = true;
            return true;
        }

        // Add one stationary oval to the existing cast, sharing its color and stencil.
        // Negative wind exposure tells the shader to use local ellipse coordinates.
        private static void PrintContact(LayerSubMesh mesh, float x, float z, float width)
        {
            const float depthRatio = 0.45f;
            for (int i = 0; i < 4; i++)
            {
                float u = i < 2 ? -1f : 1f;
                float v = i == 1 || i == 2 ? 1f : -1f;
                mesh.verts.Add(new Vector3(x + u * width * 0.5f, 0f, z + v * width * depthRatio * 0.5f));
                mesh.uvs.Add(new Vector3(u, v, 0f));
                mesh.uvsChannelTwo.Add(new Vector3(0f, 0f, -1f));
            }
            ShadowPlane.AddQuad(mesh);
        }

        // Snow has its own atlas tile, but no trunk. Reuse the base projection
        // and wind exactly. The shadow stencil shades overlapping pixels once.
        private readonly bool PrintSnow(in ShadowPlane quad)
        {
            var windSource = windMaterials.Contains(cast.material) ? cast.material : null;
            var material = GetMaterial(ShadowDefOf.RG_TreeShadow, quad, windSource);
            if (material == null)
                return false;

            var mesh = quad.Layer.GetSubMesh(material);
            for (int i = 0; i < 4; i++)
            {
                int index = castFirst + i;
                mesh.verts.Add(cast.verts[index]);
                mesh.uvs.Add(ShadowUV(quad, i, cropHeight, cast.uvs[index].z));
                mesh.uvsChannelTwo.Add(cast.uvsChannelTwo[index]);
            }
            ShadowPlane.AddQuad(mesh);
            return true;
        }

        // Crop both textures at the same relative height, even on different
        // atlases. Projecting rows below the trunk would create a sunlit tail.
        private static Vector3 ShadowUV(in ShadowPlane quad, int corner, float crop, float across)
        {
            var uv = quad.Mesh.uvs[quad.First + corner];
            if (crop > 0f && (corner == 0 || corner == 3))
                uv = Vector3.Lerp(uv, quad.Mesh.uvs[quad.First + (corner == 0 ? 1 : 2)], crop);
            return quad.MapUV(uv, across);
        }

        private static Material GetMaterial(ShaderDef def, in ShadowPlane quad, Material windSource)
        {
            var material = quad.MaterialFor(def);
            if (material == null)
                return null;

            // Copy the current phase even on pause, then let WindManager update
            // each shared atlas material once per tick.
            if (windSource != null && windMaterials.Add(material))
            {
                material.SetFloat(ShaderPropertyIDs.SwayHead, windSource.GetFloat(ShaderPropertyIDs.SwayHead));
                WindManager.Notify_PlantMaterialCreated(material);
            }
            return material;
        }

        internal static void StopWind()
        {
            if (windMaterials.Count == 0)
                return;

            // RimWorld exposes registration only. Remove just our materials
            // so WindManager stops updating them when trees are switched off.
            if (AccessTools.Field(typeof(WindManager), "plantMaterials")?.GetValue(null) is List<Material> materials)
                materials.RemoveAll(windMaterials.Contains);
            windMaterials.Clear();
        }
    }
}
