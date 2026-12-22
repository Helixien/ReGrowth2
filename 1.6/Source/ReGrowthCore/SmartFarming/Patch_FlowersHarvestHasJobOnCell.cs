using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Verse;

namespace ReGrowthCore
{
	[HarmonyPatch]
	static class Patch_FlowersHarvestHasJobOnCell
	{
		private static readonly string[] HarvestWorkGiverTypes =
		[
			"VanillaPlantsExpandedFlowers.WorkGiver_GrowerFlowers_Harvest",
			"VanillaPlantsExpandedMorePlants.WorkGiver_GrowerHarvestAquatic",
			"VanillaPlantsExpandedMorePlants.WorkGiver_GrowerHarvestSandy",
			"VanillaPlantsExpandedMorePlants.WorkGiver_GrowerHarvestFlowerGarden",
			"VanillaPlantsExpandedMushrooms.WorkGiver_GrowerHarvestMushroom"
		];

		public static bool Prepare() => ModLister.AnyModActiveNoSuffix(["VanillaExpanded.VPEFlowers", "VanillaExpanded.VPlantsEMore", "VanillaExpanded.VPlantsEMushrooms"]);

		public static IEnumerable<MethodBase> TargetMethods() => SmartFarmingUtility.ResolveTargets(HarvestWorkGiverTypes, "HasJobOnCell");

		private static bool Prefix(Pawn pawn, IntVec3 c) => SmartFarmingUtility.HarvestAllowed(pawn, c);
	}
}
