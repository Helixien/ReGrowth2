using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    internal sealed class ShadowAtlas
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

        private static readonly ConditionalWeakTable<Texture2D, ShadowAtlas> atlasCache = new();
        private readonly Dictionary<(Rect uv, FilledCorners corners), ShadowOutline> outlineCache = new();
        private readonly BitArray opaquePixels;
        private readonly int width;
        private readonly int height;

        private ShadowAtlas(Texture2D texture)
        {
            opaquePixels = ShadowPixels.ReadBuildingMask(texture, out width, out height);
            if (opaquePixels == null)
                Log.Warning($"[ReGrowth] Could not read shadow texture '{texture.name}'. Using vanilla shadows.");
        }

        public static ShadowOutline ForLinked(Thing thing, Graphic_Linked graphic)
        {
            var outline = ForMaterial(graphic.MatSingleFor(thing), thing, graphic);
            return outline == ShadowOutline.Rectangle ? null : outline;
        }

        public static ShadowOutline ForMaterial(Material material, Thing thing = null, Graphic_Linked graphic = null)
        {
            if (!ShadowPixels.TryGetRegion(material, out var texture, out var uv))
                return null;

            var atlas = atlasCache.GetValue(texture, static key => new ShadowAtlas(key));
            if (atlas.opaquePixels == null)
                return null;

            var corners = FilledCorners.None;
            if (graphic is Graphic_LinkedCornerFiller && atlas.IsOpaque(uv, 0.5f, 0.6f))
                corners = GetFilledCorners(thing, graphic);

            if (!atlas.outlineCache.TryGetValue((uv, corners), out var outline))
            {
                outline = atlas.CreateOutline(uv, corners);
                atlas.outlineCache.Add((uv, corners), outline);
            }
            return outline;
        }

        private bool IsOpaque(Rect uv, float u, float v)
        {
            int column = Math.Min(width - 1, (int)((uv.x + u * uv.width) * width));
            int row = Math.Min(height - 1, (int)((uv.y + v * uv.height) * height));
            return opaquePixels[row * width + column];
        }

        private static FilledCorners GetFilledCorners(Thing thing, Graphic_Linked graphic)
        {
            bool Links(IntVec3 offset) => graphic.ShouldLinkWith(thing.Position + offset, thing);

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

        private ShadowOutline CreateOutline(Rect uv, FilledCorners corners)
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
            return ShadowOutline.Trace(solid, size);
        }

        private static bool IsCornerFilled(float u, float v, FilledCorners corners)
        {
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
