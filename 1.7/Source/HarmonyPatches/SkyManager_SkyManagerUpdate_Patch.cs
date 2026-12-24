using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    [HarmonyPatch(typeof(SkyManager), nameof(SkyManager.SkyManagerUpdate))]
    internal static class SkyManager_SkyManagerUpdate_Patch
    {
        private static readonly int shadowColor = Shader.PropertyToID("_RGTreeShadowColor");

        public static void Postfix()
        {
            // Share the current sky's shadow strength across every tree material.
            if (ShadowRenderer.Enabled(ShadowSystem.Trees | ShadowSystem.Boulders))
                Shader.SetGlobalVector(shadowColor, MatBases.SunShadow.color);
        }
    }
}
