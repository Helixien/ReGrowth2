using RimWorld;
using UnityEngine;
using VEF.Plants;
using Verse;

namespace ReGrowthCore
{
	public static class VCECompat
	{
		public static readonly bool MorePlantsActive = ModLister.AnyModActiveNoSuffix(["VanillaExpanded.VPlantsEMore"]);
		public static readonly bool VanillaPlantsActive = ModLister.AnyModActiveNoSuffix(["VanillaExpanded.VPlantsE"]);
		public static readonly bool MushroomsActive = ModLister.AnyModActiveNoSuffix(["VanillaExpanded.VPlantsEMushrooms"]);

		public static ThingDef Peanut, PeanutSecondary, BellPepper, YellowBellPepper;
		public static ThingDef Beet, Cabbage;
		public static ThingDef Healtruffle, Bileceps;

		[StaticConstructorOnStartup]
		private static class Defs
		{
			static Defs()
			{
				if (MorePlantsActive)
				{
					Peanut = DefDatabase<ThingDef>.GetNamedSilentFail("VCE_Peanut");
					PeanutSecondary = DefDatabase<ThingDef>.GetNamedSilentFail("VCE_PeanutSecondary");
					BellPepper = DefDatabase<ThingDef>.GetNamedSilentFail("VCE_BellPepper");
					YellowBellPepper = DefDatabase<ThingDef>.GetNamedSilentFail("VCE_YellowBellPepper");
				}
				if (VanillaPlantsActive)
				{
					Beet = DefDatabase<ThingDef>.GetNamedSilentFail("VCE_Beet");
					Cabbage = DefDatabase<ThingDef>.GetNamedSilentFail("VCE_Cabbage");
				}
				if (MushroomsActive)
				{
					Healtruffle = DefDatabase<ThingDef>.GetNamedSilentFail("VPE_Plant_Healtruffle");
					Bileceps = DefDatabase<ThingDef>.GetNamedSilentFail("VPE_Plant_Bileceps");
				}
			}
		}

		public static bool IsVariantOf(ThingDef plant, ThingDef crop) =>
			plant == PeanutSecondary && crop == Peanut || plant == YellowBellPepper && crop == BellPepper;

		public static float BeetTemperatureFactor(float cellTemp)
		{
			if (cellTemp < 10f) return Mathf.InverseLerp(-5f, 10f, cellTemp);
			return cellTemp > 42f ? Mathf.InverseLerp(58f, 42f, cellTemp) : 1f;
		}

		public static void AddDualCropYield(ThingDef plant, int effectiveCells, ZoneData zoneData)
		{
			var dualCrop = plant.GetModExtension<DualCropExtension>();
			if (dualCrop?.secondaryOutput is null) return;
			var secondaryNutrition = dualCrop.secondaryOutput.GetStatValueAbstract(StatDefOf.Nutrition) * dualCrop.outPutAmount * effectiveCells;
			zoneData.nutritionYield += secondaryNutrition;
			if (dualCrop.secondaryOutput.ingestible?.HumanEdible ?? false) zoneData.nutritionYieldHumanEdible += secondaryNutrition;
		}
	}
}
