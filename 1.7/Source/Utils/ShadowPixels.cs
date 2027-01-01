using System;
using System.Collections;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;
using Verse;
using Waylith.Graphics.Textures;
using Waylith.Graphics.Textures.BlockCompression;
using LoadedTextureFormat = Waylith.Rendering.LoadedTextureFormat;

namespace ReGrowthCore
{
    internal static class ShadowPixels
    {
        private const byte OpaqueAlpha = 128;

        internal static bool TryGetRegion(Material material, out Texture2D texture, out Rect region)
        {
            texture = material != null ? material.mainTexture as Texture2D : null;
            region = default;
            if (texture == null)
                return false;
            region = new Rect(material.mainTextureOffset, material.mainTextureScale);
            return ValidRegion(region);
        }

        private static bool ValidRegion(Rect uv) => uv.width > 0f && uv.height > 0f
            && uv.xMin >= 0f && uv.yMin >= 0f && uv.xMax <= 1f && uv.yMax <= 1f;

        internal static Color[] ReadTrunk(Texture2D texture, Rect region, out int width, out int height) =>
            Read(texture, region, ThingCategory.Plant, 512, ReadColors, out width, out height);

        internal static Color[] ReadBody(Texture2D texture, Rect region, out int width, out int height) =>
            Read(texture, region, ThingCategory.Pawn, 256, ReadColors, out width, out height);

        internal static BitArray ReadBuildingMask(Texture2D texture, out int width, out int height) =>
            Read(texture, new Rect(0f, 0f, 1f, 1f), ThingCategory.Building, int.MaxValue, BuildingMask, out width, out height);

        internal static Color[] ReadShadowMask(Texture2D texture, out int width, out int height) =>
            Read(texture, new Rect(0f, 0f, 1f, 1f), ThingCategory.Building, 1024, ReadColors, out width, out height);

        private static T Read<T>(Texture2D texture, Rect region, ThingCategory category, int limit,
            Func<Texture2D, RectInt, int, T> read, out int width, out int height) where T : class
        {
            width = height = 0;
            if (texture == null || !ValidRegion(region))
                return null;

            var pixels = TryReadRegion(texture, region, false, out width, out height, out bool needsGpu);
            if (pixels != null)
                return pixels;

            // A packed sprite may have lost its original pixels. Preserve its subregion on the page.
            if (GlobalTextureAtlasManager.TryGetStaticTile(TextureAtlasHelper.ToAtlasGroup(category), texture, out var tile, true))
            {
                var page = tile?.atlas?.ColorTexture;
                if (page == null || page == texture || !ValidRegion(tile.uvRect))
                    return null;
                var uv = tile.uvRect;
                texture = page;
                region = new Rect(uv.x + region.x * uv.width, uv.y + region.y * uv.height,
                    region.width * uv.width, region.height * uv.height);
                pixels = TryReadRegion(texture, region, false, out width, out height, out needsGpu);
            }

            // Only retry inaccessible pixels. A malformed buffer or empty region is not safe to blit.
            return needsGpu ? TryReadRegion(texture, region, true, out width, out height, out _) : pixels;

            T TryReadRegion(Texture2D source, Rect uv, bool gpu, out int w, out int h, out bool retry)
            {
                w = h = 0;
                retry = false;
                try
                {
                    if (!gpu && !source.isReadable)
                    {
                        retry = true;
                        return null;
                    }
                    var area = ResolveArea(source, uv, gpu ? int.MaxValue : limit, out int mip);
                    int fullHeight = area.height;
                    if (category == ThingCategory.Plant)
                        area.height /= 2;
                    if (area.width < 1 || area.height < 1 || (long)area.width * area.height > Array.MaxLength
                        || category != ThingCategory.Building && area.height < 2)
                        return null;

                    var result = gpu ? ReadFromGpu(source, area, read) : read(source, area, mip);
                    if (result != null)
                    {
                        w = area.width;
                        h = fullHeight;
                    }
                    return result;
                }
                catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IndexOutOfRangeException
                    or NotSupportedException or UnityException or IOException or InvalidDataException)
                {
                    retry = !gpu && category == ThingCategory.Building
                        && ex is InvalidOperationException or NotSupportedException or UnityException;
                    return null;
                }
            }
        }

