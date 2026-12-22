using Verse;
using RimWorld;
using System.Collections.Generic;
using System.Linq;
using System;
using static ReGrowthCore.ZoneData;
using RimWorld.Planet;
using UnityEngine;

namespace ReGrowthCore
{
	public class MapComponent_SmartFarming : MapComponent
	{
		int currentDay, hour, sunrise, sunset, lastMessageDay = -1;
		PlanetTile tile;
		public Dictionary<int, ZoneData> growZoneRegistry = new Dictionary<int, ZoneData>();
		public readonly HashSet<int> dirtyZoneIDs = new HashSet<int>();

		public void MarkZoneDirty(Zone zone) => dirtyZoneIDs.Add(zone.ID);
		public float tempOffsetCache, latitude, longitudeTuning, baseTemperature, worldAverage, sunLow, sunHigh;
		List<string> report = new List<string>();
		World world;

		public MapComponent_SmartFarming(Map map) : base(map) { }

		public override void ExposeData()
		{
			Scribe_Collections.Look(ref this.growZoneRegistry, "growZoneRegistry");
		}
		public override void FinalizeInit()
		{
			//Quick cache
			try
			{
				ReGrowthCore_SmartFarming.compCache.Add(map.uniqueID, this);
			}
			catch (System.Exception ex)
			{
				Log.Message("[Smart Farming] Tried to register a component on a map that already was registered. Did the cache not flush properly? " + ex);
			}

			if (Find.World != null && map.PocketMapParent is null)
			{
				tile = map.Parent is PocketMapParent parent ? parent.sourceMap.Tile : map.Tile;
				if (tile.Valid)
				{
					//Cache some frequently used getters that don't change
					latitude = Find.WorldGrid.LongLatOf(tile).x;
					world = Find.World;
					worldAverage = Season.Winter.GetMiddleTwelfth(0f).GetBeginningYearPct();
					float latitudeAb = System.Math.Abs(latitude);
					int tmp = (int)(30000f * (latitudeAb > 90f ? 90f / latitudeAb : latitudeAb / 90f));
					sunrise = 15000 + tmp;
					sunset = 47500 + tmp;

					//Cache longitude tuning
					if (world.grid.LongLatOf(tile).y >= 0f) longitudeTuning = TemperatureTuning.SeasonalTempVariationCurve.Evaluate(world.grid.DistanceFromEquatorNormalized(tile));
					else longitudeTuning = -TemperatureTuning.SeasonalTempVariationCurve.Evaluate(world.grid.DistanceFromEquatorNormalized(tile));
				}
			}

			//Add placeholder registy if missing
			if (growZoneRegistry == null) growZoneRegistry = new Dictionary<int, ZoneData>();

			//Find any missing zones (for when the mod is installed for an existing save)
			foreach (Zone zone in map.zoneManager.AllZones)
			{
				if (zone is IPlantToGrowSettable && !growZoneRegistry.ContainsKey(zone.ID))
				{
					var zoneData = new ZoneData();
					growZoneRegistry.Add(zone.ID, zoneData);
					zoneData.Init(this, zone);
					CalculateAll(zone);
				}
			}

			//Sanity check
			var allValidZones = map.zoneManager.AllZones.Where(x => x is IPlantToGrowSettable).Select(y => y.ID).ToList();
			foreach (var zoneData in growZoneRegistry.ToList())
			{
				int zoneID = zoneData.Key;
				if (!allValidZones.Contains(zoneID))
				{
					if (Prefs.DevMode) Log.Message("[Smart Farming] Removing invalid key # " + zoneID);
					growZoneRegistry.Remove(zoneID);
				}
				else
				{
					zoneData.Value.Init(this, map.zoneManager.AllZones.FirstOrDefault(x => x.ID == zoneID));
				}
			}

			//Ensure the pawn cache is set
			var tmp2 = this.map.mapPawns.FreeColonistsAndPrisoners;
		}

		public override void MapRemoved()
		{
			base.MapRemoved();

			ReGrowthCore_SmartFarming.compCache.Remove(map.uniqueID);
		}

