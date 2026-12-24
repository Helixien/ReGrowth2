using HarmonyLib;
using Verse;

namespace ReGrowthCore
{
    [HarmonyPatch(typeof(MapDrawer), nameof(MapDrawer.DrawMapMesh))]
    internal static class MapDrawer_DrawMapMesh_Patch
    {
        private static void Postfix(Map ___map)
        {
            if (!ShadowRenderer.Enabled(ShadowSystem.LightSources) || !DebugViewSettings.drawShadows)
                return;

            LightShadow.Draw(___map, Find.CameraDriver.CurrentViewRect);
        }
    }
}
