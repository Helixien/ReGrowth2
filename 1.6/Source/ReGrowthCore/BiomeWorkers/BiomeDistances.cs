using RimWorld;
using RimWorld.Planet;
using System.Collections.Generic;

namespace ReGrowthCore
{
    // One breadth-first search per requested distance field, shared across anyOf groups.
    // The owning geography is discarded after this biome so later passes see new placements.
    internal sealed class BiomeDistances
    {
        private enum Origin { Coast, Border, Biome }

        private readonly WorldGrid grid;
        private readonly List<PlanetTile> neighbors = new List<PlanetTile>(6);
        private readonly Queue<int> frontier = new Queue<int>();
        private readonly Dictionary<BiomeDef, int[]> byBiome = new Dictionary<BiomeDef, int[]>();
        private int[] coast;
        private int[] border;

        internal BiomeDistances(WorldGrid grid)
        {
            this.grid = grid;
        }

        internal bool Matches(BiomeConditions rules, int id)
        {
            if (rules.minCoastDistance.HasValue || rules.maxCoastDistance.HasValue)
            {
                if (grid[id].WaterCovered) return false;
                coast ??= Measure(Origin.Coast);
                if (!InRange(coast[id], rules.minCoastDistance, rules.maxCoastDistance)) return false;
            }

            if (rules.minBorderDistance.HasValue || rules.maxBorderDistance.HasValue)
            {
                if (grid[id].WaterCovered) return false;
                border ??= Measure(Origin.Border);
                if (!InRange(border[id], rules.minBorderDistance, rules.maxBorderDistance)) return false;
            }

            if (rules.biomeDistances == null) return true;
            foreach (var range in rules.biomeDistances)
            {
                if (!byBiome.TryGetValue(range.biome, out var distances))
                    byBiome[range.biome] = distances = Measure(Origin.Biome, range.biome);
                if (!InRange(distances[id], range.min, range.max)) return false;
            }
            return true;
        }

        // An unreachable target satisfies a minimum separation but never a maximum distance.
        private static bool InRange(int distance, int? min, int? max) =>
            distance < 0 ? !max.HasValue : distance >= (min ?? 0) && distance <= (max ?? int.MaxValue);

        private int[] Measure(Origin origin, BiomeDef target = null)
        {
            var distances = new int[grid.TilesCount];
            for (int id = 0; id < distances.Length; id++)
            {
                bool source = origin == Origin.Biome ? grid[id].biome == target : IsEdge(id, origin);
                distances[id] = source ? 0 : -1;
                if (source) frontier.Enqueue(id);
            }

            while (frontier.Count > 0)
            {
                int id = frontier.Dequeue();
                neighbors.Clear();
                grid.GetTileNeighbors(id, neighbors);
                foreach (var neighbor in neighbors)
                {
                    int next = neighbor.tileId;
                    if (distances[next] >= 0) continue;
                    if (origin != Origin.Biome && grid[next].WaterCovered) continue;
                    if (origin == Origin.Border && grid[next].biome != grid[id].biome) continue;
                    distances[next] = distances[id] + 1;
                    frontier.Enqueue(next);
                }
            }
            return distances;
        }

        private bool IsEdge(int id, Origin origin)
        {
            Tile tile = grid[id];
            if (tile.WaterCovered) return false;
            neighbors.Clear();
            grid.GetTileNeighbors(id, neighbors);
            foreach (var neighbor in neighbors)
            {
                Tile other = grid[neighbor];
                if (origin == Origin.Coast ? other.biome == BiomeDefOf.Ocean
                    : !other.WaterCovered && other.biome != tile.biome) return true;
            }
            return false;
        }
    }
}
