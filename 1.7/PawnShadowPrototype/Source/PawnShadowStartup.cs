using HarmonyLib;
using Verse;

namespace ReGrowthCore
{
    [StaticConstructorOnStartup]
    public static class PawnShadowStartup
    {
        static PawnShadowStartup()
        {
            new Harmony("ReGrowthCore.PawnShadows").PatchAll(typeof(PawnShadowStartup).Assembly);
        }
    }
}
