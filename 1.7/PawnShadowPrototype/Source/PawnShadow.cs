using RimWorld;
using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    internal sealed class PawnShadow
    {
        private const float AdultWidth = 1.5f;
        private const float AlphaCutoff = 0.1f; // CutoutSkin
        private const int MaxSegments = 32;
        private static readonly Dictionary<(BodyTypeDef, float), PawnShadow> shadows = new();
        private static Vector2 lastDirection;
        private static Quaternion rotation = Quaternion.identity;

        public readonly Mesh Mesh;
        public readonly Vector2 Foot;

        private PawnShadow(Mesh mesh, Vector2 foot)
        {
            Mesh = mesh;
            Foot = foot;
        }

        public static PawnShadow Get(BodyTypeDef type, ShadowData data)
        {
            var key = (type, data.volume.y);
            if (!shadows.TryGetValue(key, out var shadow))
            {
                shadow = Build(type, data.volume.y);
                shadows.Add(key, shadow);
            }
            return shadow;
        }

        // Keep the width perpendicular to the same sun vector that SunShadowFade
        // uses for projection. All pawns share this rotation until the sun moves.
        public static Quaternion CastRotation()
        {
            var sun = Shader.GetGlobalVector(ShaderPropertyIDs.MapSunLightDirection);
            var direction = new Vector2(sun.x, sun.z);
            if (direction != lastDirection)
            {
                lastDirection = direction;
                rotation = direction.sqrMagnitude > 0.000001f
                    ? Quaternion.LookRotation(new Vector3(sun.x, 0f, sun.z))
                    : Quaternion.identity;
            }
            return rotation;
        }

        private static PawnShadow Build(BodyTypeDef type, float height)
        {
            // Read only the body type's base artwork. The rendered pawn atlas
            // already includes the head, clothing, gear and other overlays.
            string path = type.bodyNakedGraphicPath;
            if (string.IsNullOrEmpty(path) || height <= 0f)
                return null;
            var texture = ContentFinder<Texture2D>.Get(path + "_south", false)
                ?? ContentFinder<Texture2D>.Get(path, false)
                ?? ContentFinder<Texture2D>.Get(path + "_north", false)
                ?? ContentFinder<Texture2D>.Get(path + "_east", false);
            if (texture == null)
                return null;

            int mip = 0;
            int w = texture.width;
            int h = texture.height;
            while (mip + 1 < texture.mipmapCount && Math.Min(w, h) > 256)
            {
                w >>= 1;
                h >>= 1;
                mip++;
            }
            if (w < 2 || h < 2)
                return null;

            Color[] pixels;
            try
            {
                pixels = texture.GetPixels(0, 0, w, h, mip);
            }
            catch (Exception ex) when (ex is InvalidOperationException or IndexOutOfRangeException)
            {
                // Some texture loaders release CPU pixels. Keep the original shadow.
                return null;
            }

            int bottom = Array.FindIndex(pixels, p => p.a >= AlphaCutoff);
            int top = Array.FindLastIndex(pixels, p => p.a >= AlphaCutoff);
            if (bottom < 0 || top / w <= bottom / w)
                return null;
            bottom /= w;
            top /= w;

            // Baby and Child share the same texture on different sized body meshes.
            float width = type == BodyTypeDefOf.Baby ? LifeStageDefOf.HumanlikeBaby?.bodyWidth ?? AdultWidth
                : type == BodyTypeDefOf.Child ? LifeStageDefOf.HumanlikeChild?.bodyWidth ?? AdultWidth
                : AdultWidth;
            float castHeight = Mathf.Clamp01(height * width / AdultWidth);
            int segments = Math.Min(MaxSegments, top - bottom);
            var vertices = new Vector3[(segments + 1) * 2];
            var colors = new Color32[vertices.Length];
            var triangles = new int[segments * 6];
            var foot = Vector2.zero;

            // Trace the two outer edges of the torso from the ground to the neck.
            // SunShadowFade reads red as fade amount and alpha as projected height.
            for (int i = 0; i <= segments; i++)
            {
                float t = (float)i / segments;
                int row = bottom + Mathf.RoundToInt((top - bottom) * t);
                int left = 0;
                int right = w - 1;
                while (left < w && pixels[row * w + left].a < AlphaCutoff)
                    left++;
                if (left == w)
                    return null;
                while (pixels[row * w + right].a < AlphaCutoff)
                    right--;

                float xMin = ((float)left / w - 0.5f) * width;
                float xMax = ((right + 1f) / w - 0.5f) * width;
                if (i == 0)
                    foot = new Vector2((xMin + xMax) * 0.5f, ((bottom + 0.5f) / h - 0.5f) * width);

                int v = i * 2;
                vertices[v] = new Vector3(xMin - foot.x, 0f, 0f);
                vertices[v + 1] = new Vector3(xMax - foot.x, 0f, 0f);
                colors[v] = colors[v + 1] = new Color32((byte)(255f * t), 0, 0, (byte)(255f * castHeight * t));
                if (i == 0)
                    continue;

                int j = (i - 1) * 6;
                triangles[j] = v - 2;
                triangles[j + 1] = v;
                triangles[j + 2] = v + 1;
                triangles[j + 3] = v - 2;
                triangles[j + 4] = v + 1;
                triangles[j + 5] = v - 1;
            }

            var mesh = new Mesh
            {
                name = "ReGrowth pawn shadow " + type.defName,
                vertices = vertices,
                colors32 = colors,
                triangles = triangles,
                // Match MeshMakerShadows. The GPU projects beyond the CPU vertices.
                bounds = new Bounds(Vector3.zero, Vector3.one * 1000f)
            };
            return new PawnShadow(mesh, foot);
        }
    }
}
