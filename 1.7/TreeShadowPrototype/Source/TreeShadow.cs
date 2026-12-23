using RimWorld;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    internal static class TreeShadow
    {
        // TreeBase uses 0.35 as the cast height before growth scaling.
        private const float DefaultHeight = 0.35f;
        private static readonly HashSet<Material> windMaterials = new();

        public static bool TryPrint(MapDrawLayer layer, Plant plant, Vector2 size, Material sprite, Material source,
            bool maskOnly)
        {
            if (sprite.mainTexture is not Texture2D texture || size.x <= 0f || size.y <= 0f)
                return false;

            // PrintPlane just appended the four corners of the selected tree variant.
            var plane = layer.GetSubMesh(sprite);
            int first = plane.verts.Count - 4;
            if (first < 0 || plane.uvs.Count != plane.verts.Count || plane.colors.Count != plane.verts.Count)
                return false;

            // Protect the full sprite, even for snow overlays and trees with no cast height.
            // Depth testing keeps foreground objects eligible to receive shadows.
            bool sways = sprite.HasProperty(ShaderPropertyIDs.SwayHead);
            var mask = GetMaterial(TreeShadowDefOf.RG_TreeShadowMask, texture, sprite, sways);
            if (mask == null)
                return false;
            var offset = sprite.mainTextureOffset;
            var tiling = sprite.mainTextureScale;
            var silhouette = layer.GetSubMesh(mask);
            for (int i = first; i < first + 4; i++)
            {
                var uv = plane.uvs[i];
                silhouette.verts.Add(plane.verts[i]);
                silhouette.uvs.Add(new Vector3(offset.x + uv.x * tiling.x, offset.y + uv.y * tiling.y, uv.z));
                silhouette.colors.Add(sways ? plane.colors[i] : default);
            }
            AddQuad(silhouette);
            if (maskOnly)
                return false;

            var data = plant.def.graphicData.shadowData;
            float scale = plant.def.plant.visualSizeRange.LerpThroughRange(plant.Growth);
            float height = Mathf.Clamp01((data?.volume.y ?? DefaultHeight) * scale);
            if (height <= 0f)
                return false;

            var material = GetMaterial(TreeShadowDefOf.RG_TreeShadow, texture, sprite, sways);
            if (material == null)
                return false;

            // Use the actual printed corners and UV order, including mirrored atlas tiles.
            var boreal = BorealTreeShadowAnchor.Get(plant.def, source);
            var anchor = boreal ?? TreeShadowAnchor.Get(source);
            float rootU = anchor?.x ?? (0.5f + (data?.offset.x ?? 0f) * scale / size.x);
            float rootV = anchor?.y ?? (data?.offset.z < 0f
                ? Mathf.Clamp(0.5f + data.offset.z * scale / size.y, 0f, 0.25f)
                : 0f);
            if (plane.uvs[first].x > plane.uvs[first + 3].x)
                rootU = 1f - rootU;
            var origin = plane.verts[first];
            float rootX = origin.x + rootU * (plane.verts[first + 3].x - origin.x);
            float rootZ = origin.z + rootV * (plane.verts[first + 1].z - origin.z);
            float bottom = boreal.HasValue ? 0f : -height * rootV / (1f - rootV);
            var mesh = layer.GetSubMesh(material);

            for (int i = 0; i < 4; i++)
            {
                bool top = i == 1 || i == 2;
                bool cropped = !top && boreal.HasValue;
                var vertex = plane.verts[first + i];
                var uv = plane.uvs[first + i];
                float across = vertex.x - rootX;
                float exposure = sways ? plane.colors[first + i].a / 255f : 0f;
                if (cropped)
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
                mesh.uvs.Add(new Vector3(offset.x + uv.x * tiling.x, offset.y + uv.y * tiling.y, across));
                mesh.uvsChannelTwo.Add(new Vector3(vertex.x, vertex.z, exposure));
            }
            AddQuad(mesh);
            return true;
        }

        private static Material GetMaterial(ShaderDef def, Texture2D texture, Material sprite, bool sways)
        {
            var shader = def?.Shader;
            if (shader?.isSupported != true)
                return null;
            var material = MaterialPool.MatFrom(texture, shader, Color.white);
            if (material == null || material.shader != shader)
                return null;

            // Copy the current phase even on pause, then let WindManager update
            // each shared atlas material once per tick.
            if (sways && windMaterials.Add(material))
            {
                material.SetFloat(ShaderPropertyIDs.SwayHead, sprite.GetFloat(ShaderPropertyIDs.SwayHead));
                WindManager.Notify_PlantMaterialCreated(material);
            }
            return material;
        }

        private static void AddQuad(LayerSubMesh mesh)
        {
            int start = mesh.verts.Count - 4;
            mesh.tris.Add(start);
            mesh.tris.Add(start + 1);
            mesh.tris.Add(start + 2);
            mesh.tris.Add(start);
            mesh.tris.Add(start + 2);
            mesh.tris.Add(start + 3);
        }
    }
}
