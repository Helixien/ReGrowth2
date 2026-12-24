using HarmonyLib;
using System;

namespace ReGrowthCore
{
    internal static class ShadowPatches
    {
        private static readonly Harmony harmony = new("ReGrowthCore.RealisticShadows");

        // Install each hook once, and only while a selected feature uses it.
        // The profiler can temporarily narrow the selection without repatching.
        private static readonly (ShadowSystem systems, Type patch)[] patches = [
            (ShadowSystem.SunLayer, typeof(SectionLayer_SunShadows_Regenerate_Patch)),
            (ShadowSystem.Structures, typeof(Graphic_Shadow_Print_Structure_Patch)),
            (ShadowSystem.Ancients, typeof(Graphic_Linked_Print_Patch)),
            (ShadowSystem.Structures | ShadowSystem.PawnShadows, typeof(Graphic_Shadow_DrawWorker_Patch)),
            (ShadowSystem.Doors, typeof(Building_Door_DrawMovers_Patch)),
            (ShadowSystem.Doors, typeof(DoorGraphic_Draw_Patch)),
            (ShadowSystem.TreePair, typeof(Plant_Print_Patch)),
            (ShadowSystem.Trees, typeof(Plant_Growth_Patch)),
            (ShadowSystem.Boulders, typeof(Graphic_Print_BoulderShadow_Patch)),
            (ShadowSystem.Sprites, typeof(SkyManager_SkyManagerUpdate_Patch)),
            (ShadowSystem.All, typeof(ShadowLoad_Patch))
        ];

        internal static void Apply(ShadowSystem previous, ShadowSystem selected)
        {
            foreach (var (systems, type) in patches)
            {
                if (type == typeof(Plant_Growth_Patch) && !ShadowExtensionPlants.HasGrowthThresholds)
                    continue;
                bool install = (selected & systems) != 0;
                if (install == ((previous & systems) != 0))
                    continue;

                var processor = harmony.CreateClassProcessor(type);
                if (install)
                    processor.Patch();
                else
                    processor.Unpatch();
            }
        }

        internal static void CountRebuilds(bool enable)
        {
            var counter = harmony.CreateClassProcessor(typeof(ShadowRebuildCount_Patch));
            if (enable)
                counter.Patch();
            else
                counter.Unpatch();
        }
    }
}
