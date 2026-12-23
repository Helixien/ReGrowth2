using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    internal sealed class RockShadowOutline
    {
        // Two vertices per point must fit in a 16-bit mesh for a 17x17 section.
        private const int MaxPointsPerCell = 96;
        private const float InitialTolerance = 0.8f;
        private const byte North = 1;
        private const byte East = 2;
        private const byte South = 4;
        private const byte West = 8;

        private readonly Vector2[][] contours;

        private RockShadowOutline(Vector2[][] contours)
        {
            this.contours = contours;
        }

        public static RockShadowOutline Trace(bool[] solid, int size)
        {
            // Keep the cheaper vanilla mesh for full cells and degenerate masks.
            if (System.Array.IndexOf(solid, false) < 0 || System.Array.IndexOf(solid, true) < 0)
                return null;

            // Coarsen detailed outlines before falling back to vanilla.
            for (float tolerance = InitialTolerance; tolerance < 3f; tolerance *= 1.5f)
            {
                if (TryTrace(solid, size, tolerance, out var outline))
                    return outline;
            }
            return null;
        }

        private static bool TryTrace(bool[] solid, int size, float tolerance, out RockShadowOutline outline)
        {
            outline = null;
            int stride = size + 1;
            var edges = GetBoundaryEdges(solid, size, stride);
            var contours = new List<Vector2[]>();
            var path = new List<Vector2>();
            var points = new List<Vector2>();
            int remaining = MaxPointsPerCell;

            for (int start = 0; start < edges.Length; start++)
            {
                while (edges[start] != 0)
                {
                    path.Clear();
                    TraceContour(edges, stride, start, path);
                    points.Clear();
                    if (!TrySimplify(path, 0, path.Count - 1, tolerance * tolerance, points, remaining))
                        return false;
                    if (points.Count < 3)
                        continue;

                    remaining -= points.Count;
                    for (int i = 0; i < points.Count; i++)
                        points[i] /= size;
                    contours.Add(points.ToArray());
                }
            }

            if (contours.Count > 0)
                outline = new RockShadowOutline(contours.ToArray());
            return true;
        }

        private static byte[] GetBoundaryEdges(bool[] solid, int size, int stride)
        {
            // Keep solid pixels on the right, including around holes.
            var edges = new byte[stride * stride];
            for (int i = 0; i < solid.Length; i++)
            {
                if (!solid[i])
                    continue;

                int x = i % size;
                int y = i / size;
                int corner = x + y * stride;
                if (x == 0 || !solid[i - 1])
                    edges[corner] |= North;
                if (y == size - 1 || !solid[i + size])
                    edges[corner + stride] |= East;
                if (x == size - 1 || !solid[i + 1])
                    edges[corner + stride + 1] |= South;
                if (y == 0 || !solid[i - size])
                    edges[corner + 1] |= West;
            }
            return edges;
        }

        private static void TraceContour(byte[] edges, int stride, int start, List<Vector2> path)
        {
            System.ReadOnlySpan<int> offsets = [stride, 1, -stride, -1];
            int corner = start;
            int direction = 0;
            do
            {
                path.Add(new Vector2(corner % stride, corner / stride));
                // Prefer a right turn where two islands touch at one corner.
                direction = (direction + 1) & 3;
                while ((edges[corner] & (1 << direction)) == 0)
                    direction = (direction + 3) & 3;

                edges[corner] ^= (byte)(1 << direction);
                corner += offsets[direction];
            } while (corner != start);
            path.Add(path[0]);
        }

        // Douglas-Peucker simplification with a point budget shared across contours.
        private static bool TrySimplify(List<Vector2> path, int first, int last, float toleranceSquared,
            List<Vector2> points, int limit)
        {
            if (points.Count >= limit)
                return false;

            var start = path[first];
            var segment = path[last] - start;
            float lengthSquared = segment.sqrMagnitude;
            float maxError = toleranceSquared;
            int split = -1;
            for (int i = first + 1; i < last; i++)
            {
                var offset = path[i] - start;
                float fraction = lengthSquared == 0f ? 0f : Mathf.Clamp01(Vector2.Dot(offset, segment) / lengthSquared);
                float error = (offset - segment * fraction).sqrMagnitude;
                if (error <= maxError)
                    continue;

                maxError = error;
                split = i;
            }

            if (split < 0)
            {
                points.Add(start);
                return true;
            }

            // Reserve a point for the second half even on a very uneven split.
            return TrySimplify(path, first, split, toleranceSquared, points, limit - 1)
                && TrySimplify(path, split, last, toleranceSquared, points, limit);
        }

        public void Print(LayerSubMesh mesh, IntVec3 cell, float height)
        {
            // SunShadow.vert projects one vertex of each pair along the sun vector.
            // The zero-alpha vertex stays on the rock outline.
            float altitude = AltitudeLayer.Shadows.AltitudeFor();
            var projectedColor = new Color32(0, 0, 0, (byte)(255f * Mathf.Clamp01(height)));
            foreach (var contour in contours)
            {
                int start = mesh.verts.Count;
                foreach (var point in contour)
                {
                    var vertex = new Vector3(cell.x + point.x, altitude, cell.z + point.y);
                    mesh.verts.Add(vertex);
                    mesh.verts.Add(vertex);
                    mesh.colors.Add(default);
                    mesh.colors.Add(projectedColor);
                }

                int previous = mesh.verts.Count - 2;
                for (int next = start; next < mesh.verts.Count; next += 2)
                {
                    mesh.tris.Add(next);
                    mesh.tris.Add(previous);
                    mesh.tris.Add(previous + 1);
                    mesh.tris.Add(previous + 1);
                    mesh.tris.Add(next + 1);
                    mesh.tris.Add(next);
                    previous = next;
                }
            }
        }
    }
}
