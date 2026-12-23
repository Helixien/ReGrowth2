using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using Verse;

namespace ReGrowthCore;

internal sealed class RockAtlas
{
    // A replacement may reuse the same def and path while supplying different pixels.
    private static readonly ConditionalWeakTable<Texture2D, RockAtlas> Atlases = new();
    private readonly Dictionary<(Rect uv, int corners), RockOutline> tiles = new();
    private readonly int width, height;
    private readonly byte[] alpha;

    public static void Clear() => Atlases.Clear();

    public static RockOutline GetOutline(Thing rock, Graphic_Linked linked)
    {
        // This is the same material selected in Graphic_Linked.Print, including
        // neighbor links, atlas padding and any texture replacement.
        var mat = linked.MatSingleFor(rock);
        if (mat?.mainTexture is not Texture2D texture)
            return null;

        var atlas = Atlases.GetValue(texture, static t => new RockAtlas(t));
        if (atlas.alpha == null)
            return null;

        var uv = new Rect(mat.mainTextureOffset, mat.mainTextureScale);
        if (uv.width <= 0f || uv.height <= 0f || uv.xMin < 0f || uv.yMin < 0f || uv.xMax > 1f || uv.yMax > 1f)
            return null;

        int corners = linked is Graphic_LinkedCornerFiller && atlas.Opaque(uv, 0.5f, 0.6f)
            ? FilledCorners(rock, linked) : 0;
        if (!atlas.tiles.TryGetValue((uv, corners), out var outline))
        {
            outline = atlas.Trace(uv, corners);
            atlas.tiles.Add((uv, corners), outline);
        }
        return outline;
    }

    private RockAtlas(Texture2D texture)
    {
        width = texture.width;
        height = texture.height;
        try
        {
            var pixels = ReadPixels(texture);
            if (pixels.Length != width * height || pixels.Length == 0)
                throw new InvalidOperationException("Unexpected pixel count");
            alpha = new byte[pixels.Length];
            for (int i = 0; i < pixels.Length; i++)
                alpha[i] = pixels[i].a;
        }
        catch (Exception e)
        {
            Log.Warning($"[ReGrowth] Could not read rock atlas '{texture.name}'. Using vanilla shadows. {e.Message}");
        }
    }

    private static Color32[] ReadPixels(Texture2D texture)
    {
        // Waylith can restore compressed and cached pixels even when Unity's
        // import flag says unreadable. Only use GPU readback if that fails.
        try { return texture.GetPixels32(); }
        catch (InvalidOperationException) { }

        var previous = RenderTexture.active;
        var target = RenderTexture.GetTemporary(texture.width, texture.height, 0, RenderTextureFormat.ARGB32);
        Texture2D copy = null;
        try
        {
            Graphics.Blit(texture, target);
            RenderTexture.active = target;
            copy = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0, false);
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

    private bool Opaque(Rect uv, float x, float y)
    {
        int col = Math.Min(width - 1, (int)((uv.x + x * uv.width) * width));
        int row = Math.Min(height - 1, (int)((uv.y + y * uv.height) * height));
        return alpha[row * width + col] >= 128; // Cutout and CutoutComplex discard below 0.5.
    }

    private static int FilledCorners(Thing rock, Graphic_Linked linked)
    {
        bool Links(IntVec3 offset) => linked.ShouldLinkWith(rock.Position + offset, rock);
        bool w = Links(IntVec3.West), e = Links(IntVec3.East);
        bool s = Links(IntVec3.South), n = Links(IntVec3.North);
        int mask = 0;
        if (w && s && Links(IntVec3.West + IntVec3.South)) mask |= 1;
        if (e && s && Links(IntVec3.East + IntVec3.South)) mask |= 2;
        if (w && n && Links(IntVec3.West + IntVec3.North)) mask |= 4;
        if (e && n && Links(IntVec3.East + IntVec3.North)) mask |= 8;
        return mask;
    }

    private RockOutline Trace(Rect uv, int corners)
    {
        int size = Math.Clamp((int)Math.Round(Math.Max(width * uv.width, height * uv.height)), 8, 128);
        var solid = new bool[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float u = (x + 0.5f) / size, v = (y + 0.5f) / size;
            // CornerFiller draws half-cell covers shifted north by 0.09 cells.
            int corner = (u < 0.5f ? 1 : 2) << (v < 0.59f ? 0 : 2);
            solid[y * size + x] = Opaque(uv, u, v) || (v >= 0.09f && (corners & corner) != 0);
        }
        return RockOutline.Trace(solid, size);
    }
}
