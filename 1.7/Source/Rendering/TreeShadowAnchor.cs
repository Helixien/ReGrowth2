using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace ReGrowthCore
{
    // A named entry matches one source sprite. Omit sprite for a shared anchor,
    // or omit size to express the position in normalized bottom-left coordinates.
    public sealed class TreeShadowAnchor
    {
        public string texPath;
        public string sprite;
        public Vector2? size;
        public Vector2 position = new(-1f, -1f);

        internal bool Valid
        {
            get
            {
                var dimensions = size ?? Vector2.one;
                return float.IsFinite(dimensions.x) && float.IsFinite(dimensions.y)
                    && dimensions.x > 0f && dimensions.y > 0f
                    && position.x >= 0f && position.x <= dimensions.x
                    && position.y >= 0f && position.y < dimensions.y;
            }
        }

        // Same cutoff as CutoutPlant. Keep only the result for each source region.
        private const float AlphaCutoff = 0.35f;
        private readonly record struct Trunk(Vector2? Point, float Width);
        private static readonly ConditionalWeakTable<Texture2D, Dictionary<(Rect, Vector2?), Trunk>> trunks = new();

        internal static Vector2? Resolve(ShadowExtensionPlants extension, string path, Material source,
            bool contact, out bool crop, out float trunkWidth)
        {
            crop = extension?.ShadowAnchor is { Count: > 0 };
            trunkWidth = 0f;
            Vector2? fallback = crop ? new Vector2(0.5f, 0f) : null;
            if (source?.mainTexture is not Texture2D texture)
                return fallback;

            var region = new Rect(source.mainTextureOffset, source.mainTextureScale);
            Vector2? point = crop && region.position == Vector2.zero && region.size == Vector2.one
                ? extension.AnchorFor(path, texture) : null;
            if (point.HasValue && !contact)
                return point;

            // Cache per original sprite and anchor, before mirroring or atlas replacement.
            var cache = trunks.GetOrCreateValue(texture);
            var key = (region, point);
            if (!cache.TryGetValue(key, out var trunk))
            {
                trunk = Measure(texture, region, point);
                cache.Add(key, trunk);
            }
            trunkWidth = trunk.Width;
            return trunk.Point ?? fallback;
        }

        private static Trunk Measure(Texture2D texture, Rect region, Vector2? point)
        {
            var pixels = ShadowPixels.ReadTrunk(texture, region, out int width, out int height, point?.y);
            if (pixels == null)
                return new Trunk(point, 0.07f);

            if (point.HasValue)
            {
                // Measure only the continuous trunk crossing the supplied anchor.
                int column = Math.Min((int)(point.Value.x * width), width - 1);
                int widest = 0;
                for (int row = 0; row < pixels.Length; row += width)
                {
                    if (pixels[row + column].a < AlphaCutoff)
                        continue;
                    int left = column;
                    int right = column;
                    while (left > 0 && pixels[row + left - 1].a >= AlphaCutoff)
                        left--;
                    while (right + 1 < width && pixels[row + right + 1].a >= AlphaCutoff)
                        right++;
                    widest = Math.Max(widest, right - left + 1);
                }
                return new Trunk(point, (float)widest / width);
            }

            // A rounded trunk can start with one off-centre pixel. Find the widest
            // continuous span near its foot, ignoring isolated flecks below it.
            int band = Math.Max(2, height / 64);
            int rows = height / 2;
            int first = -1;
            int bestWidth = 0;
            float center = 0f;
            int baseRow = 0;
            for (int row = 0; row + 1 < rows && (first < 0 || row < first + band); row++)
            {
                int run = 0;
                for (int col = 0; col < width; col++)
                {
                    int i = row * width + col;
                    if (pixels[i].a < AlphaCutoff || pixels[i + width].a < AlphaCutoff)
                    {
                        run = 0;
                        continue;
                    }

                    if (first < 0)
                        first = row;
                    if (++run <= bestWidth)
                        continue;

                    bestWidth = run;
                    center = col + 1 - run * 0.5f;
                    baseRow = row;
                }
            }

            if (first < 0)
                return default;

            // Follow the centre of that span back down to the last visible texel.
            while (baseRow > first && pixels[(baseRow - 1) * width + (int)center].a >= AlphaCutoff)
                baseRow--;
            return new Trunk(new Vector2(center / width, (baseRow + 0.5f) / height), (float)bestWidth / width);
        }
    }
}
