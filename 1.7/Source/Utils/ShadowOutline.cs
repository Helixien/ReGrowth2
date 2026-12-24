using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    internal sealed class ShadowOutline
    {
        // Two vertices per point must fit in a 16-bit mesh for a 17x17 section.
        private const int MaxPointsPerCell = 96;
        private const float InitialTolerance = 0.8f;
        private const byte North = 1;
        private const byte East = 2;
        private const byte South = 4;
        private const byte West = 8;

        private readonly Vector2[][] contours;
        private Dictionary<(byte height, bool fade, bool flip), Mesh> meshes;
        public static readonly ShadowOutline Rectangle = new(
            [[Vector2.zero, Vector2.up, Vector2.one, Vector2.right]]);

        private ShadowOutline(Vector2[][] contours)
        {
            this.contours = contours;
        }

        public static ShadowOutline Trace(bool[] solid, int size)
        {
            // A fully opaque sprite can still be larger than its vanilla shadow box.
            if (System.Array.IndexOf(solid, false) < 0)
                return Rectangle;
            if (System.Array.IndexOf(solid, true) < 0)
                return null;

            // Coarsen detailed outlines before falling back to vanilla.
            // The fifth pass fits dense four-way razor wire into the same vertex budget.
            float tolerance = InitialTolerance;
            for (int pass = 0; pass < 5; pass++, tolerance *= 1.5f)
            {
                if (TryTrace(solid, size, tolerance, out var outline))
                    return outline;
            }
            return null;
        }

        private static bool TryTrace(bool[] solid, int size, float tolerance, out ShadowOutline outline)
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
                outline = new ShadowOutline(contours.ToArray());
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
            var origin = new Vector3(cell.x, AltitudeLayer.Shadows.AltitudeFor(), cell.z);
            Append(mesh, origin, Vector3.right, Vector3.forward, ProjectedColor(height, false), false);
        }

        private static Color32 ProjectedColor(float height, bool fade)
        {
            // Both vanilla shaders project alpha along the sun vector. SunShadowFade
            // also interpolates from shadow colour to white using the red channel.
            return new Color32(fade ? (byte)255 : (byte)0, 0, 0, (byte)(255f * Mathf.Clamp01(height)));
        }

        public void PrintSprite(LayerSubMesh mesh, Vector3 center, Quaternion rotation, Vector2 size,
            bool flip, float height, bool fade)
        {
            var right = rotation * Vector3.right * (flip ? -size.x : size.x);
            var up = rotation * Vector3.forward * size.y;
            center.y = AltitudeLayer.Shadows.AltitudeFor();
            Append(mesh, center - (right + up) * 0.5f, right, up, ProjectedColor(height, fade), flip);
        }

        // Moving panels and realtime buildings reuse a unit mesh. Their draw
        // matrix supplies position, size and rotation without rebuilding it.
        public Mesh GetMesh(float height, bool fade, bool flip)
        {
            var color = ProjectedColor(height, fade);
            var key = (color.a, fade, flip);
            meshes ??= new();
            if (!meshes.TryGetValue(key, out var result))
            {
                result = new Mesh { name = "ReGrowth structure shadow" };
                var mesh = new LayerSubMesh(result, null, null);
                var right = flip ? Vector3.left : Vector3.right;
                Append(mesh, (right + Vector3.forward) * -0.5f, right, Vector3.forward, color, flip);
                mesh.FinalizeMesh(MeshParts.Verts | MeshParts.Tris | MeshParts.Colors);
                result.bounds = new Bounds(Vector3.zero, Vector3.one * 1000f);
                meshes.Add(key, result);
            }
            return result;
        }

        private void Append(LayerSubMesh mesh, Vector3 origin, Vector3 right, Vector3 up,
            Color32 projectedColor, bool flip)
        {
            foreach (var contour in contours)
            {
                int start = mesh.verts.Count;
                // Reverse mirrored contours so back-face culling keeps the outward faces.
                for (int i = 0; i < contour.Length; i++)
                {
                    var point = contour[flip ? contour.Length - 1 - i : i];
                    var vertex = origin + right * point.x + up * point.y;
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
