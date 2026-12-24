using HarmonyLib;
using RimWorld;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    internal static class TreeShadow
    {
        // TreeBase uses 0.35 as the cast height before growth scaling.
        private const float DefaultHeight = 0.35f;
        private static readonly HashSet<Material> windMaterials = new();

        public static bool TryPrint(in ShadowPlane quad, Plant plant, Vector2 size, Material source,
            bool maskOnly, ref long start)
        {
            var plane = quad.Mesh;
            int first = quad.First;
            if (size.x <= 0f || size.y <= 0f || plane.colors.Count != plane.verts.Count)
                return false;

            // Protect the full sprite, even for snow overlays and trees with no cast height.
            // Depth testing keeps foreground objects eligible to receive shadows.
            bool sways = quad.Sprite.HasProperty(ShaderPropertyIDs.SwayHead);
            if (ShadowRenderer.Enabled(ShadowSystem.TreeMask))
            {
                var mask = GetMaterial(ShadowDefOf.RG_TreeShadowMask, quad, sways);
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
                if (ShadowProfiling.Building is { } sample)
                {
                    sample.RecordBuild(ShadowSystem.TreeMask, start, true);
                    start = Stopwatch.GetTimestamp();
                }
            }
            if (maskOnly)
                return false;

            var data = plant.def.graphicData.shadowData;
            float scale = plant.def.plant.visualSizeRange.LerpThroughRange(plant.Growth);
            float height = Mathf.Clamp01((data?.volume.y ?? DefaultHeight) * scale);
            if (height <= 0f)
                return false;

            var material = GetMaterial(ShadowDefOf.RG_TreeShadow, quad, sways);
            if (material == null)
                return false;

            // Use the actual printed corners and UV order, including mirrored atlas tiles.
            var anchor = TreeShadowAnchor.Resolve(plant.def.graphicData.texPath, source, out bool crop);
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

            for (int i = 0; i < 4; i++)
            {
                bool top = i == 1 || i == 2;
                var vertex = plane.verts[first + i];
                var uv = plane.uvs[first + i];
                float across = vertex.x - rootX;
                float exposure = sways ? plane.colors[first + i].a / 255f : 0f;
                if (!top && crop)
                {
                    // Start the cast at the chosen row. Projecting the lower rows
                    // at negative height would put a tail on the sunlit side.
                    uv = Vector3.Lerp(uv, plane.uvs[first + (i == 0 ? 1 : 2)], rootV);

                    // At the foot, the sprite's 0-2-3 triangle gets all its wind
                    // from corner 2, weighted by the height of the chosen row.
                    vertex = plane.verts[first + 2];
                    exposure = sways ? rootV * plane.colors[first + 2].a / 255f : 0f;
                }

                mesh.verts.Add(new Vector3(rootX, top ? height : bottom, rootZ));
                mesh.uvs.Add(quad.MapUV(uv, across));
                mesh.uvsChannelTwo.Add(new Vector3(vertex.x, vertex.z, exposure));
            }
            ShadowPlane.AddQuad(mesh);
            return true;
        }

        private static Material GetMaterial(ShaderDef def, in ShadowPlane quad, bool sways)
        {
            var material = quad.MaterialFor(def);
            if (material == null)
                return null;

            // Copy the current phase even on pause, then let WindManager update
            // each shared atlas material once per tick.
            if (sways && windMaterials.Add(material))
            {
                material.SetFloat(ShaderPropertyIDs.SwayHead, quad.Sprite.GetFloat(ShaderPropertyIDs.SwayHead));
                WindManager.Notify_PlantMaterialCreated(material);
            }
            return material;
        }

        internal static void StopWind()
        {
            // RimWorld exposes registration only. Remove just our materials
            // so WindManager stops updating them when trees are switched off.
            if (AccessTools.Field(typeof(WindManager), "plantMaterials")?.GetValue(null) is List<Material> materials)
                materials.RemoveAll(windMaterials.Contains);
            windMaterials.Clear();
        }
    }
}
