using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    internal static class BoulderShadow
    {
        internal static bool TryPrint(MapDrawLayer layer, Material sprite, float height)
        {
            var shader = TreeShadowDefOf.RG_BoulderShadow?.Shader;
            if (height <= 0f || shader?.isSupported != true || sprite.mainTexture is not Texture2D texture)
                return false;

            var plane = layer.GetSubMesh(sprite);
            int first = plane.verts.Count - 4;
            if (first < 0 || plane.uvs.Count != plane.verts.Count)
                return false;

            // Both boulder sizes use square world quads. Their textures can be
            // rectangular. Recover the world direction of increasing texture U.
            var right = plane.verts[first + 3] - plane.verts[first];
            var up = plane.verts[first + 1] - plane.verts[first];
            var scale = sprite.mainTextureScale;
            var offset = sprite.mainTextureOffset;
            var a = plane.uvs[first];
            var b = plane.uvs[first + 2];
            var span = new Vector2((b.x - a.x) * scale.x, (b.y - a.y) * scale.y);
            float determinant = right.x * up.z - right.z * up.x;
            if (span.x == 0f || span.y == 0f || Mathf.Abs(determinant) < 0.00001f)
                return false;
            if (span.x < 0f)
                right = -right;
            if (determinant * span.x * span.y < 0f)
                height = -height;

            var material = MaterialPool.MatFrom(texture, shader, Color.white);
            if (material == null || material.shader != shader)
                return false;
            var mesh = layer.GetSubMesh(material);
            int start = mesh.verts.Count;
            var middle = offset + new Vector2(a.x * scale.x, a.y * scale.y) + span * 0.5f;
            for (int i = first; i < first + 4; i++)
            {
                var vertex = plane.verts[i];
                var uv = plane.uvs[i];
                mesh.verts.Add(new Vector3(vertex.x, height, vertex.z));
                mesh.uvs.Add(new Vector3(offset.x + uv.x * scale.x, offset.y + uv.y * scale.y, right.x));
                mesh.uvsChannelTwo.Add(new Vector3(middle.x, middle.y, right.z));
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
