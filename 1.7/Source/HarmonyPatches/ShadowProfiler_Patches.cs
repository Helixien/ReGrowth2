using HarmonyLib;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Verse;

namespace ReGrowthCore
{
    [HarmonyPatch]
    internal static class ShadowLoad_Patch
    {
        private static List<MethodBase> targets;

        private static bool Prepare()
        {
            targets ??= PatchTargets.Find(
                (typeof(SavedGameLoaderNow), nameof(SavedGameLoaderNow.LoadGameFromSaveFileNow)),
                (typeof(Game), nameof(Game.InitNewGame)));
            return targets.Count > 0;
        }

        private static IEnumerable<MethodBase> TargetMethods() => targets;

        private static void Prefix(object[] __args, out ShadowSample __state)
        {
            __state = ShadowProfiler.Enabled ? ShadowProfiler.BeginLoad((string)__args.FirstOrDefault()) : null;
        }

        private static void Postfix(ShadowSample __state)
        {
            if (__state != null)
                LongEventHandler.ExecuteWhenFinished(() => ShadowProfiler.FinishLoad(__state));
        }
    }

    [HarmonyPatch]
    internal static class ShadowRebuildCount_Patch
    {
        private static List<MethodBase> targets;

        private static bool Prepare()
        {
            targets ??= PatchTargets.Find(
                (typeof(SectionLayer_ThingsGeneral), nameof(SectionLayer.Regenerate)),
                (ShadowProfiler.SunLayer, nameof(SectionLayer.Regenerate)));
            return targets.Count > 0;
        }

        private static IEnumerable<MethodBase> TargetMethods() => targets;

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
