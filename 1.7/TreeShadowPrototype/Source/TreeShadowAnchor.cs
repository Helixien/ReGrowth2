using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace ReGrowthCore
{
    internal static class TreeShadowAnchor
    {
        // Same cutoff as CutoutPlant. Keep only the result for each source region.
        private const float AlphaCutoff = 0.35f;
        private static readonly ConditionalWeakTable<Texture2D, Dictionary<Rect, Vector2?>> anchors = new();

        public static Vector2? Get(Material source)
        {
            if (source?.mainTexture is not Texture2D texture)
                return null;

            var region = new Rect(source.mainTextureOffset, source.mainTextureScale);
            var cache = anchors.GetOrCreateValue(texture);
            if (!cache.TryGetValue(region, out var anchor))
            {
                anchor = FindAnchor(texture, region);
                cache.Add(region, anchor);
            }
            return anchor;
        }

        private static Vector2? FindAnchor(Texture2D texture, Rect region)
        {
            if (!(region.width > 0f && region.height > 0f && region.xMin >= 0f && region.yMin >= 0f
                && region.xMax <= 1f && region.yMax <= 1f))
                return null;

            // Use an existing smaller mip for high-resolution retextures.
            int mip = 0;
            int textureWidth = texture.width;
            int textureHeight = texture.height;
            while (mip + 1 < texture.mipmapCount && Math.Min(region.width * textureWidth, region.height * textureHeight) > 512)
            {
                textureWidth >>= 1;
                textureHeight >>= 1;
                mip++;
            }

            int x = Mathf.RoundToInt(region.xMin * textureWidth);
            int y = Mathf.RoundToInt(region.yMin * textureHeight);
            int width = Mathf.RoundToInt(region.xMax * textureWidth) - x;
            int height = Mathf.RoundToInt(region.yMax * textureHeight) - y;
            if (width < 1 || height < 4)
                return null;

            Color[] pixels;
            try
            {
                // GetPixels returns rows starting at the bottom of the source sprite.
                pixels = texture.GetPixels(x, y, width, height / 2, mip);
            }
            // A released CPU mip can leave an empty level array in the 1.7 texture reader.
            catch (Exception ex) when (ex is InvalidOperationException or IndexOutOfRangeException)
            {
                return null;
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
                return null;

            // Follow the centre of that span back down to the last visible texel.
            while (baseRow > first && pixels[(baseRow - 1) * width + (int)center].a >= AlphaCutoff)
                baseRow--;
            return new Vector2(center / width, (baseRow + 0.5f) / height);
        }
    }
}
