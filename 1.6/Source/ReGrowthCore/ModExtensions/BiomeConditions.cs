using RimWorld;
using RimWorld.Planet;
using System;
using System.Collections.Generic;
using Verse;

namespace ReGrowthCore
{
    public enum BiomeLimit { Temperature, Rainfall, Elevation, Swampiness, Hilliness, Latitude, Noise }

    public class BiomeDistance
    {
        public BiomeDef biome;
        public int min;
        public int? max;
    }

    // The root rules and each anyOf alternative use the same bounds and defaults.
    public class BiomeConditions : DefModExtension
    {
        public bool needRiver;
        public int minimumWaterNeighbors;
        public int minimumLandNeighbors;
        public bool? coastal;
        public List<BiomeDef> neighboringBiomes;
        public int minimumBiomeNeighbors = 1;
        public int? minCoastDistance;
        public int? maxCoastDistance;
        public int? minBorderDistance;
        public int? maxBorderDistance;
        public List<BiomeDistance> biomeDistances;

        public float minTemperature = -999;
        public float maxTemperature = 999;
        public float minRainfall = -9999;
        public float maxRainfall = 9999;
        public float minElevation = -9999;
        public float maxElevation = 9999;
        public float minSwampiness = float.MinValue;
        public float maxSwampiness = float.MaxValue;
        public Hilliness minHilliness = Hilliness.Flat;
        public Hilliness maxHilliness = Hilliness.Impassable;
        public List<BiomeLimit> exclusiveMin;
        public List<BiomeLimit> exclusiveMax;

        private const float UnsetLatitude = -9999;
        public float minNorthLatitude = UnsetLatitude;
        public float maxNorthLatitude = UnsetLatitude;
        public float minSouthLatitude = UnsetLatitude;
        public float maxSouthLatitude = UnsetLatitude;

        internal bool RequiresNeighbors => coastal.HasValue || neighboringBiomes != null
            || minimumWaterNeighbors > 0 || minimumLandNeighbors > 0;

        internal bool UsesDistances => minCoastDistance.HasValue || maxCoastDistance.HasValue
            || minBorderDistance.HasValue || maxBorderDistance.HasValue || biomeDistances?.Count > 0;

        internal bool InRange(float value, float min, float max, BiomeLimit limit)
        {
            return value >= min && value <= max
                && !(value == min && exclusiveMin?.Contains(limit) == true)
                && !(value == max && exclusiveMax?.Contains(limit) == true);
        }

        internal bool MatchesTile(Tile tile)
        {
            return InRange(tile.temperature, minTemperature, maxTemperature, BiomeLimit.Temperature)
                && InRange(tile.rainfall, minRainfall, maxRainfall, BiomeLimit.Rainfall)
                && InRange(tile.elevation, minElevation, maxElevation, BiomeLimit.Elevation)
                && InRange(tile.swampiness, minSwampiness, maxSwampiness, BiomeLimit.Swampiness)
                && InRange((int)tile.hilliness, (int)minHilliness, (int)maxHilliness, BiomeLimit.Hilliness);
        }

        private bool NorthSet => minNorthLatitude != UnsetLatitude || maxNorthLatitude != UnsetLatitude;
        private bool SouthSet => minSouthLatitude != UnsetLatitude || maxSouthLatitude != UnsetLatitude;
        internal bool HasLatitude => NorthSet || SouthSet;

        // Both XML ranges use positive degrees. A missing endpoint extends to the equator or pole.
        internal bool AllowsLatitude(float latitude)
        {
            if (!HasLatitude) return true;
            bool north = latitude >= 0f;
            if (north ? !NorthSet : !SouthSet) return false;

            float min = north ? minNorthLatitude : minSouthLatitude;
            float max = north ? maxNorthLatitude : maxSouthLatitude;
            return InRange(Math.Abs(latitude), min == UnsetLatitude ? 0f : min,
                max == UnsetLatitude ? 90f : max, BiomeLimit.Latitude);
        }

        internal bool ValidDistances(Action<string> warn)
        {
            bool Check(int? min, int? max, string field)
            {
                if ((min ?? 0) >= 0 && (min ?? 0) <= (max ?? int.MaxValue)) return true;
                warn($"Invalid {field} distance. Use nonnegative tile counts with minimum at most maximum.");
                return false;
            }

            if (!Check(minCoastDistance, maxCoastDistance, "coast") ||
                !Check(minBorderDistance, maxBorderDistance, "border")) return false;

            if (biomeDistances == null) return true;
            foreach (var range in biomeDistances)
            {
                if (range?.biome == null)
                {
                    warn("Each biomeDistances entry requires a biome.");
                    return false;
                }
                if (!Check(range.min, range.max, range.biome.defName)) return false;
            }
            return true;
        }

        internal void ValidateConditions(Action<string> Warn)
        {
            void CheckLatitude(float min, float max, string side)
            {
                if (min == UnsetLatitude) min = 0f;
                if (max == UnsetLatitude) max = 90f;
                if (min < 0 || max > 90 || min > max)
                    Warn($"Invalid {side} latitude range. Use positive degrees from 0 to 90.");
            }

            if (minTemperature > maxTemperature) Warn("minTemperature exceeds maxTemperature.");
            if (minRainfall > maxRainfall) Warn("minRainfall exceeds maxRainfall.");
            if (minElevation > maxElevation) Warn("minElevation exceeds maxElevation.");
            if (minSwampiness > maxSwampiness) Warn("minSwampiness exceeds maxSwampiness.");
            if (minHilliness > maxHilliness) Warn("minHilliness exceeds maxHilliness.");
            if (NorthSet) CheckLatitude(minNorthLatitude, maxNorthLatitude, "north");
            if (SouthSet) CheckLatitude(minSouthLatitude, maxSouthLatitude, "south");
            if (neighboringBiomes?.Count == 0)
                Warn("neighboringBiomes must contain at least one biome.");
            if (minimumBiomeNeighbors != 1 && neighboringBiomes == null)
                Warn("minimumBiomeNeighbors requires neighboringBiomes.");
            if (minimumBiomeNeighbors < 1 || minimumBiomeNeighbors > 6)
                Warn("minimumBiomeNeighbors must be between 1 and 6.");
            if (minimumLandNeighbors < 0 || minimumWaterNeighbors < 0 ||
                minimumLandNeighbors + minimumWaterNeighbors > 6)
                Warn("Land and water neighbor counts must be nonnegative and total at most 6.");
        }
    }
}
