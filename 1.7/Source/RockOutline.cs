using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace ReGrowthCore;

internal sealed class RockOutline
{
    // At most 2 * 96 vertices per cell, below 65535 for a full 17x17 section.
    private const int MaxPoints = 96;
    private readonly Vector2[][] loops;

    private RockOutline(Vector2[][] loops) => this.loops = loops;

    public static RockOutline Trace(bool[] solid, int size, float tolerance = 0.8f)
    {
        // Directed pixel edges keep solid pixels on the right, including around holes.
        int stride = size + 1;
        var edges = new byte[stride * stride];
        int count = 0;
        for (int i = 0; i < solid.Length; i++)
        {
            if (!solid[i]) continue;
            count++;
            int x = i % size, y = i / size;
            int p = x + y * stride;
            if (x == 0 || !solid[i - 1]) edges[p] |= 1;                       // north
            if (y == size - 1 || !solid[i + size]) edges[p + stride] |= 2;  // east
            if (x == size - 1 || !solid[i + 1]) edges[p + stride + 1] |= 4; // south
            if (y == 0 || !solid[i - size]) edges[p + 1] |= 8;              // west
        }
        if (count == solid.Length)
            return null; // Vanilla already has an efficient path for a solid cell.

        var rings = new List<Vector2[]>();
        var path = new List<Vector2>();
        var points = new List<Vector2>();
        int total = 0;
        ReadOnlySpan<int> step = [stride, 1, -stride, -1];
        for (int start = 0; start < edges.Length; start++)
        {
            while (edges[start] != 0)
            {
                path.Clear();
                int p = start, direction = 0;
                do
                {
                    path.Add(new Vector2(p % stride, p / stride));
                    // Prefer a right turn where two islands touch at one corner.
                    direction = (direction + 1) & 3;
                    while ((edges[p] & (1 << direction)) == 0)
                        direction = (direction + 3) & 3;
                    edges[p] ^= (byte)(1 << direction);
                    p += step[direction];
                } while (p != start);
                path.Add(path[0]);

                points.Clear();
                if (!Simplify(path, 0, path.Count - 1, tolerance * tolerance, points, MaxPoints - total))
                    return tolerance < 2f ? Trace(solid, size, tolerance * 1.5f) : null;
                if (points.Count < 3) continue;
                total += points.Count;
                for (int j = 0; j < points.Count; j++)
                    points[j] /= size;
                rings.Add(points.ToArray());
            }
        }
        return new RockOutline(rings.ToArray());
    }

    // Douglas-Peucker simplification. Only coarsen very detailed outlines.
    private static bool Simplify(List<Vector2> path, int first, int last, float toleranceSq, List<Vector2> points, int limit)
    {
        if (points.Count >= limit) return false;
        Vector2 a = path[first], line = path[last] - a;
        float lengthSq = line.sqrMagnitude, worst = toleranceSq;
        int split = -1;
        for (int i = first + 1; i < last; i++)
        {
            Vector2 v = path[i] - a;
            float t = lengthSq == 0f ? 0f : Mathf.Clamp01(Vector2.Dot(v, line) / lengthSq);
            float error = (v - line * t).sqrMagnitude;
            if (error <= worst) continue;
            worst = error;
            split = i;
        }
        if (split < 0)
        {
            points.Add(a);
            return true;
        }
        // Reserve a point for the second half even on a very uneven split.
        return Simplify(path, first, split, toleranceSq, points, limit - 1)
            && Simplify(path, split, last, toleranceSq, points, limit);
    }

    public void Print(LayerSubMesh mesh, IntVec3 cell, float height)
    {
        // SunShadow.vert projects the high vertices along SunDir. The low ones
        // stay on the outline. Opaque sprite depth already covers the interior.
        float y = AltitudeLayer.Shadows.AltitudeFor();
        var high = new Color32(0, 0, 0, (byte)(255f * Mathf.Clamp01(height)));
        foreach (var ring in loops)
        {
            int start = mesh.verts.Count;
            foreach (var point in ring)
            {
                var v = new Vector3(cell.x + point.x, y, cell.z + point.y);
                mesh.verts.Add(v);
                mesh.verts.Add(v);
                mesh.colors.Add(default);
                mesh.colors.Add(high);
            }
            int prev = mesh.verts.Count - 2;
            for (int next = start; next < mesh.verts.Count; next += 2)
            {
                mesh.tris.Add(next);
                mesh.tris.Add(prev);
                mesh.tris.Add(prev + 1);
                mesh.tris.Add(prev + 1);
                mesh.tris.Add(next + 1);
                mesh.tris.Add(next);
                prev = next;
            }
        }
    }
}
