using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    [HarmonyPatch(typeof(Thing), "DrawAt")]
    internal static class Thing_DrawAt_Patch
    {
        internal static Plant ReplacedPlant;

        private static void Prefix(Thing __instance, Vector3 drawLoc, bool flip)
        {
            if (__instance is Plant plant
                && RealtimeTreeShadow.TryDraw(plant, drawLoc, flip ? plant.Rotation.Opposite : plant.Rotation))
            {
                ReplacedPlant = plant;
            }
        }

        private static void Postfix() => ReplacedPlant = null;
    }
}
