using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    // Four corners of a printed or real-time sprite. Both shadow shaders
    // use the same atlas mapping and triangle winding.
    internal readonly struct ShadowPlane
    {
        internal readonly MapDrawLayer Layer;
        internal readonly LayerSubMesh Mesh;
        internal readonly int First;
        internal readonly Material Sprite;
        internal readonly ShadowSystem System;
        internal readonly long Started;
        private readonly Texture2D texture;
        private readonly Vector2 offset;
        private readonly Vector2 scale;

        private ShadowPlane(MapDrawLayer layer, LayerSubMesh mesh, Material sprite, Texture2D texture,
            ShadowSystem system, long started)
        {
            System = system;
            Started = started;
            Layer = layer;
            Mesh = mesh;
            First = mesh.verts.Count - 4;
            Sprite = sprite;
            this.texture = texture;
            offset = sprite.mainTextureOffset;
            scale = sprite.mainTextureScale;
        }

        internal static bool TryGet(MapDrawLayer layer, Material sprite, ShadowSystem system,
            long started, out ShadowPlane plane)
        {
            plane = default;
            if (sprite?.mainTexture is not Texture2D texture)
                return false;
            var mesh = layer.GetSubMesh(sprite);
            if (mesh.verts.Count < 4 || mesh.uvs.Count != mesh.verts.Count)
                return false;
            plane = new ShadowPlane(layer, mesh, sprite, texture, system, started);
            return true;
        }

        // Read a pooled sprite once, without changing its mesh or material.
        internal static bool TryGet(Mesh spriteMesh, Material sprite, out ShadowPlane plane, out Vector2 size)
        {
            plane = default;
            size = default;
            if (sprite?.mainTexture is not Texture2D texture || spriteMesh.vertexCount != 4
                || spriteMesh.uv is not { Length: 4 } uvs)
                return false;
            var vertices = spriteMesh.vertices;
            size = new Vector2(vertices[3].x - vertices[0].x, vertices[1].z - vertices[0].z);
            if (size.x <= 0f || size.y <= 0f || vertices[1].x != vertices[0].x || vertices[2].x != vertices[3].x
                || vertices[0].z != vertices[3].z || vertices[1].z != vertices[2].z)
                return false;

            var colors = spriteMesh.colors32;
            var mesh = new LayerSubMesh(spriteMesh, sprite, null);
            for (int i = 0; i < 4; i++)
            {
                mesh.verts.Add(vertices[i]);
                mesh.uvs.Add(uvs[i]);
                mesh.colors.Add(colors is { Length: 4 } ? colors[i] : new Color32(255, 255, 255, 255));
            }
            plane = new ShadowPlane(null, mesh, sprite, texture, ShadowSystem.TreePair, 0);
            return true;
        }

        internal Vector3 MapUV(Vector3 uv, float z) =>
            new(offset.x + uv.x * scale.x, offset.y + uv.y * scale.y, z);

        internal Material MaterialFor(ShaderDef def)
        {
            var shader = def?.Shader;
            if (shader?.isSupported != true)
                return null;
            var material = MaterialPool.MatFrom(texture, shader, Color.white);
            return material != null && material.shader == shader ? material : null;
        }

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
