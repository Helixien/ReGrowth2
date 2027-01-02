using RimWorld;
using RimWorld.Planet;
using System.Collections.Generic;
using Verse;

namespace ReGrowthCore
{
    internal static class BiomeClusters
    {
        internal static List<int> Select(WorldGrid grid, BiomeDef biome, List<int> candidates, int min, int? max)
        {
            if (candidates.Count == 0) return candidates;

            // Avoid growing every capped patch from the lowest tile ID. Keep the world's
            // random stream untouched so the seed order cannot affect later biomes.
            if (max.HasValue)
            {
                Rand.PushState(Find.World.info.Seed ^ GenText.StableStringHash(biome.defName));
                try { candidates.Shuffle(); }
                finally { Rand.PopState(); }
            }

            var available = new bool[grid.TilesCount];
            foreach (int id in candidates) available[id] = true;

            var accepted = new List<int>();
            var patch = new List<int>();
            var neighbors = new List<PlanetTile>(6);
            int limit = max ?? int.MaxValue;
            foreach (int seed in candidates)
            {
                if (!available[seed]) continue;
                patch.Clear();
                patch.Add(seed);
                available[seed] = false;

                for (int i = 0; i < patch.Count; i++)
                {
                    neighbors.Clear();
                    grid.GetTileNeighbors(patch[i], neighbors);
                    foreach (var neighbor in neighbors)
                    {
                        int id = neighbor.tileId;
                        if (!available[id]) continue;
                        // Once full, leave the remaining adjacent tiles unchanged. Otherwise
                        // two accepted patches could join into a single oversized cluster.
                        available[id] = false;
                        if (patch.Count < limit) patch.Add(id);
                    }
                }
                if (patch.Count >= min) accepted.AddRange(patch);
            }
            return accepted;
        }
    }
}
