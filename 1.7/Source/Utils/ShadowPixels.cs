using System;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    internal static class ShadowPixels
    {
        internal static bool ValidRegion(Rect uv) => uv.width > 0f && uv.height > 0f
            && uv.xMin >= 0f && uv.yMin >= 0f && uv.xMax <= 1f && uv.yMax <= 1f;

        internal static Color[] ReadBody(Texture2D texture, out int width, out int height) =>
            ReadRegion(texture, new Rect(0f, 0f, 1f, 1f), 256, false, out width, out height);

        internal static Color[] ReadTrunk(Texture2D texture, Rect region, out int width, out int height,
            float? anchorY = null)
        {
            width = height = 0;
            if (!ValidRegion(region))
                return null;

            const int limit = 512;
            var pixels = ReadRegion(texture, region, limit, true, out width, out height, anchorY);
            // Trees can lose their original pixels after packing. Sample the
            // same subregion on the plant page, never a composed pawn atlas.
            if (pixels != null || !TryTile(texture, ThingCategory.Plant, out var page, out var tile))
                return pixels;

            var packed = new Rect(tile.x + region.x * tile.width, tile.y + region.y * tile.height,
                region.width * tile.width, region.height * tile.height);
            return ReadRegion(page, packed, limit, true, out width, out height, anchorY);
        }

        // Read only the requested region and prefer a smaller mip for large retextures.
        private static Color[] ReadRegion(Texture2D texture, Rect region, int limit, bool lowerHalf,
            out int width, out int height, float? anchorY = null)
        {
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
            if (anchorY.HasValue && height >= 2)
            {
                // A manual anchor needs only a narrow band at the foot of the trunk.
                int start = Mathf.Clamp((int)(anchorY.Value * height), 0, height - 2);
                y += start;
                rows = Math.Min(height - start, Math.Max(2, height / 64));
            }
            if (width < 1 || rows < 2)
                return null;
            try
            {
                var pixels = texture.GetPixels(x, y, width, rows, mip);
                return pixels.Length == width * rows ? pixels : null;
            }
            catch (Exception ex) when (Unavailable(ex))
            {
                return null;
            }
        }

        private static bool Unavailable(Exception ex) =>
            ex is InvalidOperationException or IndexOutOfRangeException or ArgumentException;

        private static bool TryTile(Texture2D texture, ThingCategory category, out Texture2D page, out Rect region)
        {
            page = null;
            region = default;
            var group = TextureAtlasHelper.ToAtlasGroup(category);
            if (!GlobalTextureAtlasManager.TryGetStaticTile(group, texture, out var tile, false))
                return false;
            page = tile.atlas.ColorTexture;
            region = tile.uvRect;
            return page != null && page != texture && ValidRegion(region);
        }

        // Linked walls and rocks reuse many regions of one sheet. Read it
        // once at full resolution so ShadowAtlas can retain a one-bit mask.
        internal static Color32[] ReadBuilding(Texture2D texture)
        {
            try
            {
                return texture.GetPixels32();
            }
            catch (Exception ex) when (Unavailable(ex))
            {
                if (!TryTile(texture, ThingCategory.Building, out var page, out var tile))
                    return ReadRenderTexture(texture);

                int x = Mathf.RoundToInt(tile.x * page.width);
                int y = Mathf.RoundToInt(tile.y * page.height);
                try
                {
                    var pixels = page.GetPixels(x, y, texture.width, texture.height);
                    return Array.ConvertAll(pixels, static pixel => (Color32)pixel);
                }
                catch (Exception readError) when (Unavailable(readError))
                {
                    return ReadRenderTexture(page, x, y, texture.width, texture.height);
                }
            }
        }

        private static Color32[] ReadRenderTexture(Texture2D texture, int x = 0, int y = 0, int width = 0, int height = 0)
        {
            if (width == 0) width = texture.width;
            if (height == 0) height = texture.height;
            var previous = RenderTexture.active;
            var target = RenderTexture.GetTemporary(texture.width, texture.height, 0, RenderTextureFormat.ARGB32);
            Texture2D copy = null;
            try
            {
                Graphics.Blit(texture, target);
                RenderTexture.active = target;
                copy = new Texture2D(width, height, TextureFormat.RGBA32, false);
                copy.ReadPixels(new Rect(x, y, width, height), 0, 0, false);
                return copy.GetPixels32();
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                if (copy != null)
                    UnityEngine.Object.Destroy(copy);
            }
        }
    }
}
