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
        Buildings = Walls | Doors,
        Structures = Ancients | Buildings,
        SunLayer = Rocks | Structures,
        Sprites = Trees | Boulders,
        All = SunLayer | Sprites | Pawns
    }

    internal readonly record struct PlantSelection(ShadowExtensionPlants Extension, bool IsTree, bool Cast, bool Mask);

    internal static class ShadowEligibility
    {
        private static readonly Dictionary<ThingDef, ShadowSystem> buildingSystems = [];

        internal static PlantSelection ForPlant(Plant plant)
        {
            var def = plant.def;
            var extension = def.GetModExtension<ShadowExtensionPlants>();
            if (!ShadowRenderer.Enabled(ShadowSystem.Trees) || DebugViewSettings.drawShadows is false
                || def.drawerType == DrawerType.RealtimeOnly && extension is null)
                return default;

            var tree = def.plant.IsTree || extension?.treatAsTree is true;
            return new PlantSelection(extension, tree, extension?.castRealisticShadow ?? tree,
                !(extension?.isLowPlant ?? tree is false));
        }

        internal static bool RealtimePlantVisible(Plant plant) =>
            plant.def.drawerType == DrawerType.RealtimeOnly && plant.Spawned && plant.Map == Find.CurrentMap
            && plant.Map.Biome.disableShadows is false && !plant.Position.Fogged(plant.Map) && !plant.Position.Roofed(plant.Map);

        internal static bool IsBoulder(Thing thing) =>
            thing is Mineable && ShadowRenderer.Enabled(ShadowSystem.Boulders) && DebugViewSettings.drawShadows
            && thing.def.HasModExtension<BoulderProperties>() && NeedsShadow(thing.def);

        internal static bool NeedsShadow(ThingDef def) =>
            def.staticSunShadowHeight <= 0f && def.graphicData.shadowData is null;

        internal static bool DoorVisible(Building_Door door) =>
            ShadowRenderer.Enabled(ShadowSystem.Doors) && DebugViewSettings.drawShadows
            && door.Spawned && door.Map == Find.CurrentMap
            && door.Map.Biome.disableShadows is false && !door.Position.Fogged(door.Map);

        internal static ShadowSystem ForBuilding(Thing thing)
        {
            if (thing.def == ShadowDefOf.Fence && !thing.Stuff.stuffProps.categories.Contains(StuffCategoryDefOf.Woody))
                return ShadowSystem.None;
            if (!buildingSystems.TryGetValue(thing.def, out var system))
            {
                system = Classify(thing);
                buildingSystems.Add(thing.def, system);
            }
            return system & ShadowRenderer.Active;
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
