using RimWorld;
using Verse;

namespace ReGrowthCore
{
    [StaticConstructorOnStartup]
    public static class ShadowStartup
    {
        static ShadowStartup()
        {
            ShadowRenderer.Initialize();
        }
    }

    [DefOf]
    public static class ShadowDefOf
    {
        public static MaterialDef RG_RockShadowStencil;
        public static ShaderDef RG_TreeShadow;
        public static ShaderDef RG_TreeShadowMask;
        public static ShaderDef RG_BoulderShadow;
        public static ThingDef Fence;
        [MayRequire("vanillaexpanded.gravship2")]
        public static ThingDef VGE_GravshipArmor;
    }
}
