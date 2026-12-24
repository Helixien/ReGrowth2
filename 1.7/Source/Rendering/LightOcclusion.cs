using RimWorld;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    // Full-height blockers cast to the edge of the light, unlike a piece of
    // furniture. Keep the geometry relative to the flame and reuse it until
    // a wall, door, roof, fog boundary or the source's range changes.
    internal sealed class LightOcclusion
    {
        private static readonly ConditionalWeakTable<Thing, LightOcclusion> cache = new();

        private static readonly int floorId = Shader.PropertyToID("_MainTex");
        internal readonly record struct FloorTile(IntVec3 Delta, int Index, float Falloff);
        internal readonly List<FloorTile> Floor = new();
        internal int Width => width;
        internal bool Overlaps { get; private set; }
        internal LightShadowMotion Motion;
        private Texture2D floorMask;

        private const byte Hidden = 0;
        private const byte Closed = 3;
        private const byte Open = 1;
        private const byte Reached = 2;

        private int extent;
        private int width;
        private int center;
        private float radius;
        private Vector3 offset;
        private byte[] cells;
        private bool dirty;
        private Mesh mesh;
        private bool hasShadow;

        // Only used while rebuilding on the map drawing thread.
        private Color32[] pixels;
        private bool upload;
        private static readonly Queue<int> frontier = new();
        private static readonly List<Vector2> intervals = new();
        private static readonly List<Vector3> vertices = new();
        private static readonly List<Color32> colors = new();
        private static readonly List<int> indices = new();

        internal static LightOcclusion For(Thing source, float radius, Vector3 offset)
        {
            var result = cache.GetOrCreateValue(source);
            if (result.radius != radius)
            {
                result.radius = radius;
                result.extent = Mathf.CeilToInt(radius);
                // Empty border keeps the flood fill inside this one light.
                result.width = 2 * result.extent + 3;
                result.cells = new byte[result.width * result.width];
                result.center = result.cells.Length / 2;
                result.dirty = true;
            }
            if (result.offset != offset)
            {
                result.offset = offset;
                result.dirty = true;
            }
            return result;
        }

        internal static void Clear()
        {
            foreach (var entry in cache)
            {
                if (entry.Value.mesh != null)
                    UnityEngine.Object.Destroy(entry.Value.mesh);
                if (entry.Value.floorMask != null)
                    UnityEngine.Object.Destroy(entry.Value.floorMask);
            }
            cache.Clear();
        }

        internal void Prepare(Map map, IntVec3 source, bool roofed)
        {
            int count = GenRadial.NumCellsInRadius(radius);
            for (int i = 1; i < count; i++)
            {
                var delta = GenRadial.RadialPattern[i];
                var cell = source + delta;
                // A roof edge limits the floor without casting a wall-shaped shadow.
                bool visible = cell.InBounds(map) && !cell.Fogged(map) && map.roofGrid.Roofed(cell) == roofed;
                var building = visible ? map.edificeGrid[cell] : null;
                bool blocked = building is Building_Door door ? !door.Open : building?.def.blockLight == true;
                SetCell(delta, visible, blocked);
            }

            if (dirty)
            {
                Rebuild(count);
                LightMix.Invalidate();
                dirty = false;
            }
        }

        private void SetCell(IntVec3 delta, bool visible, bool blocked)
        {
            int index = center + delta.z * width + delta.x;
            byte next = !visible ? Hidden : blocked ? Closed : Open;
            byte current = cells[index] == Reached ? Open : cells[index];
            if (next == current)
                return;
            cells[index] = next;
            dirty = true;
        }

        internal bool Draw(Vector3 origin, Material material, MaterialPropertyBlock light)
        {
            if (!hasShadow)
                return false;

            origin.y = AltitudeLayer.Shadows.AltitudeFor();
            Graphics.DrawMesh(mesh, Matrix4x4.Translate(origin), material, 0, null, 0, light);
            return true;
        }

        private void Rebuild(int count)
        {
            // A solid wall between two sealed rooms should never darken the
            // other room. Only shade floor connected to this source by open cells.
            for (int i = 0; i < cells.Length; i++)
                if (cells[i] == Reached)
                    cells[i] = Open;
            frontier.Clear();
            cells[center] = Reached;
            frontier.Enqueue(center);
            while (frontier.TryDequeue(out int index))
            {
                Visit(index + 1);
                Visit(index - 1);
                Visit(index + width);
                Visit(index - width);
            }

            UpdateFloor(count);
            vertices.Clear();
            colors.Clear();
            indices.Clear();
            // Each octant spans a cardinal axis to the adjacent diagonal.
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                {
                    Scan(x, z, false);
                    Scan(x, z, true);
                }

            hasShadow = indices.Count != 0;
            if (!hasShadow)
                return;
            mesh ??= new Mesh { name = "ReGrowth light wall shadows" };
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices, 0);
        }

        // The same connected cells select nearby casters and clip their projected
        // shadows. A pawn or piece of furniture can cast well beyond its own tile.
        private void UpdateFloor(int count)
        {
            if (floorMask == null || floorMask.width != width)
            {
                if (floorMask != null)
                    UnityEngine.Object.Destroy(floorMask);
                floorMask = new Texture2D(width, width, TextureFormat.RGBA32, false, true)
                {
                    name = "ReGrowth light floor",
                    filterMode = FilterMode.Bilinear
                };
            }

            if (pixels == null || pixels.Length != cells.Length)
                pixels = new Color32[cells.Length];
            Array.Clear(pixels);
            Floor.Clear();
            // Keep the original nearest-first draw order. The source's own tile
            // can receive a shadow but is never a caster for this light.
            for (int i = 0; i < count; i++)
            {
                var delta = GenRadial.RadialPattern[i];
                int index = center + delta.z * width + delta.x;
                if (cells[index] != Reached)
                    continue;
                // Use the game's unobstructed glow curve for the share. The
                // flood starts at distance 1 and charges 1.41 per diagonal.
                int x = Math.Abs(delta.x);
                int z = Math.Abs(delta.z);
                float distance = 1f + Math.Max(x, z) + 0.41f * Math.Min(x, z);
                float falloff = 0.6f * Mathf.Max(0f, 1f - distance / radius) + 0.4f / (distance * distance);
                Floor.Add(new FloorTile(delta, index, falloff));
            }
            upload = true;
        }

        // Alpha clips at walls and roof edges. Red stores the fraction of light
        // this source can remove. Only upload a changed mask.
        internal void UpdateShares(Map map, IntVec3 source, float intensity)
        {
            bool overlaps = false;
            foreach (var tile in Floor)
            {
                int index = map.cellIndices.CellToIndex(source + tile.Delta);
                float share = LightMix.Share(index, intensity * tile.Falloff, ref overlaps);
                byte value = (byte)Mathf.RoundToInt(255f * share);
                if (pixels[tile.Index].r != value)
                    upload = true;
                pixels[tile.Index] = new Color32(value, 0, 0, 255);
            }

            if (upload)
            {
                floorMask.SetPixels32(pixels);
                floorMask.Apply(false, false);
                upload = false;
            }
            Overlaps = overlaps;
        }

        internal void Bind(MaterialPropertyBlock light) => light.SetTexture(floorId, floorMask);

        private void Visit(int index)
        {
            if (cells[index] != Open)
                return;
            cells[index] = Reached;
            frontier.Enqueue(index);
        }

        private void Scan(int x, int z, bool swap)
        {
            int across = swap ? z * width : x;
            int forward = swap ? x : z * width;
            float acrossOffset = swap ? z * offset.z : x * offset.x;
            float forwardOffset = swap ? x * offset.x : z * offset.z;
            intervals.Clear();
            for (int row = 0; row <= extent; row++)
            {
                // With an off-center flame the diagonal can touch one extra cell.
                for (int col = row == 0 ? 1 : 0; col <= row + 1; col++)
                {
                    float u = col - acrossOffset;
                    float v = row - forwardOffset;
                    if (u - 0.5f >= v + 0.5f)
                        break;
                    byte state = cells[center + row * forward + col * across];
                    // Slopes of the two outermost corners as seen from the flame.
                    float lo = Math.Max(0f, (u - 0.5f) / (v + 0.5f));
                    float hi = row == 0 ? 1f : Math.Min(1f, (u + 0.5f) / (v - 0.5f));
                    if (state == Closed)
                        Block(lo, hi);
                    else if (state == Reached)
                    {
                        foreach (var range in intervals)
                            if (range.x < hi && range.y > lo)
                                AddCell(u, v, range, x, z, swap);
                    }
                }
            }
        }

        // Union blocked angles so adjacent wall cells cannot stack darkness.
        private static void Block(float lo, float hi)
        {
            for (int i = intervals.Count - 1; i >= 0; i--)
            {
                var range = intervals[i];
                if (lo > range.y || hi < range.x)
                    continue;
                lo = Math.Min(lo, range.x);
                hi = Math.Max(hi, range.y);
                intervals.RemoveAt(i);
            }
            intervals.Add(new Vector2(lo, hi));
        }

        private static void AddCell(float col, float row, Vector2 range, int x, int z, bool swap)
        {
            // Clip the square between the two rays. This retains a diagonal
            // boundary across a tile even when its center is in full light.
            Span<Vector2> polygon = stackalloc Vector2[6];
            Span<Vector2> scratch = stackalloc Vector2[6];
            polygon[0] = new Vector2(col - 0.5f, row - 0.5f);
            polygon[1] = new Vector2(col - 0.5f, row + 0.5f);
            polygon[2] = new Vector2(col + 0.5f, row + 0.5f);
            polygon[3] = new Vector2(col + 0.5f, row - 0.5f);
            int count = Clip(polygon[..4], scratch, range.x, 1);
            if (count < 3)
                return;
            count = Clip(scratch[..count], polygon, range.y, -1);
            if (count < 3)
                return;

            int start = vertices.Count;
            bool reverse = (x != z) != swap;
            for (int i = 0; i < count; i++)
            {
                var v = polygon[reverse ? count - 1 - i : i];
                vertices.Add(swap ? new Vector3(x * v.y, 0f, z * v.x) : new Vector3(x * v.x, 0f, z * v.y));
                // Already projected. Only the shader's radial falloff applies.
                colors.Add(default);
                if (i < 2)
                    continue;
                indices.Add(start);
                indices.Add(start + i - 1);
                indices.Add(start + i);
            }
        }

        private static int Clip(ReadOnlySpan<Vector2> input, Span<Vector2> output, float slope, int sign)
        {
            int count = 0;
            var a = input[^1];
            float da = sign * (a.x - a.y * slope);
            foreach (var b in input)
            {
                float db = sign * (b.x - b.y * slope);
                if ((da < 0f && db > 0f) || (da > 0f && db < 0f))
                    output[count++] = a + (b - a) * (da / (da - db));
                if (db >= 0f)
                    output[count++] = b;
                a = b;
                da = db;
            }
            return count;
        }
    }
}
