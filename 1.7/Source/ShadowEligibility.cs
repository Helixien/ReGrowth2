using RimWorld;
using System;
using System.Collections.Generic;
using Verse;

namespace ReGrowthCore
{
    [Flags]
    internal enum ShadowSystem
    {
        None = 0,
        Trees = 1,
        Boulders = 2,
        Rocks = 4,
        Pawns = 8,
        Ancients = 16,
        Walls = 32,
        Doors = 64,
        GlassWalls = 128,
        Buildings = Walls | Doors,
        Structures = Ancients | Buildings | GlassWalls,
        SunLayer = Rocks | Structures,
        Sprites = Trees | Boulders,
        All = SunLayer | Sprites | Pawns
    }

    internal readonly record struct PlantSelection(ShadowExtensionPlants Extension, bool IsTree, bool Cast, bool Mask);

    internal static class ShadowEligibility
    {
        private static readonly Dictionary<ThingDef, ShadowSystem> buildingSystems = [];
        private static Dictionary<ThingDef, ShadowExtensionBuildings> buildingExtensions;
        private static ShadowSystem extensionSystems;
        private static bool? hasRealtimePlants;

        internal static bool HasGlassWalls => (BuildingExtensionSystems & ShadowSystem.GlassWalls) != 0;

        internal static ShadowSystem BuildingExtensionSystems
        {
            get
            {
                if (buildingExtensions == null)
                {
                    buildingExtensions = [];
                    foreach (var def in DefDatabase<ThingDef>.AllDefsListForReading)
                    {
                        if (def.category == ThingCategory.Building && !def.dontPrint
                            && def.drawerType != DrawerType.RealtimeOnly && def.building?.isNaturalRock != true
                            && def.GetModExtension<ShadowExtensionBuildings>() is { } extension
                            && !typeof(Building_Door).IsAssignableFrom(def.thingClass))
                        {
                            buildingExtensions.Add(def, extension);
                            extensionSystems |= extension.System;
                            // A disabled glass wall must not fall through to ordinary wall shadows.
                            if (extension.isGlassWall)
                                buildingSystems[def] = ShadowSystem.GlassWalls;
                        }
                    }
                }
                return extensionSystems;
            }
        }

        internal static ShadowExtensionBuildings BuildingExtension(ThingDef def) =>
            ShadowRenderer.Enabled(extensionSystems) && buildingExtensions.TryGetValue(def, out var extension)
                && ShadowRenderer.Enabled(extension.System) ? extension : null;

        internal static bool HasRealtimePlants => hasRealtimePlants ??= DefDatabase<ThingDef>.AllDefsListForReading
            .Exists(def => def.plant != null && def.drawerType == DrawerType.RealtimeOnly
                && def.HasModExtension<ShadowExtensionPlants>());

        internal static PlantSelection ForPlant(Plant plant)
        {
            if (!DebugViewSettings.drawShadows)
                return default;
            var def = plant.def;
            var extension = def.GetModExtension<ShadowExtensionPlants>();
            if (def.drawerType == DrawerType.RealtimeOnly && extension is null)
                return default;

            var tree = def.plant.IsTree || extension?.treatAsTree is true;
            return new PlantSelection(extension, tree, extension?.castRealisticShadow ?? tree,
                !(extension?.isLowPlant ?? tree is false));
        }

        internal static bool RealtimePlantVisible(Plant plant) =>
            plant.def.drawerType == DrawerType.RealtimeOnly && plant.Spawned && plant.Map == Find.CurrentMap
            && plant.Map.Biome.disableShadows is false && !plant.Position.Fogged(plant.Map) && !plant.Position.Roofed(plant.Map);

        internal static bool IsBoulder(Thing thing) =>
            thing is Mineable && DebugViewSettings.drawShadows
            && thing.def.HasModExtension<BoulderProperties>() && NeedsShadow(thing.def);

        internal static bool NeedsShadow(ThingDef def) =>
            def.staticSunShadowHeight <= 0f && def.graphicData.shadowData is null;

        internal static bool DoorVisible(Building_Door door) =>
            DebugViewSettings.drawShadows && door.Spawned && door.Map == Find.CurrentMap
            && door.Map.Biome.disableShadows is false && !door.Position.Fogged(door.Map);

        internal static ShadowSystem ForBuilding(Thing thing)
        {
            if (!buildingSystems.TryGetValue(thing.def, out var system))
            {
                system = Classify(thing);
                buildingSystems.Add(thing.def, system);
            }
            system &= ShadowRenderer.Active;
            if (system == ShadowSystem.Walls && thing.def == ShadowDefOf.Fence
                && thing.Stuff?.stuffProps?.categories?.Contains(StuffCategoryDefOf.Woody) != true)
                return ShadowSystem.None;
            return system;
        }

        private static ShadowSystem Classify(Thing thing)
        {
            var def = thing.def;
            if (thing is Building_Door)
            {
                return ShadowSystem.Doors;
            }
            if (def.building?.isNaturalRock is true)
            {
                return def.size == IntVec2.One ? ShadowSystem.Rocks : ShadowSystem.None;
            }
            if (thing is not Building || def.category != ThingCategory.Building)
            {
                return ShadowSystem.None;
            }

            var data = def.graphicData;
            if (def == ShadowDefOf.Fence || def.IsWall || data?.Linked is true
                && ((data.linkFlags & (LinkFlags.Wall | LinkFlags.BurrowWall)) != 0
                    || def.defName.EndsWith("Wall", StringComparison.OrdinalIgnoreCase)))
            {
                return ShadowSystem.Walls;
            }

            return def.HasModExtension<ShadowExtensionAncients>() || Contains(def.defName, "Exostrider")
                || Contains(def.defName, "Ancient") || Contains(def.defName, "Wreck")
                || Contains(data?.texPath, "/Ruins/") || Contains(data?.texPath, "/Ancient/")
                ? ShadowSystem.Ancients : ShadowSystem.None;
        }

        private static bool Contains(string value, string token) =>
            value?.Contains(token, StringComparison.OrdinalIgnoreCase) is true;
    }
}
