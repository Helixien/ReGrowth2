using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    internal sealed class RockShadowAtlas
    {
        private const int MaxSamplesPerSide = 128;
        private const float CornerFillerOffset = 0.09f;

        [Flags]
        private enum FilledCorners
        {
            None = 0,
            SouthWest = 1,
            SouthEast = 2,
            NorthWest = 4,
            NorthEast = 8
        }

        // Retextures can share the same def and path. Cache by the actual texture
        // without keeping a replaced texture alive.
        private static readonly ConditionalWeakTable<Texture2D, RockShadowAtlas> atlasCache = new();
        private readonly Dictionary<(Rect uv, FilledCorners corners), RockShadowOutline> outlineCache = new();
        private readonly BitArray opaquePixels;
        private readonly int width;
        private readonly int height;

        private RockShadowAtlas(Texture2D texture)
        {
            width = texture.width;
            height = texture.height;
            try
            {
                var pixels = ReadPixels(texture);
                if (pixels.Length != width * height || pixels.Length == 0)
                    throw new InvalidOperationException("Unexpected pixel count.");

                // Cutout and CutoutComplex discard alpha below 0.5. Only retain that one bit.
                var mask = new BitArray(pixels.Length);
                for (int i = 0; i < pixels.Length; i++)
                    mask[i] = pixels[i].a >= 128;

                opaquePixels = mask;
            }
            catch (Exception ex)
            {
                Log.Warning($"[ReGrowth] Could not read rock atlas '{texture.name}'. Using vanilla shadows. {ex.Message}");
            }
        }

        public static RockShadowOutline GetOutline(Thing rock, Graphic_Linked graphic)
        {
            // MatSingleFor includes the current neighbor links and atlas padding.
            var outline = ForMaterial(graphic.MatSingleFor(rock), rock, graphic);
            // Interior wall and rock tiles can keep the cheaper built-in cell shadow.
            return outline == RockShadowOutline.Rectangle ? null : outline;
        }

        public static RockShadowOutline ForMaterial(Material material, Thing rock = null, Graphic_Linked graphic = null)
        {
            if (material?.mainTexture is not Texture2D texture)
                return null;

            var uv = new Rect(material.mainTextureOffset, material.mainTextureScale);
            if (!(uv.width > 0f && uv.height > 0f && uv.xMin >= 0f && uv.yMin >= 0f && uv.xMax <= 1f && uv.yMax <= 1f))
                return null;

            var atlas = atlasCache.GetValue(texture, static key => new RockShadowAtlas(key));
            if (atlas.opaquePixels == null)
                return null;

            var corners = FilledCorners.None;
            if (graphic is Graphic_LinkedCornerFiller && atlas.IsOpaque(uv, 0.5f, 0.6f))
                corners = GetFilledCorners(rock, graphic);

            if (!atlas.outlineCache.TryGetValue((uv, corners), out var outline))
            {
                outline = atlas.CreateOutline(uv, corners);
                atlas.outlineCache.Add((uv, corners), outline);
            }
            return outline;
        }

        private static Color32[] ReadPixels(Texture2D texture)
        {
            // Waylith can restore compressed and cached pixels even when the import
            // flag says unreadable. Only use GPU readback if that fails.
            try
            {
                return texture.GetPixels32();
            }
            catch (Exception ex) when (ex is InvalidOperationException or IndexOutOfRangeException)
            {
                // Packed buildings can lose their original CPU mip levels. Read
                // just the selected tile from the page the game actually draws.
                var group = TextureAtlasHelper.ToAtlasGroup(ThingCategory.Building);
                if (GlobalTextureAtlasManager.TryGetStaticTile(group, texture, out var tile, false))
                {
                    var page = tile.atlas.ColorTexture;
                    int x = Mathf.RoundToInt(tile.uvRect.x * page.width);
                    int y = Mathf.RoundToInt(tile.uvRect.y * page.height);
                    try
                    {
                        var pixels = page.GetPixels(x, y, texture.width, texture.height);
                        return Array.ConvertAll(pixels, static pixel => (Color32)pixel);
                    }
                    catch (Exception readError) when (readError is InvalidOperationException or IndexOutOfRangeException)
                    {
                        return ReadRenderTexture(page, x, y, texture.width, texture.height);
                    }
                }
                return ReadRenderTexture(texture);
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

        private bool IsOpaque(Rect uv, float u, float v)
        {
            int column = Math.Min(width - 1, (int)((uv.x + u * uv.width) * width));
            int row = Math.Min(height - 1, (int)((uv.y + v * uv.height) * height));
            return opaquePixels[row * width + column];
        }

        private static FilledCorners GetFilledCorners(Thing rock, Graphic_Linked graphic)
        {
            bool Links(IntVec3 offset) => graphic.ShouldLinkWith(rock.Position + offset, rock);

            bool west = Links(IntVec3.West);
            bool east = Links(IntVec3.East);
            bool south = Links(IntVec3.South);
            bool north = Links(IntVec3.North);
            var corners = FilledCorners.None;

            if (west && south && Links(IntVec3.West + IntVec3.South))
                corners |= FilledCorners.SouthWest;
            if (east && south && Links(IntVec3.East + IntVec3.South))
                corners |= FilledCorners.SouthEast;
            if (west && north && Links(IntVec3.West + IntVec3.North))
                corners |= FilledCorners.NorthWest;
            if (east && north && Links(IntVec3.East + IntVec3.North))
                corners |= FilledCorners.NorthEast;

            return corners;
        }

        private RockShadowOutline CreateOutline(Rect uv, FilledCorners corners)
        {
            int size = Math.Clamp((int)Math.Round(Math.Max(width * uv.width, height * uv.height)), 8, MaxSamplesPerSide);
            var solid = new bool[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = (y + 0.5f) / size;
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size;
                    solid[y * size + x] = IsOpaque(uv, u, v) || IsCornerFilled(u, v, corners);
                }
            }
            return RockShadowOutline.Trace(solid, size);
        }

        private static bool IsCornerFilled(float u, float v, FilledCorners corners)
        {
            // Graphic_LinkedCornerFiller shifts the half-cell covers north.
            v -= CornerFillerOffset;
            if (v < 0f)
                return false;

            var corner = v < 0.5f
                ? (u < 0.5f ? FilledCorners.SouthWest : FilledCorners.SouthEast)
                : (u < 0.5f ? FilledCorners.NorthWest : FilledCorners.NorthEast);
            return (corners & corner) != 0;
        }
    }
}