		private void CalculateAverages(Zone zone, ZoneData zoneData)
		{
			int numOfCells = zone.cells.Count, numOfPlants = 0, newPlants = 0;
			float fertility = 0f, lowestFertility = 99f, growth = 0f;
			var wantedPlant = ((IPlantToGrowSettable)zone).GetPlantDefToGrow();

			for (int n = 0; n < numOfCells; ++n)
			{
				//Fertility calculations
				IntVec3 index = zone.cells[n];
				float fertilityHere = map.fertilityGrid.FertilityAt(index);
				fertility += fertilityHere;
				if (fertilityHere != 0f && fertilityHere < lowestFertility) lowestFertility = fertilityHere;

				//Plant tally
				Plant plant = map.thingGrid.ThingAt(index, ThingCategory.Plant) as Plant;
				if (plant != null && (plant.def.index == wantedPlant?.index || VCECompat.IsVariantOf(plant.def, wantedPlant)))
				{
					growth += plant.growthInt;
					++numOfPlants;
					if (plant.growthInt < 0.08f) ++newPlants;
				}
			}

			//Save fertility data
			zoneData.fertilityAverage = fertility / numOfCells;
			if (lowestFertility == 99f) lowestFertility = 0f;
			zoneData.fertilityLow = lowestFertility;

			//Save growth data
			zoneData.averageGrowth = (numOfPlants > 0) ? growth / numOfPlants : 0f;

			//Process petty jobs since we already have all the data needed
			if (zoneData.noPettyJobs && zoneData.sowMode != SowMode.Off)
			{
				float validPlants = numOfPlants - newPlants;
				var field = zone.GetType().GetField("allowSow");
				if (field != null)
				{
					field.SetValue(zone, !(validPlants > 0 && 1 - (validPlants / (float)numOfCells) < ReGrowthCore_SmartFarming.ModSettings.pettyJobs));
				}
			}
			//If not using petty jobs, validate the sowmode
			else
			{
				var field = zone.GetType().GetField("allowSow");
				if (field != null)
				{
					bool currentAllowSow = (bool)field.GetValue(zone);
					if (!currentAllowSow && zoneData.sowMode == SowMode.On)
					{
						zoneData.sowMode = SowMode.Off;
					}
					field.SetValue(zone, zoneData.sowMode != SowMode.Off);
				}
			}
		}

		private long CalculateDaysToHarvest(Zone zone, ZoneData zoneData, bool forSowing = false)
		{
			//Check for toxic fallout first
			if (map.gameConditionManager.ConditionIsActive(GameConditionDefOf.ToxicFallout) && !map.roofGrid.Roofed(zone.Position))
			{
				return -1;
			}

			ThingDef plant = ((IPlantToGrowSettable)zone).GetPlantDefToGrow();
			if (plant == null) return -1;

			//Prepare variables
			List<string> simulationReport = new List<string>();
			int growthNeeded = (int)(plant.plant.growDays * plant.plant.harvestMinGrowth * 60000f * 1.1f * (1f - (forSowing ? 0f : zoneData.averageGrowth / plant.plant.harvestMinGrowth)));
			int simulatedGrowth = 0;
			int numOfDays = 0;
			var lifespanDays = plant.plant.LifespanDays;
			var conditionFactor = ConditionFactor(zone, plant);

			while (simulatedGrowth < growthNeeded && simulatedGrowth != -1)
			{
				simulatedGrowth = SimulateDay(numOfDays, simulatedGrowth, zone, plant, zoneData, conditionFactor, simulationReport);

				if (++numOfDays > 360)
				{
					Log.Warning("[Smart Farming] failed simulating " + plant.defName + " at zone " + zone.Position);
					simulatedGrowth = -1;
				}
				else if (lifespanDays > 0f && lifespanDays < numOfDays) simulatedGrowth = -1;
			}

			if (ReGrowthCore_SmartFarming.ModSettings.logging && Prefs.DevMode)
			{
				string reportPrint = simulationReport.Count > 0 ? ("\n" + string.Join("\n", simulationReport)) : "skipped";
				report.Add(" - " + (forSowing ? "new sowing " : "") + "report for " +
					zone.Position.ToString() + " (" + ((IPlantToGrowSettable)zone).GetPlantDefToGrow()?.defName + ") : " + reportPrint);
			}

			return simulatedGrowth == -1 ? -1 : (numOfDays * 60000) + Find.TickManager.TicksAbs;
		}

		float ConditionFactor(Zone zone, ThingDef plant)
		{
			if (plant == VCECompat.Cabbage && map.gameConditionManager.ConditionIsActive(GameConditionDefOf.ToxicFallout)) return 0f;
			int suitableCells;
			if (plant == VCECompat.Healtruffle) suitableCells = zone.cells.Count(cell => cell.AnyGas(map, GasType.RotStink));
			else if (plant == VCECompat.Bileceps) suitableCells = zone.cells.Count(cell => cell.GetThingList(map).Any(thing => thing.def == ThingDefOf.Filth_CorpseBile));
			else return 1f;
			return Mathf.Lerp(0.05f, 1f, suitableCells / (float)zone.cells.Count);
		}

