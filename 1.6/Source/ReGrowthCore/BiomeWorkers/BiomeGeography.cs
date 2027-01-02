using RimWorld;
using RimWorld.Planet;
using System.Collections.Generic;

namespace ReGrowthCore
{
    // One instance per placement pass. Alternatives for the same tile reuse the same neighbors.
    internal sealed class BiomeGeography
    {
        private readonly WorldGrid grid;
        private readonly List<PlanetTile> neighbors = new List<PlanetTile>(6);
        private int currentTile = -1;
        private int oceanCount;
        private BiomeDistances distances;

        internal BiomeGeography(WorldGrid grid)
        {
            this.grid = grid;
        }

        internal bool HasRiver(int tileId) => grid.Surface[tileId].Rivers?.Count > 0;

        internal bool Matches(BiomeConditions rules, int tileId)
        {
            if (!MatchesNeighbors(rules, tileId)) return false;
            return !rules.UsesDistances || (distances ??= new BiomeDistances(grid)).Matches(rules, tileId);
        }

        private bool MatchesNeighbors(BiomeConditions rules, int tileId)
        {
            if (!rules.RequiresNeighbors) return true;

            if (currentTile != tileId)
            {
                currentTile = tileId;
                neighbors.Clear();
                grid.GetTileNeighbors(tileId, neighbors);
                oceanCount = 0;
                foreach (var neighbor in neighbors)
                    if (grid[neighbor].biome == BiomeDefOf.Ocean)
                        oceanCount++;
            }

            // Preserve BiomesKit's ocean-only definition for the two legacy counts.
            if (oceanCount < rules.minimumWaterNeighbors || neighbors.Count - oceanCount < rules.minimumLandNeighbors)
                return false;

            if (rules.coastal.HasValue && rules.coastal.Value != (oceanCount > 0 && !grid[tileId].WaterCovered))
                return false;

            if (rules.neighboringBiomes == null) return true;
            int matches = 0;
            foreach (var neighbor in neighbors)
                if (rules.neighboringBiomes.Contains(grid[neighbor].biome) && ++matches >= rules.minimumBiomeNeighbors)
                    return true;

            return false;
        }
    }
}
