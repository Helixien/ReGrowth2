using RimWorld.Planet;
using System;
using Verse;

namespace ReGrowthCore
{
    internal static class BiomeTerrain
    {
        internal static void Apply(Tile tile, BiomeGenerationExtension settings)
        {
            if (settings.setTemperature.HasValue || settings.temperatureOffset != 0f)
            {
                tile.temperature = (settings.setTemperature ?? tile.temperature) + settings.temperatureOffset;
                tile.cachedMaxTemp = null;
                tile.cachedMinTemp = null;
            }
            if (settings.setRainfall.HasValue || settings.rainfallOffset != 0f)
                tile.rainfall = Math.Max(0f, (settings.setRainfall ?? tile.rainfall) + settings.rainfallOffset);
            if (settings.setSwampiness.HasValue || settings.swampinessOffset != 0f)
                tile.swampiness = Math.Min(1f, Math.Max(0f, (settings.setSwampiness ?? tile.swampiness) + settings.swampinessOffset));
            if (settings.setElevation.HasValue || settings.elevationOffset != 0f)
                tile.elevation = (settings.setElevation ?? tile.elevation) + settings.elevationOffset;
            if (settings.setNotWaterCovered && tile.WaterCovered)
                tile.elevation = 1f;

            var hills = settings.setHills ?? settings.spawnHills;
            if (hills == BiomesKitHilliness.Random || (hills == null && settings.randomizeHilliness))
            {
                // Preserve the original exclusive upper bound for setHills=Random.
                int min = (int)(settings.minRandomHills ?? BiomesKitHilliness.Flat);
                int max = (int)(settings.maxRandomHills ?? BiomesKitHilliness.Mountainous);
                int roll = hills.HasValue ? Rand.Range(min, max) : Rand.RangeInclusive(min, max);
                if (roll >= (int)Hilliness.Flat && roll <= (int)Hilliness.Mountainous)
                    hills = (BiomesKitHilliness)roll;
            }
            if (hills >= BiomesKitHilliness.Flat && hills <= BiomesKitHilliness.Impassable)
            {
                tile.hilliness = (Hilliness)hills.Value;
                tile.hillinessLabelCached = null;
            }
        }
    }
}
