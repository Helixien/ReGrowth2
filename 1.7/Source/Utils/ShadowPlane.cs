using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    internal readonly struct ShadowPlane
    {
        internal readonly LayerSubMesh Mesh;
        internal readonly int First;
        private readonly Vector2 offset;
        private readonly Vector2 scale;

        internal ShadowPlane(LayerSubMesh mesh)
        {
            Mesh = mesh;
            First = mesh.verts.Count - 4;
            offset = mesh.material.mainTextureOffset;
            scale = mesh.material.mainTextureScale;
        }

        internal static ShadowPlane FromSprite(Mesh spriteMesh, Material sprite)
        {
            var mesh = new LayerSubMesh(spriteMesh, sprite);
            var vertices = spriteMesh.vertices;
            var uvs = spriteMesh.uv;
            var colors = spriteMesh.colors32;
            for (int i = 0; i < 4; i++)
            {
                mesh.verts.Add(vertices[i]);
                mesh.uvs.Add(uvs[i]);
                mesh.colors.Add(colors.Length == 4 ? colors[i] : new Color32(255, 255, 255, 255));
            }
            return new ShadowPlane(mesh);
        }

        internal Vector3 MapUV(Vector3 uv, float z) =>
            new(offset.x + uv.x * scale.x, offset.y + uv.y * scale.y, z);

        internal Material MaterialFor(ShaderDef def) =>
            MaterialPool.MatFrom((Texture2D)Mesh.material.mainTexture, def.Shader, Color.white);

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
