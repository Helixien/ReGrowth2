using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    [StaticConstructorOnStartup]
    public static class TreeShadowStartup
    {
        static TreeShadowStartup()
        {
            new Harmony("ReGrowthCore.TreeShadows").PatchAll(typeof(TreeShadowStartup).Assembly);
        }
    }

    [DefOf]
    public static class TreeShadowDefOf
    {
        public static ShaderDef RG_TreeShadow;
    }

    [HarmonyPatch(typeof(SkyManager), nameof(SkyManager.SkyManagerUpdate))]
    public static class SkyManager_SkyManagerUpdate_Patch
    {
        private static readonly int shadowColor = Shader.PropertyToID("_RGTreeShadowColor");

        public static void Postfix()
        {
            // Share the current sky's shadow strength across every tree material.
            Shader.SetGlobalVector(shadowColor, MatBases.SunShadow.color);
        }
    }
}
