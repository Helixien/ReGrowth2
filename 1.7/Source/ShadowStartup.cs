using ModSettingsFramework;
using RimWorld;
using Verse;

namespace ReGrowthCore
{
    [StaticConstructorOnStartup]
    public static class ShadowStartup
    {
        static ShadowStartup()
        {
            var settings = ModSettingsFrameworkSettings.GetModSettingsContainer("ReGrowth.BOTR.Core")
                ?.PatchWorker<ReGrowthCore_RealisticShadows>();
            ShadowRenderer.Configure(settings?.Selected ?? ShadowSystem.All, settings?.FadeTreeShadows ?? false);
        }
    }

    [DefOf]
    public static class ShadowDefOf
    {
        public static MaterialDef RG_RockShadowStencil;
        public static ShaderDef RG_TreeShadow;
        public static ShaderDef RG_TreeShadowMask;
        public static ShaderDef RG_BoulderShadow;
    }
}
