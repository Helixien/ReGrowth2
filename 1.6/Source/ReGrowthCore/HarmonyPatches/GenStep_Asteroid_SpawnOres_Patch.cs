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

            if (!ModLister.AnyModActiveNoSuffix(["vanillaexpanded.gravship"]))
                yield break;

            var settings = ModSettingsFrameworkSettings.GetModSettingsContainer(ReGrowthMod.modPack.PackageIdPlayerFacing);
            if (settings?.patchOperationStates?.TryGetValue("RG_Alternative_Rock_Textures", out var enabled) == true && !enabled)
                yield break;

            var type = AccessTools.TypeByName("VanillaGravshipExpanded.GenStep_DenseAsteroid");
            if (type != null && AccessTools.DeclaredMethod(type, "SpawnOresInternal", [typeof(Map), typeof(GenStepParams)]) is MethodInfo method)
                yield return method;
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
