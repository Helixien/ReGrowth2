using System;
using UnityEngine;

namespace ReGrowthCore
{
    internal static class ShadowPixels
    {
        internal static bool ValidRegion(Rect uv) => uv.width > 0f && uv.height > 0f
            && uv.xMin >= 0f && uv.yMin >= 0f && uv.xMax <= 1f && uv.yMax <= 1f;

        // Only sample the requested area. Prefer a smaller mip for large
        // retextures. Some loaders discard the original CPU mip levels.
        internal static Color[] Read(Texture2D texture, Rect region, int limit, bool lowerHalf,
            out int width, out int height)
        {
            width = height = 0;
            if (!ValidRegion(region))
                return null;

            int mip = 0;
            int w = texture.width;
            int h = texture.height;
            while (mip + 1 < texture.mipmapCount && Math.Min(region.width * w, region.height * h) > limit)
            {
                w >>= 1;
                h >>= 1;
                mip++;
            }
            int x = Mathf.RoundToInt(region.xMin * w);
            int y = Mathf.RoundToInt(region.yMin * h);
            width = Mathf.RoundToInt(region.xMax * w) - x;
            height = Mathf.RoundToInt(region.yMax * h) - y;
            int rows = lowerHalf ? height / 2 : height;
            if (width < 1 || rows < 2)
                return null;
            try
            {
                var pixels = texture.GetPixels(x, y, width, rows, mip);
                return pixels.Length == width * rows ? pixels : null;
            }
            catch (Exception ex) when (ex is InvalidOperationException or IndexOutOfRangeException)
            {
                return null;
            }
        }
    }
}
