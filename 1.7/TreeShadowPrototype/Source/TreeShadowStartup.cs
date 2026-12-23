using HarmonyLib;
using RimWorld;
using System.Diagnostics;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    [StaticConstructorOnStartup]
    public static class TreeShadowStartup
    {
        static TreeShadowStartup()
        {
            long start = Stopwatch.GetTimestamp();
            new Harmony("ReGrowthCore.TreeShadows").PatchAll(typeof(TreeShadowStartup).Assembly);
            TreeShadowProfiler.PatchMilliseconds = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        }
    }

    [DefOf]
    public static class TreeShadowDefOf
    {
        public static ShaderDef RG_TreeShadow;
        public static ShaderDef RG_TreeShadowMask;
        public static ShaderDef RG_BoulderShadow;
    }

    [HarmonyPatch(typeof(SkyManager), nameof(SkyManager.SkyManagerUpdate))]
    public static class SkyManager_SkyManagerUpdate_Patch
    {
        private static readonly int shadowColor = Shader.PropertyToID("_RGTreeShadowColor");

        public static void Postfix()
        {
            // Share the current sky's shadow strength across every tree material.
            if (TreeShadowProfiler.UsePrototype)
                Shader.SetGlobalVector(shadowColor, MatBases.SunShadow.color);
        }
    }
}
