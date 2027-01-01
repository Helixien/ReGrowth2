using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    internal static class BoulderShadow
    {
        private const float ShadowHeightMultiplier = 0.25f;

        internal static void Print(SectionLayer layer, Material material, float fillPercent)
        {
            float height = fillPercent * ShadowHeightMultiplier;
            if (!ShadowPlane.TryGet(layer, material, out var quad))
                return;
            var sprite = quad.Mesh;
            int first = quad.First;
            var right = sprite.verts[first + 3] - sprite.verts[first];
            var up = sprite.verts[first + 1] - sprite.verts[first];
            var a = quad.MapUV(sprite.uvs[first], 0f);
            var b = quad.MapUV(sprite.uvs[first + 2], 0f);
            var span = b - a;
            float determinant = right.x * up.z - right.z * up.x;
            if (span.x < 0f)
                right = -right;
            if (determinant * span.x * span.y < 0f)
                height = -height;

            var mesh = layer.GetSubMesh(quad.MaterialFor(ShadowDefOf.RG_BoulderShadow));
            var middle = (a + b) * 0.5f;
            for (int i = first; i < first + 4; i++)
            {
                var vertex = sprite.verts[i];
                mesh.verts.Add(new Vector3(vertex.x, height, vertex.z));
                mesh.uvs.Add(quad.MapUV(sprite.uvs[i], right.x));
                mesh.uvsChannelTwo.Add(new Vector3(middle.x, middle.y, right.z));
            }
            ShadowPlane.AddQuad(mesh);
        }
    }
}
