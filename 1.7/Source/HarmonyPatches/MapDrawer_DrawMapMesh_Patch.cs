using HarmonyLib;
using RimWorld;
using Verse;

namespace ReGrowthCore
{
    [HarmonyPatch(typeof(MapDrawer), nameof(MapDrawer.DrawMapMesh))]
    internal static class MapDrawer_DrawMapMesh_Patch
    {
        private static void Postfix(Map ___map)
        {
            if (!ShadowRenderer.Enabled(ShadowSystem.Torches) || !DebugViewSettings.drawShadows)
                return;

            var torches = ___map.listerThings.ThingsOfDef(ThingDefOf.TorchLamp);
            if (torches.Count > 0)
                TorchShadow.Draw(___map, torches, Find.CameraDriver.CurrentViewRect);
        }
    }
}
