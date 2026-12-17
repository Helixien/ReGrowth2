using HarmonyLib;
using RimWorld;
using Verse;

namespace ReGrowthCore
{
    [HarmonyPatch(typeof(PawnRenderNode_AnimalPart), nameof(PawnRenderNode_AnimalPart.GraphicFor))]
    public static class PawnRenderNode_AnimalPart_GraphicFor_Patch
    {
        private const string CowPath = "Things/Pawn/Animal/RG_Muffalo/Muffalo";
        private const string BullPath = CowPath + "Bull";

        public static bool Prepare() => ModLister.AnyModActiveNoSuffix(["vanillaexpanded.ranching"]);

        public static void Postfix(Pawn pawn, ref Graphic __result)
        {
            if (pawn.gender != Gender.Female || pawn.kindDef != PawnKindDefOf.Muffalo || __result?.path != BullPath)
                return;

            var female = pawn.ageTracker.CurKindLifeStage.femaleGraphicData;
            if (female?.texPath != CowPath)
                return;

            var cow = female.Graphic;
            __result = cow.GetColoredVersion(cow.Shader, __result.Color, __result.ColorTwo);
        }
    }
}
