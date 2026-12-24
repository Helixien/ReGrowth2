using UnityEngine;

namespace ReGrowthCore
{
    internal static class BoulderShadow
    {
        internal static void Print(in ShadowPlane quad, float height)
        {
            bool cast = TryPrint(quad, Mathf.Clamp01(height));
            ShadowProfiler.Building?.RecordBuild(ShadowSystem.Boulders, quad.Started, cast, !cast);
        }

        private static bool TryPrint(in ShadowPlane quad, float height)
        {
            if (height <= 0f)
                return false;

            // Both boulder sizes use square world quads. Their textures can be
            // rectangular. Recover the world direction of increasing texture U.
            var sprite = quad.Mesh;
            int first = quad.First;
            var right = sprite.verts[first + 3] - sprite.verts[first];
            var up = sprite.verts[first + 1] - sprite.verts[first];
            var a = quad.MapUV(sprite.uvs[first], 0f);
            var b = quad.MapUV(sprite.uvs[first + 2], 0f);
            var span = b - a;
            float determinant = right.x * up.z - right.z * up.x;
            if (span.x == 0f || span.y == 0f || Mathf.Abs(determinant) < 0.00001f)
                return false;
            if (span.x < 0f)
                right = -right;
            if (determinant * span.x * span.y < 0f)
                height = -height;

            var material = quad.MaterialFor(ShadowDefOf.RG_BoulderShadow);
            if (material == null)
                return false;
            var mesh = quad.Layer.GetSubMesh(material);
            var middle = (a + b) * 0.5f;
            for (int i = first; i < first + 4; i++)
            {
                var vertex = sprite.verts[i];
                mesh.verts.Add(new Vector3(vertex.x, height, vertex.z));
                mesh.uvs.Add(quad.MapUV(sprite.uvs[i], right.x));
                mesh.uvsChannelTwo.Add(new Vector3(middle.x, middle.y, right.z));
            }
            ShadowPlane.AddQuad(mesh);
            return true;
        }
    }
}
