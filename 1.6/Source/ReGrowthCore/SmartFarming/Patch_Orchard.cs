using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace ReGrowthCore
{
	//This tells the workgiver that growing is a priority-enabled job
	[HarmonyPatch(typeof(WorkGiver_GrowerSow), nameof(WorkGiver_GrowerSow.JobOnCell))]
	static class Patch_WorkGiver_GrowerSow_JobOnCell
	{
		static bool Prepare()
		{
			return ReGrowthCore_SmartFarming.ModSettings.enabled;
		}

		private static Job Postfix(Job __result, IntVec3 c, Pawn pawn) => SmartFarmingUtility.ApplyOrchardAlignment(__result, c, pawn);
	}
}
