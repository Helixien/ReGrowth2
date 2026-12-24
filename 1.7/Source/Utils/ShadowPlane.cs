using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    // One view of the four corners that Printer_Plane just appended. Both
    // shadow shaders use the same atlas mapping and triangle winding.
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
