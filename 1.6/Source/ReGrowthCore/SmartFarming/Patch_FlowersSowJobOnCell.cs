using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Verse;
using Verse.AI;

namespace ReGrowthCore
{
	[HarmonyPatch]
	static class Patch_FlowersSowJobOnCell
	{
		private static readonly string[] SowWorkGiverTypes =
		[
			"VanillaPlantsExpandedFlowers.WorkGiver_GrowerFlowers_Sow",
			"VanillaPlantsExpandedMorePlants.WorkGiver_GrowerSowAquatic",
			"VanillaPlantsExpandedMorePlants.WorkGiver_GrowerSowSandy",
			"VanillaPlantsExpandedMorePlants.WorkGiver_GrowerSowFlowerGarden",
			"VanillaPlantsExpandedMushrooms.WorkGiver_GrowerSowMushroom"
		];

		public static bool Prepare() => ModLister.AnyModActiveNoSuffix(["VanillaExpanded.VPEFlowers", "VanillaExpanded.VPlantsEMore", "VanillaExpanded.VPlantsEMushrooms"]);

		public static IEnumerable<MethodBase> TargetMethods() => SmartFarmingUtility.ResolveTargets(SowWorkGiverTypes, "JobOnCell");

		private static bool Prefix(Pawn pawn, IntVec3 c) => SmartFarmingUtility.SowPrefix(pawn, c);

		private static Job Postfix(Job __result, IntVec3 c, Pawn pawn) => SmartFarmingUtility.ApplyOrchardAlignment(__result, c, pawn);

		private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) => SmartFarmingUtility.GrowthSeasonTranspiler(instructions);
	}
}
