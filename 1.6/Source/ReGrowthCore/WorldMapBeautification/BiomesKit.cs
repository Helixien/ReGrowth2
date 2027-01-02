using RimWorld;
using RimWorld.Planet;
using System.Collections.Generic;
using System.Linq;
using Verse;
using Verse.Noise;

namespace ReGrowthCore
{
	public class UniversalBiomeWorker : BiomeWorker
	{
		public override float GetScore(BiomeDef biome, Tile tile, PlanetTile planetTile)
		{
			var settings = biome.GetModExtension<BiomeGenerationExtension>();
			return settings?.scoring?.GetScore(settings, biome, tile, planetTile) ?? 0f;
		}
	}

	public enum BiomesKitHilliness
	{
		Undefined,
		Flat,
		SmallHills,
		LargeHills,
		Mountainous,
		Impassable,
		Random,
		Valley
	}

	[StaticConstructorOnStartup]
	public static class ErrorLogs
	{
		static ErrorLogs()
		{
			foreach (BiomeDef biome in DefDatabase<BiomeDef>.AllDefsListForReading)
				biome.GetModExtension<BiomesKitControl>()?.AddMissingExtensions(biome);

			foreach (BiomeDef biome in DefDatabase<BiomeDef>.AllDefsListForReading)
			{
				biome.GetModExtension<WorldMapExtension>()?.Validate(biome);
				biome.GetModExtension<BiomeGenerationExtension>()?.Validate(biome);
			}
		}
	}

	public class LateBiomeWorker : WorldGenStep
	{
		public static ModuleBase PerlinNoise = null;
		public bool validForPrinting = true;
		public override int SeedPart => 123456789;

		public override void GenerateFresh(string seed, PlanetLayer layer)
		{
			// Stable ordering lets later passes target biomes placed by earlier passes.
			var biomes = DefDatabase<BiomeDef>.AllDefsListForReading
				.Select(def => (def, settings: def.GetModExtension<BiomeGenerationExtension>()))
				.Where(entry => entry.settings != null && entry.settings.CanGenerate(entry.def))
				.OrderBy(entry => entry.settings.biomePriority is 2 or 3 ? entry.settings.biomePriority.Value : 1);

			Dictionary<BiomeDef, BiomeGenerationExtension> scoredTerrain = null;
			foreach (var entry in biomes)
			{
				if (entry.settings.scoring == null)
					PlaceBiome(entry.def, entry.settings);
				else if (entry.settings.ModifiesTerrain)
				{
					scoredTerrain ??= new Dictionary<BiomeDef, BiomeGenerationExtension>();
					scoredTerrain[entry.def] = entry.settings;
				}
			}

			// Only adjust scored tiles that survived all replacements. Never re-score a modified tile.
			if (scoredTerrain == null) return;
			foreach (Tile tile in layer.Tiles)
				if (scoredTerrain.TryGetValue(tile.biome, out var settings))
					BiomeTerrain.Apply(tile, settings);
		}

		private static void PlaceBiome(BiomeDef biome, BiomeGenerationExtension settings)
		{
			bool spawnsBiome = typeof(UniversalBiomeWorker).IsAssignableFrom(biome.workerClass);
			bool altersTerrain = settings.ModifiesTerrain;
			if (!spawnsBiome && !altersTerrain)
				return;

			WorldGrid grid = Find.WorldGrid;
			var geography = new BiomeGeography(grid);
			bool usesLatitude = settings.UsesLatitude;
			double chance = System.Math.Pow(settings.frequency, 2) / 10000d;

			// Keep legacy hill rolls in tile order. Distance and cluster filters must also
			// defer terrain changes until the final set of tiles is known.
			bool deferTerrain = settings.DeferTerrain;
			var pending = deferTerrain || (spawnsBiome && settings.DeferPlacement) ? new List<int>() : null;
			for (int id = 0; id < grid.TilesCount; id++)
			{
				Tile tile = grid[id];
				if (settings.spawnOnBiomes.Count > 0 && !settings.spawnOnBiomes.Contains(tile.biome))
					continue;
				float latitude = usesLatitude ? grid.LongLatOf(id).y : 0f;
				if (!settings.AllowsLatitude(latitude) || !settings.AllowsSurface(tile))
					continue;
				if (settings.needRiver && !geography.HasRiver(id))
					continue;
				if (settings.usePerlin || settings.noiseSource != null)
				{
					PerlinNoise = settings.GetNoise(biome, id);
					float noise = PerlinNoise.GetValue(grid.GetTileCenter(id));
					if (noise < settings.perlinCulling || (!settings.includePerlinCulling && noise == settings.perlinCulling))
						continue;
				}
				if (Rand.Value > chance || !settings.MatchesTile(tile) || !geography.Matches(settings, id)
					|| !settings.MatchesAlternatives(tile, latitude, geography, id))
					continue;

				if (pending != null) pending.Add(id);
				else if (spawnsBiome) tile.biome = biome;
				if (altersTerrain && !deferTerrain) BiomeTerrain.Apply(tile, settings);
			}

			if (pending == null) return;
			if (settings.LimitClusters)
				pending = BiomeClusters.Select(grid, biome, pending, settings.minClusterSize, settings.maxClusterSize);
			foreach (int id in pending)
			{
				Tile tile = grid[id];
				if (spawnsBiome) tile.biome = biome;
				if (altersTerrain && deferTerrain) BiomeTerrain.Apply(tile, settings);
			}
		}
	}
}
