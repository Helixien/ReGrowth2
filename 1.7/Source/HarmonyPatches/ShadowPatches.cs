using HarmonyLib;
using System;
using System.Collections.Generic;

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
            (ShadowSystem.Ancients, typeof(Thing_Print_AncientShadow_Patch)),
            (ShadowSystem.Structures | ShadowSystem.Pawns, typeof(Graphic_Shadow_DrawWorker_Patch)),
            (ShadowSystem.Doors, typeof(Building_Door_DrawMovers_Patch)),
            (ShadowSystem.Doors, typeof(DoorGraphic_Draw_Patch)),
            (ShadowSystem.TreePair, typeof(Plant_Print_Patch)),
            (ShadowSystem.TreePair, typeof(Thing_DrawAt_Patch)),
            (ShadowSystem.Trees, typeof(Plant_Growth_Patch)),
            (ShadowSystem.Boulders, typeof(Graphic_Print_BoulderShadow_Patch)),
            (ShadowSystem.Sprites, typeof(SkyManager_SkyManagerUpdate_Patch)),
            (ShadowSystem.All, typeof(ShadowLoad_Patch))
        ];

        // Settings can be read before extensions resolve. Reconcile against
        // installed hooks again at startup, even if the settings are unchanged.
        private static readonly HashSet<Type> installed = new();

        internal static bool Apply(ShadowSystem selected)
        {
            bool changed = false;
            foreach (var (systems, type) in patches)
            {
                var required = systems;
                if (type == typeof(Thing_Print_AncientShadow_Patch) && !ShadowExtensionAncients.HasHeights)
                    required = ShadowSystem.None;
                if (type == typeof(Plant_Growth_Patch) && !ShadowExtensionPlants.HasGrowthThresholds)
                    required = ShadowSystem.None;
                if (type == typeof(Thing_DrawAt_Patch) && !ShadowExtensionPlants.HasRealtimePlants)
                    required = ShadowSystem.None;
                if (type == typeof(Graphic_Shadow_DrawWorker_Patch) && ShadowExtensionPlants.HasRealtimePlants)
                    required |= ShadowSystem.Trees;

                bool install = (selected & required) != 0;
                if (install == installed.Contains(type))
                    continue;

                var processor = harmony.CreateClassProcessor(type);
                if (install)
                {
                    processor.Patch();
                    installed.Add(type);
                }
                else
                {
                    processor.Unpatch();
                    installed.Remove(type);
                }
                changed = true;
            }
            return changed;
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
