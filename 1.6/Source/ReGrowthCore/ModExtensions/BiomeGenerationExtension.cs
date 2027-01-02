using RimWorld;
using RimWorld.Planet;
using System;
using System.Collections.Generic;
using Verse;
using Verse.Noise;

namespace ReGrowthCore
{
    public class BiomeGenerationExtension : BiomeConditions
    {
        // With scoring, UniversalBiomeWorker competes during normal biome selection.
        // Omit it to keep BiomesKit's late replacement pass.
        public BiomeScoring scoring;

        public List<BiomeDef> spawnOnBiomes = new List<BiomeDef>();
        public int? biomePriority;
        public int frequency = 100;
        public int minClusterSize = 1;
        public int? maxClusterSize;

        public bool allowOnLand = true;
        public bool allowOnWater;
        public bool setNotWaterCovered;

        public List<BiomeConditions> anyOf;
        public BiomeDef noiseSource;
        public bool usePerlin;
        public float perlinCulling = 0.99f;
        public bool includePerlinCulling;
        public int? perlinCustomSeed;
        public bool useAlternativePerlinSeedPreset;
        public double perlinFrequency;
        public double perlinLacunarity;
        public double perlinPersistence;
        public int perlinOctaves;
        public QualityMode perlinQuality = QualityMode.Low;

        public float? setTemperature;
        public float? setRainfall;
        public float? setSwampiness;
        public float? setElevation;
        public float temperatureOffset;
        public float rainfallOffset;
        public float swampinessOffset;
        public float elevationOffset;
        public BiomesKitHilliness? setHills;
        public BiomesKitHilliness? spawnHills;
        public bool randomizeHilliness;
        public BiomesKitHilliness? minRandomHills = BiomesKitHilliness.Flat;
        public BiomesKitHilliness? maxRandomHills = BiomesKitHilliness.Mountainous;

        internal bool AllowsSurface(Tile tile) => tile.WaterCovered ? allowOnWater : allowOnLand;

        internal bool UsesLatitude => HasLatitude || anyOf?.Exists(group => group.HasLatitude) == true;
        internal bool LimitClusters => minClusterSize > 1 || maxClusterSize.HasValue;
        internal bool DeferTerrain => LimitClusters || UsesDistances || anyOf?.Exists(group => group.UsesDistances) == true;
        internal bool DeferPlacement => coastal.HasValue || neighboringBiomes != null
            || anyOf?.Exists(group => group.RequiresNeighbors) == true;

        internal bool ModifiesTerrain => setElevation.HasValue || setHills.HasValue || spawnHills.HasValue
            || randomizeHilliness || setNotWaterCovered || setTemperature.HasValue || setRainfall.HasValue
            || setSwampiness.HasValue || temperatureOffset != 0f || rainfallOffset != 0f
            || swampinessOffset != 0f || elevationOffset != 0f;

        internal bool MatchesAlternatives(Tile tile, float latitude, BiomeGeography geography = null, int tileId = -1)
        {
            if (anyOf == null) return true;
            foreach (var group in anyOf)
            {
                if (!group.MatchesTile(tile) || !group.AllowsLatitude(latitude)) continue;
                if (group.needRiver && (geography == null || !geography.HasRiver(tileId))) continue;
                if ((group.RequiresNeighbors || group.UsesDistances) &&
                    (geography == null || !geography.Matches(group, tileId))) continue;
                return true;
            }
            return false;
        }

        private BiomeDef sharedPattern;
        private BiomeGenerationExtension sharedSettings;
        private bool validated;
        private bool placementDisabled;

        internal bool CanGenerate(BiomeDef biome)
        {
            // Definitions loaded after startup also need cycle checks before calling another worker.
            if (!validated) Validate(biome);
            return !placementDisabled;
        }

        internal ModuleBase GetNoise(BiomeDef biome, int tileId)
        {
            if (sharedPattern != null)
                return sharedSettings?.usePerlin == true ? sharedSettings.GetPerlin(tileId) : BiomePerlin.GetNoiseFor(sharedPattern);

            return usePerlin ? GetPerlin(tileId) : BiomePerlin.GetNoiseFor(biome);
        }

        // Resolve chains once, after legacy definitions have been converted. Score inheritance
        // still visits each worker because every intermediate biome has its own filters and bonus.
        private static BiomeDef ResolveSource(BiomeDef biome, BiomeDef source, Func<BiomeGenerationExtension, BiomeDef> next)
        {
            var visited = new HashSet<BiomeDef> { biome };
            while (visited.Add(source))
            {
                var settings = source.GetModExtension<BiomeGenerationExtension>();
                var parent = settings == null ? null : next(settings);
                if (parent == null) return source;
                source = parent;
            }
            return null;
        }

        private Perlin perlin;
        private int cachedSeed;

        internal Perlin GetPerlin(int tileId)
        {
            int seed = perlinCustomSeed ?? (useAlternativePerlinSeedPreset ? tileId : Find.World.info.Seed);
            if (perlin == null || seed != cachedSeed)
            {
                // Legacy BiomesKitControl uses zero for unspecified parameters.
                perlin = new Perlin(perlinFrequency > 0 ? perlinFrequency : 0.1,
                    perlinLacunarity > 0 ? perlinLacunarity : 10,
                    perlinPersistence > 0 ? perlinPersistence : 0.6,
                    perlinOctaves is > 0 and <= 30 ? perlinOctaves : 12, seed, perlinQuality);
                cachedSeed = seed;
            }
            return perlin;
        }

