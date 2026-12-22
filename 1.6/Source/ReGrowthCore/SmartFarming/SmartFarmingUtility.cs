using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;
using static ReGrowthCore.ZoneData;

namespace ReGrowthCore
{
	public static class SmartFarmingUtility
	{
		private static int lastBlightCheckTick = -1;
		private static readonly Dictionary<int, bool> zoneBlightCache = [];

		public static bool SowPrefix(Pawn pawn, IntVec3 c)
		{
			if (ReGrowthCore_SmartFarming.ModSettings.enabled is false) return true;
			var map = pawn.Map;
			var zone = map.zoneManager.ZoneAt(c);
			if (zone is not IPlantToGrowSettable || !ReGrowthCore_SmartFarming.compCache.TryGetValue(map.uniqueID, out var comp) || !comp.growZoneRegistry.TryGetValue(zone.ID, out var zoneData))
			{
				return true;
			}
			switch (zoneData.sowMode)
			{
				case SowMode.Smart:
					{
						if (zoneData.alwaysSow || zoneData.minHarvestDayForNewlySown > -1) break;
						return false;
					}
				case SowMode.Force:
					break;
				case SowMode.On:
					break;
				case SowMode.Off:
					return false;
			}
			if (ReGrowthCore_SmartFarming.ModSettings.autoCutBlighted && HasBlightedPlants(zone, map)) return false;
			return true;
		}

		public static bool HasBlightedPlants(Zone zone, Map map)
		{
			if (lastBlightCheckTick != Find.TickManager.TicksGame)
			{
				zoneBlightCache.Clear();
				lastBlightCheckTick = Find.TickManager.TicksGame;
			}
			if (!zoneBlightCache.TryGetValue(zone.ID, out var hasBlight))
			{
				hasBlight = false;
				if (zone.cells.Any(cell => cell.GetPlant(map) is Plant plant && plant.Blighted))
				{
					hasBlight = true;
				}
				zoneBlightCache[zone.ID] = hasBlight;
			}
			return hasBlight;
		}

		public static bool HarvestAllowed(Pawn pawn, IntVec3 c)
		{
			if (ReGrowthCore_SmartFarming.ModSettings.enabled is false || ReGrowthCore_SmartFarming.ModSettings.allowHarvestOption is false) return true;
			var map = pawn.Map;
			var zoneID = map.zoneManager.ZoneAt(c)?.ID ?? -1;
			if (zoneID == -1) return true;
			if (ReGrowthCore_SmartFarming.compCache.TryGetValue(map.uniqueID, out var mapComp) && mapComp.growZoneRegistry.TryGetValue(zoneID, out var zoneData))
			{
				return zoneData.allowHarvest;
			}
			return true;
		}

		public static IEnumerable<CodeInstruction> GrowthSeasonTranspiler(IEnumerable<CodeInstruction> instructions)
		{
			var growthSeasonNow = AccessTools.Method(typeof(PlantUtility), nameof(PlantUtility.GrowthSeasonNow), [typeof(IntVec3), typeof(Map), typeof(ThingDef)]);
			var forceAware = AccessTools.Method(typeof(SmartFarmingUtility), nameof(GrowthSeasonNowForceAware));
			foreach (var code in instructions)
			{
				if ((code.opcode == OpCodes.Call || code.opcode == OpCodes.Callvirt) && code.OperandIs(growthSeasonNow)) code.operand = forceAware;
				yield return code;
			}
		}

		public static bool GrowthSeasonNowForceAware(IntVec3 c, Map map, ThingDef plantDef)
		{
			if (ReGrowthCore_SmartFarming.ModSettings.enabled)
			{
				var zone = map.zoneManager.ZoneAt(c);
				if (zone is IPlantToGrowSettable && ReGrowthCore_SmartFarming.compCache.TryGetValue(map.uniqueID, out var comp) && comp.growZoneRegistry.TryGetValue(zone.ID, out var zoneData) && zoneData.sowMode == SowMode.Force)
				{
					return true;
				}
			}
			return PlantUtility.GrowthSeasonNow(c, map, plantDef);
		}

		public static Job ApplyOrchardAlignment(Job __result, IntVec3 c, Pawn pawn)
		{
			if (ReGrowthCore_SmartFarming.ModSettings.enabled is false || ReGrowthCore_SmartFarming.ModSettings.orchardAlignment is false) return __result;
			if (__result?.plantDefToSow?.plant?.blockAdjacentSow is not true) return __result;
			var map = pawn.Map;
			var zone = map.zoneManager.ZoneAt(c);
			if (zone is null || zone.cells.Count == 1) return __result;
			if (ReGrowthCore_SmartFarming.compCache.TryGetValue(map.uniqueID, out var mapComp) &&
				mapComp.growZoneRegistry.TryGetValue(zone.ID, out var zoneData) &&
				zoneData.orchardAlignment)
			{
				var refCell = zoneData.cornerCell;
				if (ReGrowthCore_SmartFarming.ModSettings.logging && Prefs.DevMode) map.debugDrawer.FlashCell(refCell, text: "REF");
				return (refCell.x & 1) == 0 == ((c.x & 1) == 0) && (refCell.z & 1) == 0 == ((c.z & 1) == 0) ? __result : null;
			}
			return __result;
		}

		public static IEnumerable<MethodBase> ResolveTargets(string[] typeNames, string methodName)
		{
			HashSet<MethodBase> seen = [];
			foreach (var typeName in typeNames)
			{
				var type = AccessTools.TypeByName(typeName);
				if (type is null) continue;
				var method = AccessTools.DeclaredMethod(type, methodName, [typeof(Pawn), typeof(IntVec3), typeof(bool)]);
				if (method is not null && seen.Add(method)) yield return method;
			}
		}
	}
}
