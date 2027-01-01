using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    internal sealed class BuildingShadowMask
    {
        internal readonly record struct Part(ShadowOutline Outline, float Strength, float StartHeight, float EndHeight);

        private const int StrengthSteps = 20;
        private const int DepthSteps = 8;
        private const int GrayscaleBands = StrengthSteps * DepthSteps;
        private const int StraightBands = GrayscaleBands + DepthSteps;
        private const int OffsetSteps = 16;
        private const byte WirePair = byte.MaxValue;
        private static readonly Vector2[] directions = [Vector2.right, Vector2.left, Vector2.up, Vector2.down];
        private static readonly Dictionary<string, BuildingShadowMask> masks = new();
        private readonly Dictionary<Rect, Part[]> tiles = new();
        private readonly byte[] bands;
        private readonly int width;
        private readonly int height;

        private BuildingShadowMask(string path)
        {
            var texture = ContentFinder<Texture2D>.Get(path, false);
            var pixels = ShadowPixels.ReadShadowMask(texture, out width, out height);
            if (pixels == null)
            {
                Log.Warning($"[ReGrowth] Could not read building shadow mask '{path}'. Using shadowStrength.");
                return;
            }

            bands = new byte[pixels.Length];
            for (int i = 0; i < pixels.Length; i++)
                bands[i] = BandFor(pixels[i]);
        }

        private static byte BandFor(Color pixel)
        {
            // Opaque cyan marks two thin, suspended wires sharing one footprint.
            if (pixel.r < 0.1f && pixel.g > 0.9f && pixel.b > 0.9f && pixel.a > 0.9f)
                return WirePair;

            // Green/yellow lean right/left, blue/magenta lean up/down in the mask.
            // Alpha moves the top by up to a quarter of the tile in 1/64 increments.
            if (Mathf.Abs(pixel.g - pixel.b) > 0.9f && (pixel.r < 0.1f || pixel.r > 0.9f))
            {
                int direction = (pixel.b > pixel.g ? 2 : 0) + (pixel.r > 0.5f ? 1 : 0);
                int offset = Mathf.RoundToInt(Mathf.Clamp01(pixel.a) * OffsetSteps);
                return offset == 0 ? (byte)0 : (byte)(StraightBands + direction * OffsetSteps + offset);
            }

            // Grayscale sets strength, with alpha measuring depth from the top.
            // Solid red marks a full-strength sill, with alpha measuring height from the ground.
            int strength = Mathf.RoundToInt(Mathf.Clamp01(pixel.r) * StrengthSteps);
            int depth = Mathf.RoundToInt(Mathf.Clamp01(pixel.a) * DepthSteps);
            if (strength == 0 || depth == 0)
                return 0;
            bool sill = strength == StrengthSteps && pixel.g < 0.1f && pixel.b < 0.1f;
            return (byte)((sill ? GrayscaleBands : (strength - 1) * DepthSteps) + depth);
        }

        internal static Part[] ForMaterial(string path, Material material)
        {
            if (string.IsNullOrEmpty(path) || !ShadowPixels.TryGetRegion(material, out _, out var uv))
                return null;
            if (!masks.TryGetValue(path, out var mask))
                masks.Add(path, mask = new BuildingShadowMask(path));
            if (mask.bands == null)
                return null;
            if (!mask.tiles.TryGetValue(uv, out var parts))
                mask.tiles.Add(uv, parts = mask.TraceTile(uv));
            return parts;
        }

        private Part[] TraceTile(Rect uv)
        {
            int size = Math.Clamp(Mathf.RoundToInt(Math.Max(width * uv.width, height * uv.height)), 8, 128);
            var tile = new byte[size * size];
            Span<bool> used = stackalloc bool[byte.MaxValue + 1];
            used.Clear();
            for (int y = 0; y < size; y++)
            {
                int row = Math.Min(height - 1, (int)((uv.y + (y + 0.5f) * uv.height / size) * height));
                for (int x = 0; x < size; x++)
                {
                    int column = Math.Min(width - 1, (int)((uv.x + (x + 0.5f) * uv.width / size) * width));
                    byte band = bands[row * width + column];
                    tile[y * size + x] = band;
                    used[band] = true;
                }
            }

            var parts = new List<Part>();
            var solid = new bool[tile.Length];
            for (int band = used.Length - 1; band > 0; band--)
            {
                if (!used[band])
                    continue;
                for (int i = 0; i < tile.Length; i++)
                    solid[i] = tile[i] == band;
                if (ShadowOutline.Trace(solid, size) is not { } outline)
                    continue;
                if (band == WirePair)
                {
                    // StartHeight is relative to each projected end. Both wires span 1/16 of the post.
                    parts.Add(new Part(outline, 1f, 3f / 4f, 4f / 16f));
                    parts.Add(new Part(outline, 1f, 10f / 11f, 11f / 16f));
                    continue;
                }
                if (band > StraightBands)
                {
                    int index = band - StraightBands - 1;
                    var direction = directions[index / OffsetSteps];
                    float offset = (1 + index % OffsetSteps) * (0.25f / OffsetSteps);
                    parts.Add(new Part(outline.WithTopOffset(direction * offset), 1f, 0f, 1f));
                    continue;
                }
                float depth = (1 + (band - 1) % DepthSteps) / (float)DepthSteps;
                if (band > GrayscaleBands)
                    parts.Add(new Part(outline, 1f, 0f, depth));
                else
                    parts.Add(new Part(outline, (1 + (band - 1) / DepthSteps) / (float)StrengthSteps, 1f - depth, 1f));
            }
            return parts.ToArray();
        }
    }
}
