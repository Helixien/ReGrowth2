using HarmonyLib;
using System;
using System.Collections.Generic;
using Unity.Collections;
using Verse;
using Verse.Glow;

namespace ReGrowthCore
{
    // One scratch grid for the current map. Participating lights add their
    // potential illumination. Their own wall and object meshes account for
    // what gets blocked. Ordinary lights add only the glow that reached a tile.
    internal static class LightMix
    {
        private struct Cell
        {
            public float Total;
            public int IndoorGlow;
            public bool Drawn;
        }

        private static Cell[] cells;
        private static readonly Dictionary<int, LightOcclusion> casters = new();
        private static CellRect bounds;
        private static int mapId;
        private static int registeredCount;
        private static bool dirty = true;

        internal static void Invalidate() => dirty = true;

        internal static bool NeedsUpdate(Map map)
        {
            // Deregistering the last lamp can remove it from the list before
            // the next glow update, even if no remaining light needs a rebuild.
            var grid = map.glowGrid;
            int count = grid != null && lights(grid).IsCreated ? lights(grid).Length : 0;
            bool changed = dirty || mapId != map.uniqueID || count != registeredCount;
            registeredCount = count;
            return changed;
        }

        internal static void Clear()
        {
            dirty = true;
            cells = null;
            casters.Clear();
        }

        internal static void Begin(Map map)
        {
            dirty = false;
            mapId = map.uniqueID;
            int count = map.cellIndices.NumGridCells;
            if (cells == null || cells.Length != count)
                cells = new Cell[count];
            else
                Array.Clear(cells);
            casters.Clear();
        }

        internal static void Add(Map map, int id, IntVec3 position, LightOcclusion occlusion, float intensity)
        {
            var rect = CellRect.CenteredOn(position, occlusion.Width / 2);
            bounds = casters.Count == 0 ? rect : bounds.Encapsulate(rect);
            casters.Add(id, occlusion);
            occlusion.ClearGlow();
            foreach (var tile in occlusion.Floor)
            {
                int index = map.cellIndices.CellToIndex(position + tile.Delta);
                cells[index].Total += intensity * tile.Falloff;
            }
        }

        // Subtract before clamping. The emitting light must never wash out
        // its own shadow, even if the combined room light is saturated.
        internal static byte OtherGlow(int index, byte own) =>
            (byte)Math.Clamp(cells[index].IndoorGlow - own, 0, 255);

        internal static float Share(int index, float own, ref bool overlaps)
        {
            ref var cell = ref cells[index];
            overlaps |= cell.Drawn;
            cell.Drawn = true;
            return cell.Total > 0f ? own / cell.Total : 1f;
        }

        // RimWorld 1.7's public VisualGlowAt has already combined and clamped
        // every light. Read the same per-source buffers as GlowGrid's combine
        // job for actual illumination, separate from the potential shadow shares.
        private static readonly AccessTools.FieldRef<GlowGrid, NativeList<GlowLight>> lights =
            AccessTools.FieldRefAccess<GlowGrid, NativeList<GlowLight>>("lights");
        private static readonly AccessTools.FieldRef<GlowGrid, object> glowPool =
            AccessTools.FieldRefAccess<GlowGrid, object>("glowPool");
        private static readonly AccessTools.FieldRef<object, NativeList<LocalGlowArea>> areas =
            AccessTools.FieldRefAccess<NativeList<LocalGlowArea>>(AccessTools.Field(typeof(GlowGrid), "glowPool").FieldType, "pool");

        internal static void AddGlow(Map map)
        {
            var grid = map.glowGrid;
            if (grid == null || !lights(grid).IsCreated)
                return;

            // These native lists belong to the game. Never retain a copy
            // across frames or write to a light, even when it is dirty.
            var active = lights(grid);
            var pool = areas(glowPool(grid));
            bounds.ClipInsideMap(map);
            for (int i = 0; i < active.Length; i++)
            {
                var lamp = active[i];
                if (lamp.dirty)
                    continue;

                var rect = lamp.AffectedRect;
                if (!bounds.Overlaps(rect) || !lamp.position.InBounds(map) || lamp.position.Fogged(map))
                    continue;

                var area = pool[lamp.localGlowPoolIndex];
                if (!area.inUse)
                    continue;
                LightOcclusion caster = null;
                if (!lamp.isTerrain && !lamp.isCustom)
                    casters.TryGetValue(lamp.id, out caster);
                bool roofed = map.roofGrid.Roofed(lamp.position);
                if (!roofed && caster != null)
                    continue;
                foreach (var tile in rect.ClipInsideRect(bounds))
                {
                    int index = map.cellIndices.CellToIndex(tile);
                    if (cells[index].Total <= 0f || map.roofGrid.Roofed(tile) != roofed)
                        continue;

                    var color = area.colors[lamp.WorldToLocalIndex(tile)];
                    byte glow = Math.Max(color.r, Math.Max(color.g, color.b));
                    if (roofed)
                    {
                        cells[index].IndoorGlow += glow;
                        caster?.SetGlow(tile - lamp.position, glow);
                    }
                    if (caster == null)
                        cells[index].Total += glow;
                }
            }
        }
    }
}
