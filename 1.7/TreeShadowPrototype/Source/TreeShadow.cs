using RimWorld;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    internal static class TreeShadow
    {
        // TreeBase uses 0.35 as the cast height before growth scaling.
        private const float DefaultHeight = 0.35f;

        public static bool TryPrint(MapDrawLayer layer, Plant plant, Vector3 center, Vector2 size,
            Material sprite, bool flip, Vector2[] uvs)
        {
            var shader = TreeShadowDefOf.RG_TreeShadow?.Shader;
            if (shader?.isSupported != true || sprite.mainTexture is not Texture2D texture
                || size.x <= 0f || size.y <= 0f || (uvs != null && uvs.Length < 4))
                return false;

            var data = plant.def.graphicData.shadowData;
            float scale = plant.def.plant.visualSizeRange.LerpThroughRange(plant.Growth);
            float height = Mathf.Clamp01((data?.volume.y ?? DefaultHeight) * scale);
            if (height <= 0f)
                return false;

            var material = MaterialPool.MatFrom(texture, shader, Color.white);
            if (material == null || material.shader != shader)
                return false;

            // The game's tree offsets locate the trunk inside the padded sprite.
            // Mirror the horizontal offset along with the actual plant variant.
            float halfWidth = size.x * 0.5f;
            float rootX = (data?.offset.x ?? 0f) * scale * (flip ? -1f : 1f);
            float rootV = data != null && data.offset.z < 0f
                ? Mathf.Clamp(0.5f + data.offset.z * scale / size.y, 0f, 0.25f)
                : 0f;
            float rootZ = center.z + (rootV - 0.5f) * size.y;
            float bottom = -height * rootV / (1f - rootV);
            var mesh = layer.GetSubMesh(material);
            int start = mesh.verts.Count;
            var offset = sprite.mainTextureOffset;
            var tiling = sprite.mainTextureScale;

            // Packed UVs already include flipping. For unpacked sprites use the
            // same bottom-left, top-left, top-right, bottom-right order as PrintPlane.
            for (int i = 0; i < 4; i++)
            {
                bool right = i >= 2;
                bool top = i == 1 || i == 2;
                var uv = uvs != null ? uvs[i] : new Vector2(right != flip ? 1f : 0f, top ? 1f : 0f);
                float across = (right ? halfWidth : -halfWidth) - rootX;
                // Position.y stores signed cast height and UV.z stores distance across the trunk.
                mesh.verts.Add(new Vector3(center.x + rootX, top ? height : bottom, rootZ));
                mesh.uvs.Add(new Vector3(offset.x + uv.x * tiling.x, offset.y + uv.y * tiling.y, across));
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
