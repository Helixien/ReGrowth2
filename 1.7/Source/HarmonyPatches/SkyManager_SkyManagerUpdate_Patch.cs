using HarmonyLib;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    [HarmonyPatch(typeof(SkyManager), nameof(SkyManager.SkyManagerUpdate))]
    internal static class SkyManager_SkyManagerUpdate_Patch
    {
        private static readonly int shadowColor = Shader.PropertyToID("_RGShadowColor");

        private static void Postfix()
        {
            if (ShadowRenderer.Enabled(ShadowSystem.Sprites))
                Shader.SetGlobalVector(shadowColor, MatBases.SunShadow.color);
        }
    }
}
