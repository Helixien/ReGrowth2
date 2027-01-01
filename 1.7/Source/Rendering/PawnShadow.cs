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
        private const float AlphaCutoff = 0.1f;
        private const int MaxSegments = 32;
        private static readonly Dictionary<(BodyTypeDef, float, float), PawnShadow> shadows = [];

        internal readonly Mesh Mesh;
        internal readonly Vector2 Foot;

        private PawnShadow(Mesh mesh, Vector2 foot)
        {
            Mesh = mesh;
            Foot = foot;
        }

        internal static PawnShadow Get(Pawn pawn, float height)
        {
            var type = pawn.story?.bodyType;
            if (string.IsNullOrEmpty(type?.bodyNakedGraphicPath) || height <= 0f)
                return null;
            var key = (type, HumanlikeMeshPoolUtility.HumanlikeBodyWidthForPawn(pawn), height);
            if (!shadows.TryGetValue(key, out var shadow))
            {
                shadow = Build(type, key.Item2, height);
                shadows.Add(key, shadow);
            }
            return shadow;
        }

        internal static Quaternion CastRotation()
        {
            var sun = Shader.GetGlobalVector(ShaderPropertyIDs.MapSunLightDirection);
            return Quaternion.AngleAxis(Mathf.Atan2(sun.x, sun.z) * Mathf.Rad2Deg, Vector3.up);
        }

        private static PawnShadow Build(BodyTypeDef type, float width, float height)
        {
            var material = GraphicDatabase.Get<Graphic_Multi>(type.bodyNakedGraphicPath, ShaderDatabase.CutoutSkin)?.MatSouth;
            if (!ShadowPixels.TryGetRegion(material, out var texture, out var region))
                return null;
            var pixels = ShadowPixels.ReadBody(texture, region, out int w, out int h);
            if (pixels == null || w < 2)
                return null;

            int bottom = Array.FindIndex(pixels, Solid) / w;
            int top = Array.FindLastIndex(pixels, Solid) / w;
            if (top <= bottom)
                return null;

            float castHeight = Mathf.Clamp01(height * width / AdultWidth);
            int segments = Math.Min(MaxSegments, top - bottom);
            var vertices = new List<Vector3>();
            var colors = new List<Color32>();
            var triangles = new List<int>();
            var foot = Vector2.zero;
            for (int i = 0; i <= segments; i++)
            {
                float t = (float)i / segments;
                int row = (bottom + Mathf.RoundToInt((top - bottom) * t)) * w;
                int left = Array.FindIndex(pixels, row, w, Solid);
                if (left < 0)
                    continue;
                int right = Array.FindLastIndex(pixels, row + w - 1, w, Solid);

                float xMin = ((float)(left - row) / w - 0.5f) * width;
                float xMax = ((right - row + 1f) / w - 0.5f) * width;
                if (i == 0)
                    foot = new Vector2((xMin + xMax) * 0.5f, ((bottom + 0.5f) / h - 0.5f) * width);

                int v = vertices.Count;
                vertices.Add(new Vector3(xMin - foot.x, 0f, 0f));
                vertices.Add(new Vector3(xMax - foot.x, 0f, 0f));
                var color = new Color32((byte)(255f * t), 0, 0, (byte)(255f * castHeight * t));
                colors.Add(color);
                colors.Add(color);
                if (i > 0)
                    triangles.AddRange([v - 2, v, v + 1, v - 2, v + 1, v - 1]);
            }

            var mesh = new Mesh
            {
                name = "ReGrowth pawn shadow " + type.defName,
                vertices = vertices.ToArray(),
                colors32 = colors.ToArray(),
                triangles = triangles.ToArray(),
                bounds = new Bounds(Vector3.zero, Vector3.one * 1000f)
            };
            return new PawnShadow(mesh, foot);
        }

        private static bool Solid(Color pixel) => pixel.a >= AlphaCutoff;
    }
}