		int SimulateDay(int numOfDays, int simulatedGrowth, Zone zone, ThingDef plant, ZoneData zoneData, float conditionFactor, List<string> simulationReport)
		{
			int ticksOfLight = 32500; // 32500 = 60,000 ticks * .54167, only the hours this plant is "awake"

			//This adjusts the ticks of light if we're doing a partial day calculation, depending on what hour it currently is
			if (numOfDays == 0)
			{
				int hoursOfLightLeft = 14 - hour;
				if (hoursOfLightLeft < 1)
				{
					if (hoursOfLightLeft < -3) hoursOfLightLeft = 13; //Past midnight, consider it a full day
					else hoursOfLightLeft = 0;
				}

				ticksOfLight = 2500 * hoursOfLightLeft;
			}

			//Prepare date
			int dayToSimulate = numOfDays + currentDay;

			//Fertility
			float fertilityFactor = PlantUtility.GrowthRateFactorFor_Fertility(plant, ReGrowthCore_SmartFarming.ModSettings.useAverageFertility ? zoneData.fertilityAverage : zoneData.fertilityLow);

			//Temperature
			int numOfDayTicks = (int)(dayToSimulate * 60000);
			float low = baseTemperature + OffsetFromSeasonCycle((int)(dayToSimulate * 60000) + sunrise) + sunLow + tempOffsetCache;
			float high = baseTemperature + OffsetFromSeasonCycle((int)(dayToSimulate * 60000) + sunset) + sunHigh + tempOffsetCache;
			float average = (low + high) / 2f;
			float temperatureFactor = PlantUtility.GrowthRateFactorFor_Temperature(plant, average);

			if (plant == VCECompat.Beet) temperatureFactor = VCECompat.BeetTemperatureFactor(average);

			int growthToday = (int)(ticksOfLight * fertilityFactor * temperatureFactor * conditionFactor);

			//Results, use -1 if the plan will die/never grow
			simulatedGrowth = (fertilityFactor == 0 || conditionFactor == 0 || (plant.plant.dieIfLeafless && Math.Min(low, high) < ReGrowthCore_SmartFarming.ModSettings.minTempAllowed)) ? -1 : simulatedGrowth + growthToday;

			//Special check for freezing ground
			if (!ReGrowthCore_SmartFarming.ModSettings.coldSowing && numOfDays == 0 && low <= 0) simulatedGrowth = -1;

			//Dangerously cold tonight? Mark plants for harvest nd Give a message and avoid message spam
			if (ReGrowthCore_SmartFarming.ModSettings.autoHarvestNow && numOfDays < 2 && simulatedGrowth == -1 && HarvestNow(zone) > 0 && currentDay != lastMessageDay)
			{
				lastMessageDay = currentDay;
				Messages.Message("SmartFarming.Message.AutoHarvestNow".Translate(), MessageTypeDefOf.NeutralEvent, false);
			}

			//Debug
			if (ReGrowthCore_SmartFarming.ModSettings.logging && Prefs.DevMode)
			{
				simulationReport.Add("   - day: " + dayToSimulate +
					" | temperature: " + Math.Round(low, 2) + " to " + Math.Round(high, 2) +
					" | growth: " + simulatedGrowth.ToString() +
					" | fertility: " + fertilityFactor.ToStringPercent() +
					" | temperature: " + temperatureFactor.ToStringPercent());
			}

			return simulatedGrowth;
		}

		float OffsetFromSeasonCycle(int absTick)
		{
			float num = (float)(absTick / 60000 % 60) / 60f;
			return (float)System.Math.Cos(6.2831855f * (num - worldAverage)) * -longitudeTuning;
		}

