using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace ReGrowthCore
{
    [StaticConstructorOnStartup]
    internal static class ChapterOneDeparture
    {
        private const string PatchId = "ReGrowth.WorldTools.ChapterOneDeparture";
        private const string TakeoffType = "VanillaGravshipExpanded.WorldComponent_GravshipController_TakeoffEnded_Patch";

        [ThreadStatic]
        private static MapParent departingMap;

        static ChapterOneDeparture()
        {
            if (!ModsConfig.OdysseyActive || !ModsConfig.IsActive("vanillaexpanded.gravship"))
                return;

            var harmony = new Harmony(PatchId);
            try
            {
                var takeoff = AccessTools.TypeByName(TakeoffType);
                var discard = takeoff?.GetNestedTypes(AccessTools.all)
                    .Where(t => t.GetField("mapParent", AccessTools.all)?.FieldType == typeof(MapParent))
                    .SelectMany(t => t.GetMethods(AccessTools.allDeclared))
                    .SingleOrDefault(m => m.Name.StartsWith("<Prefix>g__AbandonTile|", StringComparison.Ordinal)
                        && !m.IsStatic && m.ReturnType == typeof(void) && m.GetParameters().Length == 0);

                if (discard == null)
                {
                    Log.Warning("[ReGrowth 2] Chapter 1 discard handler not found. Launch markers are unchanged.");
                    return;
                }

                harmony.Patch(discard, prefix: Hook(nameof(BeginDiscard)), finalizer: Hook(nameof(EndDiscard)));
                harmony.Patch(AccessTools.DeclaredMethod(typeof(Settlement), nameof(Settlement.Abandon), new[] { typeof(bool) }),
                    transpiler: Hook(nameof(FilterSettlementMarker)));
                harmony.Patch(AccessTools.DeclaredMethod(typeof(SitePartWorker), nameof(SitePartWorker.PostDestroy), new[] { typeof(SitePart) }),
                    transpiler: Hook(nameof(FilterSiteMarker)));
            }
            catch (Exception ex)
            {
                harmony.UnpatchAll(PatchId);
                Log.Warning($"[ReGrowth 2] Could not enable Chapter 1 marker suppression. {ex}");
            }
        }

        private static HarmonyMethod Hook(string name) => new HarmonyMethod(typeof(ChapterOneDeparture), name);

        private static void BeginDiscard(MapParent ___mapParent, out MapParent __state)
        {
            __state = departingMap;
            departingMap = ___mapParent;
        }

        private static void EndDiscard(MapParent __state) => departingMap = __state;

        private static bool SkipMarker(bool launch, Settlement settlement) =>
            launch || ReferenceEquals(settlement, departingMap);

        private static bool AllowMarker(bool enabled, SitePart part) =>
            enabled && (departingMap == null || !ReferenceEquals(part.site, departingMap));

        private static IEnumerable<CodeInstruction> FilterSettlementMarker(IEnumerable<CodeInstruction> instructions)
        {
            var abandon = AccessTools.DeclaredMethod(typeof(MapParent), nameof(MapParent.Abandon), new[] { typeof(bool) });
            return new CodeMatcher(instructions)
                .MatchEndForward(CodeMatch.Calls(abandon), new CodeMatch(OpCodes.Ldarg_1))
                .ThrowIfInvalid("Settlement abandonment check changed.")
                .Advance(1)
                .Insert(new CodeInstruction(OpCodes.Ldarg_0), CodeInstruction.Call(typeof(ChapterOneDeparture), nameof(SkipMarker)))
                .InstructionEnumeration();
        }

        private static IEnumerable<CodeInstruction> FilterSiteMarker(IEnumerable<CodeInstruction> instructions)
        {
            return new CodeMatcher(instructions)
                .MatchEndForward(CodeMatch.LoadsField(AccessTools.Field(typeof(SitePartDef), nameof(SitePartDef.leaveAbandonedSettlement))))
                .ThrowIfInvalid("Site abandonment check changed.")
                .Advance(1)
                .Insert(new CodeInstruction(OpCodes.Ldarg_1), CodeInstruction.Call(typeof(ChapterOneDeparture), nameof(AllowMarker)))
                .InstructionEnumeration();
        }
    }
}
