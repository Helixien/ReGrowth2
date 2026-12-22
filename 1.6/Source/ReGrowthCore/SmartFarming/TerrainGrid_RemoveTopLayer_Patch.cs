using HarmonyLib;
using RimWorld;
using Verse;

namespace ReGrowthCore
{
	[HarmonyPatch(typeof(TerrainGrid), nameof(TerrainGrid.RemoveTopLayer))]
	static class TerrainGrid_RemoveTopLayer_Patch
	{
		private static void Postfix(IntVec3 c, Map ___map)
		{
			if (ReGrowthCore_SmartFarming.ModSettings.enabled is false) return;
			var zone = ___map.zoneManager.ZoneAt(c);
			if (zone is IPlantToGrowSettable && ReGrowthCore_SmartFarming.compCache.TryGetValue(___map.uniqueID, out var mapComp) && mapComp.growZoneRegistry.ContainsKey(zone.ID))
			{
				mapComp.MarkZoneDirty(zone);
			}
		}
	}
}