		void CalculateYield(Zone zone, ZoneData zoneData)
		{
			//Reset
			zoneData.nutritionYield = 0f;
			zoneData.nutritionYieldHumanEdible = 0f;
			var plantDefToGrow = ((IPlantToGrowSettable)zone).GetPlantDefToGrow();
			if (plantDefToGrow == null) return;

			//Fetch plant's produce
			if (plantDefToGrow.plant.harvestedThingDef == null) return;

			int numOfCells = zone.cells.Count;
			if (plantDefToGrow.plant.blockAdjacentSow && zoneData.orchardAlignment)
			{
				var corner = zoneData.cornerCell;
				numOfCells = zone.cells.Count(cell => (cell.x & 1) == (corner.x & 1) && (cell.z & 1) == (corner.z & 1));
			}

			//Calculate the yield
			float num = plantDefToGrow.plant.harvestYield * Current.gameInt.storyteller.difficulty.cropYieldFactor * numOfCells;
			float nutrition = plantDefToGrow.plant.harvestedThingDef.GetStatValueAbstract(StatDefOf.Nutrition, null) * num;
			zoneData.nutritionYield = nutrition;
			if (plantDefToGrow.plant.harvestedThingDef.ingestible?.HumanEdible ?? false) zoneData.nutritionYieldHumanEdible = nutrition;
			if (VCECompat.MorePlantsActive) VCECompat.AddDualCropYield(plantDefToGrow, numOfCells, zoneData);
		}

		public float CalculateTotalHungerRate()
		{
			float totalHungerRate = 0; //Reset
			var pawns = map.mapPawns.FreeColonistsAndPrisoners;
			foreach (Pawn pawn in pawns)
			{
				// Base hunger rate per day, assuming pawn is fed
				var hungerRate= (Need_Food.BaseHungerRate(pawn.ageTracker.CurLifeStage, pawn.def) * GenDate.TicksPerDay) * HungerCategory.Fed.HungerMultiplier() *
								// Include hunger rate from hediffs
								pawn.health.hediffSet.GetHungerRateFactor() *
								// Include hunger rate from traits, if a pawn has any traits
								(pawn.story?.traits?.HungerRateFactor ?? 1f);

				if (ModsConfig.BiotechActive)
				{
					// Lactating pawns have a static hunger rate added on top, only multiplied by metabolic efficiency
					var lactating = pawn.health.hediffSet.GetFirstHediffOfDef(HediffDefOf.Lactating).TryGetComp<HediffComp_Lactating>();
					if (lactating != null)
						hungerRate += lactating.AddedNutritionPerDay();

					// Consider the pawn's genes, if any
					if (pawn.genes != null)
					{
						var metabolism = 0;
						foreach (var gene in pawn.genes.GenesListForReading)
						{
							if (!gene.Overridden)
								metabolism += gene.def.biostatMet;
						}

						hungerRate *= GeneTuning.MetabolismToFoodConsumptionFactorCurve.Evaluate(metabolism);
					}

					// TODO: Remove if fixed in vanilla (assuming this is a bug)
					// Lactating pawns have the extra nutrition from lactation applied twice. The second time ignores metabolic efficiency.
					// It's done in HediffComp_Lactating:TryCharge method, where it directly reduces the pawn's food level.
					// This is likely a bug, since the pawn's info tab doesn't include this info at all - only the one affected by metabolic efficiency.
					if (lactating != null)
						hungerRate += lactating.AddedNutritionPerDay();
				}

				totalHungerRate += hungerRate;
			}
			return totalHungerRate;
		}

		public override void MapComponentTick()
		{
			if (!ReGrowthCore_SmartFarming.ModSettings.enabled)
			{
				return;
			}
			if (dirtyZoneIDs.Count > 0)
			{
				UpdateCommonCache();
				foreach (var zoneID in dirtyZoneIDs)
				{
					var zone = map.zoneManager.AllZones.FirstOrDefault(x => x.ID == zoneID);
					if (zone != null && zone is IPlantToGrowSettable && growZoneRegistry.ContainsKey(zoneID))
					{
						if (growZoneRegistry.TryGetValue(zoneID, out ZoneData zoneData)) zoneData.CalculateCornerCell(zone);
						CalculateAll(zone, false);
					}
				}
				dirtyZoneIDs.Clear();
			}
			if (map.IsHashIntervalTick(GenDate.TicksPerHour)) //Hourly
			{
				ProcessZones();
			}
		}

		public void ProcessZones()
		{
			UpdateCommonCache();

			report.Clear();
			foreach (Zone zone in map.zoneManager.AllZones)
			{
				if (zone is IPlantToGrowSettable) CalculateAll(zone, false);
			}
			if (ReGrowthCore_SmartFarming.ModSettings.logging && Prefs.DevMode) Log.Message("[Smart Farming] Simulation report: \n" + string.Join("\n", report));
		}

