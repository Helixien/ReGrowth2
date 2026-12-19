using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using ModSettingsFramework;
using RimWorld;
using Verse;

namespace ReGrowthCore
{
    [HarmonyPatch]
    public static class GenStep_Asteroid_SpawnOres_Patch
    {
        public static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(GenStep_Asteroid), nameof(GenStep_Asteroid.SpawnOres));

            bool gravship = ModLister.AnyModActiveNoSuffix(["vanillaexpanded.gravship"]);
            bool anomalyAsteroid = ModLister.AnyModActiveNoSuffix(["zoarak.anomalyplat"]);
            if (!gravship && !anomalyAsteroid)
                yield break;

            var settings = ModSettingsFrameworkSettings.GetModSettingsContainer(ReGrowthMod.modPack.PackageIdPlayerFacing);
            if (settings?.patchOperationStates?.TryGetValue("RG_Alternative_Rock_Textures", out var enabled) == true && !enabled)
                yield break;

            if (gravship && FindOreSpawner("VanillaGravshipExpanded.GenStep_DenseAsteroid", "SpawnOresInternal") is MethodInfo denseOres)
                yield return denseOres;

            if (anomalyAsteroid && FindOreSpawner("AnomalySpace.GenStep_AnomalyAsteroid", "SpawnOres") is MethodInfo anomalyOres)
                yield return anomalyOres;
        }

        private static MethodInfo FindOreSpawner(string typeName, string methodName)
        {
            var type = AccessTools.TypeByName(typeName);
            return type == null ? null : AccessTools.DeclaredMethod(type, methodName, [typeof(Map), typeof(GenStepParams)]);
        }

        public static void Prefix()
        {
            SpaceRockManager.isGeneratingOresForAsteroidStep = true;
        }

        public static void Finalizer()
        {
            SpaceRockManager.isGeneratingOresForAsteroidStep = false;
        }
    }
}
