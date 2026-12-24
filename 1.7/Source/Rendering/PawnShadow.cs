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
        private const int MaxSegments = 32;
        private const int MaxSpansPerRow = 64;
        private static readonly Dictionary<(BodyTypeDef, float), PawnShadow> shadows = new();
        private static readonly Dictionary<(Texture2D, Vector2, float, bool), PawnShadow> animals = new();
        private static Vector2 lastDirection;
        private static Quaternion rotation = Quaternion.identity;

        public readonly Mesh Mesh;
        public readonly Vector2 Foot;

        private PawnShadow(Mesh mesh, Vector2 foot)
        {
            Mesh = mesh;
            Foot = foot;
        }

        internal static bool TryGet(Pawn pawn, ShadowSystem system, Graphic_Shadow current, ShadowData data,
            out PawnShadow shadow, out Vector3 offset)
        {
            offset = Vector3.zero;
            shadow = null;
            if (system == ShadowSystem.Pawns)
            {
                // Humanlike pawns can have independent shadows for gear and other graphics.
                if (data == pawn.RaceProps.specialShadowData && pawn.story?.bodyType is { } type)
                    shadow = Get(type, data);
                return shadow != null;
            }

            // DrawShadowInternal passes North for every shadow. Use the actual body
            // selected by the render tree, including life stage, sex and alternate coats.
            var body = pawn.Drawer.renderer.BodyGraphic;
            if (body == null || data.volume.y <= 0f)
                return false;
            var bodyShadow = body.ShadowGraphic;
            // A few mods use only the race-level shadow. Leave extra shadow layers alone.
            if (bodyShadow != null ? bodyShadow != current : data != pawn.RaceProps.specialShadowData)
                return false;

            var facing = pawn.Rotation;
            var size = body.drawSize;
            if (size.x <= 0f || size.y <= 0f || body.MatAt(facing, pawn)?.mainTexture is not Texture2D texture
                || texture == BaseContent.BadTex)
                return false;

            // AnimalPart uses MeshPool.GetMeshSetForSize, whose west mesh flips the UVs.
            bool flip = facing == Rot4.West;
            float height = Mathf.Clamp01(data.volume.y);
            var key = (texture, size, height, flip);
            if (!animals.TryGetValue(key, out shadow))
            {
                shadow = Build(texture, size, height, animal: true, flip: flip);
                animals.Add(key, shadow);
            }
            offset = body.DrawOffset(facing);
            return shadow != null;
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

            // Baby and Child share the same texture on different sized body meshes.
            float width = type == BodyTypeDefOf.Baby ? LifeStageDefOf.HumanlikeBaby?.bodyWidth ?? AdultWidth
                : type == BodyTypeDefOf.Child ? LifeStageDefOf.HumanlikeChild?.bodyWidth ?? AdultWidth
                : AdultWidth;
            return Build(texture, new Vector2(width, width), Mathf.Clamp01(height * width / AdultWidth), animal: false);
        }

        private static PawnShadow Build(Texture2D texture, Vector2 size, float castHeight, bool animal, bool flip = false)
        {
            var pixels = ShadowPixels.ReadBody(texture, out int w, out int h);
            if (pixels == null || w < 2)
                return null;

            // Animal Cutout and CutoutComplex discard below 0.5. Human CutoutSkin uses 0.1.
            float cutoff = animal ? 0.5f : 0.1f;
            int bottom = Array.FindIndex(pixels, p => p.a >= cutoff);
            int top = Array.FindLastIndex(pixels, p => p.a >= cutoff);
            if (bottom < 0 || top / w <= bottom / w)
                return null;
            bottom /= w;
            top /= w;

            // Use the whole stance when one paw ends slightly lower than the others.
            int contact = animal ? (top - bottom) / 12 : 0;
            int left = w, right = 0;
            for (int i = bottom * w; i < (bottom + contact + 1) * w; i++)
            {
                if (pixels[i].a < cutoff)
                    continue;
                left = Math.Min(left, i % w);
                right = Math.Max(right, i % w + 1);
            }
            float anchor = (left + right) * 0.5f;
            var foot = new Vector2((anchor / w - 0.5f) * size.x * (flip ? -1f : 1f),
                ((bottom + 0.5f) / h - 0.5f) * size.y);

            int segments = Math.Min(MaxSegments, top - bottom);
            var vertices = new List<Vector3>((segments + 1) * 2);
            var colors = new List<Color32>(vertices.Capacity);
            var triangles = new List<int>(segments * 6);
            var previous = new List<Vector2>();
            var spans = new List<Vector2>();

            for (int i = 0; i <= segments; i++)
            {
                float t = (float)i / segments;
                int row = bottom + Mathf.RoundToInt((top - bottom) * t);
                spans.Clear();
                int x = 0;
                while (x < w)
                {
                    while (x < w && pixels[row * w + x].a < cutoff)
                        x++;
                    if (x == w)
                        break;
                    // Bound mesh size even for a noisy, high-resolution retexture.
                    if (animal && spans.Count == MaxSpansPerRow)
                        return null;
                    int start = x++;
                    while (x < w && pixels[row * w + x].a >= cutoff)
                        x++;
                    spans.Add(new Vector2(start, x));
                }

                // Preserve the original single strip for human torsos. For animals
                // keep gaps between legs, ears, horns and disconnected details.
                if (!animal)
                {
                    if (spans.Count == 0)
                        return null;
                    spans[0] = new Vector2(spans[0].x, spans[^1].y);
                    spans.RemoveRange(1, spans.Count - 1);
                }
                else if (i > 0 && !CanJoin(previous, spans))
                {
                    // End and restart strips halfway between samples when a gap
                    // opens or closes. Never stretch a triangle between limbs.
                    float halfway = (i - 0.5f) / segments;
                    AddRow(previous, halfway, true);
                    AddRow(spans, halfway, false);
                }

                AddRow(spans, t, i > 0);
                (previous, spans) = (spans, previous);
            }

            if (triangles.Count == 0)
                return null;
            var mesh = new Mesh { name = animal ? "ReGrowth animal shadow" : "ReGrowth pawn shadow" };
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            // Match MeshMakerShadows. The GPU projects beyond the CPU vertices.
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1000f);
            return new PawnShadow(mesh, foot);

            void AddRow(List<Vector2> runs, float t, bool connect)
            {
                // SunShadowFade reads red as fade amount and alpha as projected height.
                var color = new Color32((byte)(255f * t), 0, 0, (byte)(255f * castHeight * t));
                foreach (var run in runs)
                {
                    int v = vertices.Count;
                    float min = (run.x - anchor) * size.x / w;
                    float max = (run.y - anchor) * size.x / w;
                    vertices.Add(new Vector3(flip ? -max : min, 0f, 0f));
                    vertices.Add(new Vector3(flip ? -min : max, 0f, 0f));
                    colors.Add(color);
                    colors.Add(color);
                    if (!connect)
                        continue;

                    int last = v - runs.Count * 2;
                    triangles.Add(last);
                    triangles.Add(v);
                    triangles.Add(v + 1);
                    triangles.Add(last);
                    triangles.Add(v + 1);
                    triangles.Add(last + 1);
                }
            }
        }

        private static bool CanJoin(List<Vector2> previous, List<Vector2> current)
        {
            if (previous.Count != current.Count)
                return false;
            for (int i = 0; i < current.Count; i++)
                if (current[i].x >= previous[i].y || previous[i].x >= current[i].y)
                    return false;
            return true;
        }
    }
}