		public void CalculateAll(Zone zone, bool cacheNow = true)
		{
			if (growZoneRegistry.TryGetValue(zone.ID, out ZoneData zoneData))
			{
				//Sanity check
				if (map?.gameConditionManager == null)
				{
					Log.Message("[Smart Farming] Tried to process an unknown zone.");
					return;
				}

				if (cacheNow) UpdateCommonCache(); //The only method that calls this method with a false bool is the hourly update

				CalculateAverages(zone, zoneData);
				zoneData.minHarvestDay = CalculateDaysToHarvest(zone, zoneData, false);
				zoneData.minHarvestDayForNewlySown = CalculateDaysToHarvest(zone, zoneData, true);
				CalculateYield(zone, zoneData);
				var plantDefToGrow = ((IPlantToGrowSettable)zone).GetPlantDefToGrow();
				//Sanity check on alwaysSow in case settings were changed
				zoneData.alwaysSow = ReGrowthCore_SmartFarming.ModSettings.coldSowing && zoneData.sowMode == SowMode.Smart && plantDefToGrow?.plant.dieIfLeafless is false &&
					(plantDefToGrow.plant.forceIsTree || plantDefToGrow.plant.harvestTag == "Wood");
			}
		}

		void UpdateCommonCache()
		{
			if (world == null || !tile.Valid || map.PocketMapParent is not null) return;
			tempOffsetCache = map.gameConditionManager.AggregateTemperatureOffset();
			currentDay = GenDate.DayOfYear(Current.gameInt.tickManager.TicksAbs, latitude);
			baseTemperature = world.grid[tile].temperature;
			sunLow = (float)System.Math.Cos(6.2831855f * (GenDate.DayPercent((long)(currentDay * 60000) + sunrise, latitude) + 0.32f)) * 7f;
			sunHigh = (float)System.Math.Cos(6.2831855f * (GenDate.DayPercent((long)(currentDay * 60000) + sunset, latitude) + 0.32f)) * 7f;
			hour = GenDate.HourOfDay(Current.gameInt.tickManager.ticksGameInt, latitude);
		}

		public int HarvestNow(Zone zone, bool roofCheck = true, bool checkSensitivity = true)
		{
			if (zone == null) return 0;
			ThingDef crop = ((IPlantToGrowSettable)zone).GetPlantDefToGrow();
			if (crop == null) return 0;

			int result = 0;
			var cells = zone.cells;
			var thingGrid = map.thingGrid;
			var designationManager = map.designationManager;
			var roofGrid = map.roofGrid;
			for (int i = cells.Count; i-- > 0;)
			{
				if (thingGrid.ThingAt<Plant>(zone.cells[i]) is Plant plant && (plant.def == crop || VCECompat.IsVariantOf(plant.def, crop)) &&
					plant.HarvestableNow &&
					(checkSensitivity is false || plant.def.plant.dieIfLeafless) &&
					!designationManager.HasMapDesignationOn(plant) &&
					(roofCheck is false || !roofGrid.Roofed(plant.Position)))
				{
					++result;
					designationManager.AddDesignation(new Designation(plant, DesignationDefOf.HarvestPlant));
				}
			}
			return result;
		}

		public static void DrawFieldEdges(List<IntVec3> cells, int renderQueue, Zone zone)
		{
			if (zone is IPlantToGrowSettable &&
				ReGrowthCore_SmartFarming.compCache.TryGetValue(Find.CurrentMap?.uniqueID ?? -1, out MapComponent_SmartFarming mapComp) &&
				mapComp.growZoneRegistry.TryGetValue(zone.ID, out ZoneData zoneData))
			{
				UnityEngine.Color color;
				switch (zoneData.priority)
				{
					case ReGrowthCore.ZoneData.Priority.Low:
						{
							color = ResourceBank.grey; break;
						}
					case ReGrowthCore.ZoneData.Priority.Preferred:
						{
							color = ResourceBank.green; break;
						}
					case ReGrowthCore.ZoneData.Priority.Important:
						{
							color = ResourceBank.yellow; break;
						}
					case ReGrowthCore.ZoneData.Priority.Critical:
						{
							color = ResourceBank.red; break;
						}
					default:
						{
							color = ResourceBank.white; break;
						}
				}

				GenDraw.DrawFieldEdges(cells, color, null, renderQueue: renderQueue);
			}
			GenDraw.DrawFieldEdges(cells, renderQueue: renderQueue);
		}
	}
}
