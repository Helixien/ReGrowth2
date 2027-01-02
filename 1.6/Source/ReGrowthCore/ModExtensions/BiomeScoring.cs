using RimWorld;
using RimWorld.Planet;
using Verse;

namespace ReGrowthCore
{
    public class BiomeScoring
    {
        public BiomeDef inheritScoreFrom;
        public float baseScore;
        public float temperatureWeight;
        public float rainfallWeight;
        public float elevationWeight;
        public float swampinessWeight;
        public float? minNoise;
        public float? maxNoise;
        public float noiseWeight;
        public float rejectionScore;
        public float surfaceRejectionScore = -100f;
        public float? noiseRejectionScore;

        public HillinessBonuses hillinessBonuses;
        public SimpleCurve temperatureCurve;
        public SimpleCurve rainfallCurve;
        public SimpleCurve elevationCurve;
        public SimpleCurve swampinessCurve;
        public SimpleCurve latitudeCurve;

        internal float GetScore(BiomeGenerationExtension settings, BiomeDef biome, Tile tile, PlanetTile planetTile)
        {
            if (!settings.CanGenerate(biome)) return 0f;
            if (!settings.AllowsSurface(tile))
                return surfaceRejectionScore;

            float latitude = settings.UsesLatitude || latitudeCurve != null
                ? Find.WorldGrid.LongLatOf(planetTile).y
                : 0f;
            if (!settings.MatchesTile(tile) || !settings.AllowsLatitude(latitude)
                || !settings.MatchesAlternatives(tile, latitude))
                return rejectionScore;

            float inherited = 0f;
            if (inheritScoreFrom != null)
            {
                var worker = inheritScoreFrom.Worker;
                if (!worker.CanPlaceOnLayer(inheritScoreFrom, planetTile.Layer)) return rejectionScore;
                inherited = worker.GetScore(inheritScoreFrom, tile, planetTile);
                if (inherited <= 0f) return rejectionScore;
            }

            float noise = 0f;
            if (minNoise.HasValue || maxNoise.HasValue || noiseWeight != 0f)
            {
                var pattern = settings.GetNoise(biome, planetTile.tileId);
                noise = pattern.GetValue(Find.WorldGrid.GetTileCenter(planetTile.tileId));
                if (!settings.InRange(noise, minNoise ?? float.MinValue, maxNoise ?? float.MaxValue, BiomeLimit.Noise))
                    return noiseRejectionScore ?? rejectionScore;
            }

            float score = inherited + baseScore
                + tile.temperature * temperatureWeight
                + tile.rainfall * rainfallWeight
                + tile.elevation * elevationWeight
                + tile.swampiness * swampinessWeight
                + noise * noiseWeight;

            if (hillinessBonuses != null) score += hillinessBonuses.For(tile.hilliness);
            if (temperatureCurve != null) score += temperatureCurve.Evaluate(tile.temperature);
            if (rainfallCurve != null) score += rainfallCurve.Evaluate(tile.rainfall);
            if (elevationCurve != null) score += elevationCurve.Evaluate(tile.elevation);
            if (swampinessCurve != null) score += swampinessCurve.Evaluate(tile.swampiness);
            if (latitudeCurve != null) score += latitudeCurve.Evaluate(latitude);
            return score;
        }
    }

    public class HillinessBonuses
    {
        public float flat;
        public float smallHills;
        public float largeHills;
        public float mountainous;
        public float impassable;

        internal float For(Hilliness hills) => hills switch
        {
            Hilliness.Flat => flat,
            Hilliness.SmallHills => smallHills,
            Hilliness.LargeHills => largeHills,
            Hilliness.Mountainous => mountainous,
            Hilliness.Impassable => impassable,
            _ => 0f
        };
    }
}
