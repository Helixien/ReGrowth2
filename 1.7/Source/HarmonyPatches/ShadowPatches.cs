using HarmonyLib;
using System;
using System.Collections.Generic;
using static ReGrowthCore.ShadowRenderer;

namespace ReGrowthCore
{
    internal static class ShadowPatches
    {
        private static readonly Harmony harmony = new("ReGrowthCore.RealisticShadows");
        private static readonly Dictionary<Type, PatchClassProcessor> installed = [];

        internal static void Apply()
        {
            bool trees = Enabled(ShadowSystem.Trees);
            bool realtime = trees && ShadowEligibility.HasRealtimePlants;
            bool doors = Enabled(ShadowSystem.Doors);

            Set(typeof(SectionLayer_SunShadows_Regenerate_Patch), Enabled(ShadowSystem.SunLayer));
            Set(typeof(Graphic_Shadow_Print_Patch), Enabled(ShadowSystem.Structures));
            Set(typeof(Graphic_Shadow_DrawWorker_Patch), realtime || Enabled(ShadowSystem.Structures | ShadowSystem.Pawns));
            bool extensions = Enabled(ShadowSystem.Walls | ShadowSystem.GlassWalls)
                && Enabled(ShadowEligibility.BuildingExtensionSystems);
            Set(typeof(Thing_Print_StructureShadow_Patch), Enabled(ShadowSystem.Ancients) || extensions);
            Set(typeof(SectionLayer_SunShadows_Door_Patch), doors);
            Set(typeof(Building_Door_DrawMovers_Patch), doors);
            Set(typeof(DoorGraphic_Draw_Patch), doors);
            Set(typeof(SectionLayer_Things_Regenerate_Patch), trees);
            Set(typeof(Plant_Print_Patch), trees);
            Set(typeof(Thing_DrawAt_Patch), realtime);
            Set(typeof(Graphic_Print_BoulderShadow_Patch), Enabled(ShadowSystem.Boulders));
            Set(typeof(SkyManager_SkyManagerUpdate_Patch), Enabled(ShadowSystem.Sprites));
            Set(typeof(ShadowLoad_Patch), ShadowProfiler.Enabled);
        }

        internal static void CountRebuilds(bool counting) =>
            Set(typeof(ShadowRebuildCount_Patch), counting);

        private static void Set(Type type, bool required)
        {
            bool applied = installed.TryGetValue(type, out var processor);
            if (applied == required)
                return;

            if (required)
            {
                processor = harmony.CreateClassProcessor(type);
                processor.Patch();
                installed.Add(type, processor);
            }
            else
            {
                processor.Unpatch();
                installed.Remove(type);
            }
        }
    }
}
