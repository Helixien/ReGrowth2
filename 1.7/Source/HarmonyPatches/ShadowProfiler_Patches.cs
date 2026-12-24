using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Reflection;
using Verse;

namespace ReGrowthCore
{
    [HarmonyPatch]
    internal static class ShadowLoad_Patch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(SavedGameLoaderNow), nameof(SavedGameLoaderNow.LoadGameFromSaveFileNow));
            yield return AccessTools.Method(typeof(Game), nameof(Game.InitNewGame));
        }

        private static void Prefix(object[] __args, out ShadowSample __state)
        {
            __state = ShadowProfiler.BeginLoad(__args.Length == 0 ? null : (string)__args[0]);
        }

        private static void Postfix(ShadowSample __state)
        {
            // Map.FinalizeInit queues RegenerateEverythingNow. Time through that
            // work on the main thread, including all maps in the save.
            if (__state != null)
                LongEventHandler.ExecuteWhenFinished(() => ShadowProfiler.FinishLoad(__state));
        }

        private static void Finalizer(Exception __exception, ShadowSample __state)
        {
            if (__exception != null && ShadowProfiler.Building == __state?.Counters)
                ShadowProfiler.Building = null;
        }
    }

    [HarmonyPatch]
    internal static class ShadowRebuildCount_Patch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(SectionLayer_ThingsGeneral), nameof(SectionLayer.Regenerate));
            yield return AccessTools.Method(ShadowProfiler.SunLayer, nameof(SectionLayer.Regenerate));
        }

        private static void Postfix(SectionLayer __instance, Section ___section)
        {
            if (ShadowProfiler.Rebuilds is not { Seconds: null } count || ___section.map.uniqueID != count.MapId)
                return;
            if (__instance is SectionLayer_ThingsGeneral)
                count.Things++;
            else if (__instance.GetType() == ShadowProfiler.SunLayer)
                count.Sun++;
        }
    }
}
