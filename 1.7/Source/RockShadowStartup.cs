using HarmonyLib;
using RimWorld;
using Verse;

namespace ReGrowthCore
{
    [StaticConstructorOnStartup]
    public static class RockShadowStartup
    {
        static RockShadowStartup()
        {
            new Harmony("ReGrowthCore.RockShadows").PatchAll(typeof(RockShadowStartup).Assembly);
        }
    }

    [DefOf]
    public static class RockShadowDefOf
    {
        public static MaterialDef RG_RockShadowStencil;
    }
}