        private static TexturePixelData PixelData(Texture2D texture, int mip)
        {
            var data = texture.CoreTexture?.EnsureCpuData();
            if (data?.Levels == null || mip >= data.Levels.Length || data.Levels[mip] is not { Length: > 0 } level
                || data.Width != texture.width || data.Height != texture.height || level.Length < data.GetLevelSizeBytes(mip))
                return null;
            return data;
        }

        private static Color[] ReadColors(Texture2D texture, RectInt area, int mip)
        {
            if (PixelData(texture, mip) == null)
                return null;
            var pixels = texture.GetPixels(area.x, area.y, area.width, area.height, mip);
            return pixels?.Length == area.width * area.height ? pixels : null;
        }

        private static BitArray BuildingMask(Texture2D texture, RectInt area, int mip)
        {
            var data = PixelData(texture, mip);
            if (data == null)
                return null;
            if (data.Format == LoadedTextureFormat.Bc7)
                return ReadBc7Mask(data, area);

            // GetRgba32OrNull clones uncompressed pixels, so borrow that buffer directly.
            var rgba = data.Format == LoadedTextureFormat.Rgba32 ? data.Levels[0] : data.GetRgba32OrNull();
            ReadOnlySpan<Color32> pixels = rgba != null
                ? MemoryMarshal.Cast<byte, Color32>(rgba.AsSpan())
                : texture.GetPixels32();
            if (pixels.Length != (long)texture.width * texture.height)
                return null;
            var mask = new BitArray(area.width * area.height);
            int stride = texture.width;
            for (int y = 0; y < area.height; y++)
            {
                // Waylith stores rows top-down. GetPixels32 and the shadow UVs start at the bottom.
                int row = rgba != null ? texture.height - 1 - area.y - y : area.y + y;
                var line = pixels.Slice(row * stride + area.x, area.width);
                for (int x = 0; x < line.Length; x++)
                    mask[y * area.width + x] = line[x].a >= OpaqueAlpha;
            }
            return mask;
        }

        private static BitArray ReadBc7Mask(TexturePixelData data, RectInt area)
        {
            // Decode only the 4x4 blocks touching this tile, reusing one block of scratch space.
            var mask = new BitArray(area.width * area.height);
            int top = data.Height - area.yMax;
            int bottom = top + area.height;
            int blocksPerRow = (data.Width + 3) / 4;
            Span<Color32> block = stackalloc Color32[16];
            for (int by = top / 4 * 4; by < bottom; by += 4)
            {
                for (int bx = area.x / 4 * 4; bx < area.xMax; bx += 4)
                {
                    int offset = (by / 4 * blocksPerRow + bx / 4) * 16;
                    BcBlockDecoder.DecodeBc7Block(data.Levels[0].AsSpan(offset, 16), MemoryMarshal.AsBytes(block));
                    for (int y = Math.Max(by, top); y < Math.Min(by + 4, bottom); y++)
                    {
                        int row = (bottom - 1 - y) * area.width;
                        for (int x = Math.Max(bx, area.x); x < Math.Min(bx + 4, area.xMax); x++)
                            mask[row + x - area.x] = block[(y - by) * 4 + x - bx].a >= OpaqueAlpha;
                    }
                }
            }
            return mask;
        }

        private static RectInt ResolveArea(Texture2D texture, Rect region, int limit, out int mip)
        {
            mip = 0;
            int w = texture.width;
            int h = texture.height;
            while (Math.Min(region.width * w, region.height * h) > limit && mip + 1 < texture.mipmapCount)
            {
                w >>= 1;
                h >>= 1;
                mip++;
            }

            int x = Mathf.RoundToInt(region.xMin * w);
            int y = Mathf.RoundToInt(region.yMin * h);
            return new RectInt(x, y, Mathf.RoundToInt(region.xMax * w) - x, Mathf.RoundToInt(region.yMax * h) - y);
        }

        private static T ReadFromGpu<T>(Texture2D texture, RectInt area, Func<Texture2D, RectInt, int, T> read) where T : class
        {
            var previous = RenderTexture.active;
            var target = RenderTexture.GetTemporary(texture.width, texture.height, 0, RenderTextureFormat.ARGB32);
            if (target == null)
                return null;
            Texture2D copy = null;
            try
            {
                Graphics.Blit(texture, target);
                RenderTexture.active = target;
                copy = new Texture2D(area.width, area.height, TextureFormat.RGBA32, false);
                copy.ReadPixels(new Rect(area.x, area.y, area.width, area.height), 0, 0, false);
                return read(copy, new RectInt(0, 0, area.width, area.height), 0);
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
