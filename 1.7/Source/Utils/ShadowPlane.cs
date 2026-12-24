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
        private readonly Texture2D texture;
        private readonly Vector2 offset;
        private readonly Vector2 scale;

        private ShadowPlane(MapDrawLayer layer, LayerSubMesh mesh, Material sprite, Texture2D texture)
        {
            Layer = layer;
            Mesh = mesh;
            First = mesh.verts.Count - 4;
            Sprite = sprite;
            this.texture = texture;
            offset = sprite.mainTextureOffset;
            scale = sprite.mainTextureScale;
        }

        internal static bool TryGet(MapDrawLayer layer, Material sprite, out ShadowPlane plane)
        {
            plane = default;
            if (sprite.mainTexture is not Texture2D texture)
                return false;
            var mesh = layer.GetSubMesh(sprite);
            if (mesh.verts.Count < 4 || mesh.uvs.Count != mesh.verts.Count)
                return false;
            plane = new ShadowPlane(layer, mesh, sprite, texture);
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

        internal bool PrintBoulder(float height)
        {
            if (height <= 0f)
                return false;

            // Both boulder sizes use square world quads. Their textures can be
            // rectangular. Recover the world direction of increasing texture U.
            var right = Mesh.verts[First + 3] - Mesh.verts[First];
            var up = Mesh.verts[First + 1] - Mesh.verts[First];
            var a = Mesh.uvs[First];
            var b = Mesh.uvs[First + 2];
            var span = new Vector2((b.x - a.x) * scale.x, (b.y - a.y) * scale.y);
            float determinant = right.x * up.z - right.z * up.x;
            if (span.x == 0f || span.y == 0f || Mathf.Abs(determinant) < 0.00001f)
                return false;
            if (span.x < 0f)
                right = -right;
            if (determinant * span.x * span.y < 0f)
                height = -height;

            var material = MaterialFor(ShadowDefOf.RG_BoulderShadow);
            if (material == null)
                return false;
            var mesh = Layer.GetSubMesh(material);
            var middle = offset + new Vector2(a.x * scale.x, a.y * scale.y) + span * 0.5f;
            for (int i = First; i < First + 4; i++)
            {
                var vertex = Mesh.verts[i];
                mesh.verts.Add(new Vector3(vertex.x, height, vertex.z));
                mesh.uvs.Add(MapUV(Mesh.uvs[i], right.x));
                mesh.uvsChannelTwo.Add(new Vector3(middle.x, middle.y, right.z));
            }
            AddQuad(mesh);
            return true;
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
