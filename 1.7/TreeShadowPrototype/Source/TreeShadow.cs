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

        public static bool TryPrint(MapDrawLayer layer, Plant plant, Vector2 size, Material sprite, Material source)
        {
            var shader = TreeShadowDefOf.RG_TreeShadow?.Shader;
            if (shader?.isSupported != true || sprite.mainTexture is not Texture2D texture
                || size.x <= 0f || size.y <= 0f)
                return false;

            // PrintPlane just appended the four corners of the selected tree variant.
            var plane = layer.GetSubMesh(sprite);
            int first = plane.verts.Count - 4;
            if (first < 0 || plane.uvs.Count != plane.verts.Count || plane.colors.Count != plane.verts.Count)
                return false;

            var data = plant.def.graphicData.shadowData;
            float scale = plant.def.plant.visualSizeRange.LerpThroughRange(plant.Growth);
            float height = Mathf.Clamp01((data?.volume.y ?? DefaultHeight) * scale);
            if (height <= 0f)
                return false;

            var material = MaterialPool.MatFrom(texture, shader, Color.white);
            if (material == null || material.shader != shader)
                return false;

            // WindManager updates the shared material once per tick. Copy the
            // current phase immediately so newly printed trees also match on pause.
            bool sways = sprite.HasProperty(ShaderPropertyIDs.SwayHead);
            if (sways && windMaterials.Add(material))
            {
                material.SetFloat(ShaderPropertyIDs.SwayHead, sprite.GetFloat(ShaderPropertyIDs.SwayHead));
                WindManager.Notify_PlantMaterialCreated(material);
            }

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
            int start = mesh.verts.Count;
            var offset = sprite.mainTextureOffset;
            var tiling = sprite.mainTextureScale;

            // The mask needs the full printed sprite, including the part below a
            // calibrated trunk. Plant.Print uses a square quad and equal wind
            // exposure at both upper corners. Keep the signed span for mirroring.
            var span = plane.uvs[first + 2] - plane.uvs[first];
            var spriteInfo = new Vector3(span.x * tiling.x, span.y * tiling.y, size.x);
            byte topExposure = sways ? plane.colors[first + 2].a : (byte)0;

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
                // This unlit mesh uses its normal stream for sprite dimensions.
                // Colour carries the original corner, crop flag and canopy sway.
                mesh.normals.Add(spriteInfo);
                mesh.colors.Add(new Color32(i >= 2 ? (byte)255 : (byte)0, top ? (byte)255 : (byte)0,
                    cropped ? (byte)255 : (byte)0, topExposure));
            }

            mesh.tris.Add(start);
            mesh.tris.Add(start + 1);
            mesh.tris.Add(start + 2);
            mesh.tris.Add(start);
            mesh.tris.Add(start + 2);
            mesh.tris.Add(start + 3);
            return true;
        }
    }
}
