using HarmonyLib;
using RimWorld;
using System;
using Verse;

namespace ReGrowthCore
{
    [HarmonyPatch(typeof(PlantUtility), "CanEverPlantAt",
        new Type[] { typeof(ThingDef), typeof(IntVec3), typeof(Map), typeof(Thing), typeof(bool), typeof(bool), typeof(bool) },
        new ArgumentType[] { ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Out, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal }
        )]
    public static class CanEverPlantAt_Patch
    {
        public static void Postfix(ref AcceptanceReport __result, ThingDef plantDef, IntVec3 c, Map map, ref Thing blockingThing, bool canWipePlantsExceptTree = false, bool writeNoReason = false)
        {
            if (!__result.Accepted) return;

            var allowedTerrains = plantDef?.GetModExtension<PlantExtension>()?.terrainListToGrowOnly;
            if (allowedTerrains == null) return;

            var terrain = c.GetTerrain(map);
            if (allowedTerrains.Contains(terrain)) return;

            if (writeNoReason)
                __result = false;
            else
                __result = "RG.TerrainNotSupported".Translate(terrain.LabelCap, plantDef.label);
        }
    }
}