        private void ResolveSources(BiomeDef biome, Action<string> warn)
        {
            if (noiseSource != null)
            {
                sharedPattern = ResolveSource(biome, noiseSource, settings => settings.noiseSource);
                if (sharedPattern == null)
                {
                    warn("Circular noiseSource reference. Placement disabled.");
                    placementDisabled = true;
                }
                sharedSettings = sharedPattern?.GetModExtension<BiomeGenerationExtension>();
                if (usePerlin) warn("noiseSource overrides the local Perlin settings.");
            }

            if (scoring?.inheritScoreFrom == null) return;
            var parent = ResolveSource(biome, scoring.inheritScoreFrom, settings => settings.scoring?.inheritScoreFrom);
            if (parent == null)
            {
                warn("Circular inheritScoreFrom reference. Placement disabled.");
                placementDisabled = true;
            }
            else if (parent.workerClass == null || (parent.workerClass == typeof(UniversalBiomeWorker)
                && parent.GetModExtension<BiomeGenerationExtension>()?.scoring == null))
            {
                warn($"Cannot inherit a score from {parent} without a scoring worker. Placement disabled.");
                placementDisabled = true;
            }
        }

        internal void Validate(BiomeDef biome)
        {
            void Warn(string message) => Log.Warning($"[BiomesKit] XML Config Error: {biome}: {message}");

            ResolveSources(biome, Warn);
            ValidateConditions(Warn);
            if (!ValidDistances(Warn)) placementDisabled = true;
            if (minClusterSize < 1 || maxClusterSize < minClusterSize)
            {
                Warn("Cluster sizes must be positive and minClusterSize cannot exceed maxClusterSize. Placement disabled.");
                placementDisabled = true;
            }
            var hills = setHills ?? spawnHills;
            if ((hills == BiomesKitHilliness.Random || (hills == null && randomizeHilliness)) &&
                (minRandomHills < BiomesKitHilliness.Flat || maxRandomHills > BiomesKitHilliness.Mountainous ||
                 minRandomHills > maxRandomHills))
            {
                Warn("Random hill bounds must be ordered from Flat to Mountainous. Placement disabled.");
                placementDisabled = true;
            }
            if (anyOf != null)
            {
                if (anyOf.Count == 0) Warn("Empty anyOf prevents placement.");
                for (int i = 0; i < anyOf.Count; i++)
                {
                    void WarnGroup(string message) => Warn($"anyOf entry {i + 1}: {message}");
                    anyOf[i].ValidateConditions(WarnGroup);
                    if (!anyOf[i].ValidDistances(WarnGroup)) placementDisabled = true;
                }
            }

            if (scoring != null)
            {
                if (!typeof(UniversalBiomeWorker).IsAssignableFrom(biome.workerClass))
                    Warn("scoring requires ReGrowthCore.UniversalBiomeWorker.");
                if (spawnOnBiomes.Count > 0 || biomePriority != null || frequency != 100)
                    Warn("Late placement rules are ignored when scoring is enabled.");
                if (coastal.HasValue || neighboringBiomes != null || UsesDistances || LimitClusters)
                {
                    Warn("Coast, neighbor, distance and cluster rules require late placement. Remove scoring to enable placement.");
                    placementDisabled = true;
                }
                if (needRiver || minimumWaterNeighbors > 0 || minimumLandNeighbors > 0)
                    Warn("River and land or water neighbor counts are ignored during scoring.");
                if (anyOf?.Exists(group => group.needRiver || group.RequiresNeighbors || group.UsesDistances) == true)
                    Warn("anyOf entries requiring rivers, neighbors or distances cannot match during scoring.");
                if (scoring.minNoise > scoring.maxNoise)
                    Warn("minNoise exceeds maxNoise.");
                if (perlinCulling != 0.99f || includePerlinCulling)
                    Warn("Scoring uses minNoise and maxNoise instead of perlinCulling.");
            }

            var targets = new HashSet<BiomeDef>();
            foreach (var target in spawnOnBiomes)
                if (!targets.Add(target)) Warn($"spawnOnBiomes includes {target} twice.");

            if (!allowOnLand && !allowOnWater)
                Warn("Biome is disallowed on both land and water and will never spawn.");
            if (setSwampiness < 0f || setSwampiness > 1f || setRainfall < 0f)
                Warn("Rainfall is clamped to at least 0 and swampiness to the range 0 to 1.");
            if (frequency < 0 || frequency > 100)
                Warn("frequency must be between 0 and 100.");
            if (!usePerlin && (useAlternativePerlinSeedPreset || perlinCustomSeed != null ||
                perlinFrequency != 0 || perlinLacunarity != 0 || perlinPersistence != 0 ||
                perlinOctaves != 0 || perlinQuality != QualityMode.Low))
                Warn("Custom Perlin settings require usePerlin.");
            if (perlinFrequency < 0 || perlinLacunarity < 0 || perlinPersistence < 0 || perlinOctaves < 0 || perlinOctaves > 30)
                Warn("Perlin parameters cannot be negative and perlinOctaves cannot exceed 30.");
            validated = true;
        }
    }
}
