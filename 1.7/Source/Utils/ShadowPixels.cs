using System;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    internal static class ShadowPixels
    {
        internal static Color[] Read(Texture2D texture, int limit, bool lowerHalf, out int width, out int height)
        {
            var region = new Rect(0f, 0f, 1f, 1f);
            if (texture.isReadable is false && GlobalTextureAtlasManager.TryGetStaticTile(TextureAtlasGroup.Misc, texture, out var tile, true))
            {
                texture = tile.atlas.ColorTexture;
                region = tile.uvRect;
            }

            int mip = 0;
            int w = texture.width;
            int h = texture.height;
            while (texture.isReadable && mip + 1 < texture.mipmapCount && Math.Min(region.width * w, region.height * h) > limit)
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
            return texture.isReadable ? texture.GetPixels(x, y, width, rows, mip) : ReadFromGpu(texture, x, y, width, rows);
        }

        private static Color[] ReadFromGpu(Texture2D texture, int x, int y, int width, int height)
        {
            var previous = RenderTexture.active;
            var target = RenderTexture.GetTemporary(texture.width, texture.height, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(texture, target);
            RenderTexture.active = target;
            var copy = new Texture2D(width, height, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(x, y, width, height), 0, 0, false);
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            var pixels = copy.GetPixels();
            UnityEngine.Object.Destroy(copy);
            return pixels;
        }
    }
}
