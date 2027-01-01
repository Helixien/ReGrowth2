using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    internal readonly struct ShadowPlane
    {
        internal readonly LayerSubMesh Mesh;
        internal readonly int First;
        private readonly Texture2D texture;
        private readonly Rect region;

        private ShadowPlane(LayerSubMesh mesh, Texture2D texture, Rect region)
        {
            Mesh = mesh;
            First = mesh.verts.Count - 4;
            this.texture = texture;
            this.region = region;
        }

        internal static bool TryGet(SectionLayer layer, Material sprite, out ShadowPlane plane)
        {
            plane = default;
            if (!ShadowPixels.TryGetRegion(sprite, out var texture, out var region))
                return false;
            var mesh = layer.GetSubMesh(sprite);
            if (mesh.verts.Count < 4 || mesh.uvs.Count != mesh.verts.Count)
                return false;
            plane = new ShadowPlane(mesh, texture, region);
            return true;
        }

        internal static bool TryGet(Mesh spriteMesh, Material sprite, out ShadowPlane plane)
        {
            plane = default;
            if (spriteMesh == null || spriteMesh.vertexCount != 4
                || !ShadowPixels.TryGetRegion(sprite, out var texture, out var region))
                return false;
            var vertices = spriteMesh.vertices;
            var uvs = spriteMesh.uv;
            if (vertices is not { Length: 4 } || uvs is not { Length: 4 })
                return false;
            var mesh = new LayerSubMesh(spriteMesh, sprite);
            var colors = spriteMesh.colors32;
            for (int i = 0; i < 4; i++)
            {
                mesh.verts.Add(vertices[i]);
                mesh.uvs.Add(uvs[i]);
                mesh.colors.Add(colors is { Length: 4 } ? colors[i] : new Color32(255, 255, 255, 255));
            }
            plane = new ShadowPlane(mesh, texture, region);
            return true;
        }

        internal Vector3 MapUV(Vector3 uv, float z) =>
            new(region.x + uv.x * region.width, region.y + uv.y * region.height, z);

        internal Material MaterialFor(ShaderDef def) =>
            MaterialPool.MatFrom(texture, def.Shader, Color.white);

        internal static void AddQuad(LayerSubMesh mesh)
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
