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

        public static bool TryPrint(MapDrawLayer layer, Plant plant, Vector3 center, Vector2 size,
            Material sprite, bool flip, Material source)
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

            // Project around the visible foot of this sprite. The original shadow
            // offset is only an approximation for textures we cannot read.
            float halfWidth = size.x * 0.5f;
            var anchor = TreeShadowAnchor.Get(source);
            float rootX = anchor.HasValue ? (anchor.Value.x - 0.5f) * size.x : (data?.offset.x ?? 0f) * scale;
            float rootV = anchor?.y ?? (data?.offset.z < 0f
                ? Mathf.Clamp(0.5f + data.offset.z * scale / size.y, 0f, 0.25f)
                : 0f);
            if (flip)
                rootX = -rootX;
            float rootZ = center.z + (rootV - 0.5f) * size.y;
            float bottom = -height * rootV / (1f - rootV);
            var mesh = layer.GetSubMesh(material);
            int start = mesh.verts.Count;
            var offset = sprite.mainTextureOffset;
            var tiling = sprite.mainTextureScale;

            for (int i = 0; i < 4; i++)
            {
                bool top = i == 1 || i == 2;
                var vertex = plane.verts[first + i];
                var uv = plane.uvs[first + i];
                float across = (i >= 2 ? halfWidth : -halfWidth) - rootX;
                // Position.y stores signed cast height and UV.z stores distance across the trunk.
                mesh.verts.Add(new Vector3(center.x + rootX, top ? height : bottom, rootZ));
                mesh.uvs.Add(new Vector3(offset.x + uv.x * tiling.x, offset.y + uv.y * tiling.y, across));

                // PlantWindSway uses the original sprite position and vertex alpha.
                float exposure = sways ? plane.colors[first + i].a / 255f : 0f;
                mesh.uvsChannelTwo.Add(new Vector3(vertex.x, vertex.z, exposure));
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
