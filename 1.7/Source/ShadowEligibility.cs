using RimWorld;
using System;
using Verse;

namespace ReGrowthCore
{
    [Flags]
    internal enum ShadowSystem
    {
        None = 0,
        Trees = 1,
        TreeMask = 2,
        Boulders = 4,
        Rocks = 8,
        Pawns = 16,
        Ancients = 32,
        Exostriders = 64,
        Walls = 128,
        Doors = 256,
        TreePair = Trees | TreeMask,
        AncientStructures = Ancients | Exostriders,
        Buildings = Walls | Doors,
        Structures = AncientStructures | Buildings,
        SunLayer = Rocks | Structures,
        Sprites = TreePair | Boulders,
        All = SunLayer | Sprites | Pawns
    }

    internal static class ShadowEligibility
    {
        // Only replace the race's own body shadow. Leave independent gear and graphic shadows alone.
        internal static BodyTypeDef PawnBody(Pawn pawn, ShadowData data) =>
            ShadowRenderer.Enabled(ShadowSystem.Pawns) && pawn.RaceProps.Humanlike
            && data != null && data == pawn.RaceProps.specialShadowData ? pawn.story?.bodyType : null;

        internal readonly record struct PlantSelection(ShadowSystem System, ShadowExtensionPlants Extension,
            bool SuppressVanilla, bool IsTree)
        {
            public float ContactScale => IsTree && Extension?.contactShadow != false
                ? Extension?.contactShadowScale ?? 1f : 0f;
        }

        internal static bool IsShadowTree(ThingDef def, ShadowExtensionPlants extension) =>
            def.plant.IsTree || extension?.treatAsTree == true;

        internal static bool Casts(ThingDef def, ShadowExtensionPlants extension, out bool tree)
        {
            tree = IsShadowTree(def, extension);
            return extension?.castRealisticShadow ?? tree;
        }

        // Decide once for all quads of a plant, including its snow overlay.
        internal static PlantSelection ForPlant(Plant plant)
        {
            var enabled = ShadowRenderer.Active & ShadowSystem.TreePair;
            if (enabled == ShadowSystem.None || !DebugViewSettings.drawShadows)
                return default;

            var extension = plant.def.GetModExtension<ShadowExtensionPlants>();
            if (plant.def.drawerType == DrawerType.RealtimeOnly && extension == null)
                return default;
            bool cast = Casts(plant.def, extension, out bool tree) && (enabled & ShadowSystem.Trees) != 0;
            bool low = extension?.isLowPlant ?? !tree;
            var system = low ? ShadowSystem.None : enabled & ShadowSystem.TreeMask;
            bool immature = cast && extension?.minimumGrowth is float minimum && plant.Growth < minimum;
            if (cast && !immature)
                system |= ShadowSystem.Trees;
            return new PlantSelection(system, extension, immature, tree);
        }

        internal static bool RealtimePlantVisible(Plant plant) =>
            plant.def.drawerType == DrawerType.RealtimeOnly && ShadowRenderer.Enabled(ShadowSystem.TreePair)
            && DebugViewSettings.drawShadows && plant.Spawned && plant.Map == Find.CurrentMap
            && plant.Map.Biome?.disableShadows != true && !plant.Position.Fogged(plant.Map)
            && !plant.Position.Roofed(plant.Map);

        // Extra casts are only needed when the definition has no shadow of its own.
        private static bool NeedsShadow(ThingDef def) =>
            def.staticSunShadowHeight <= 0f && def.graphicData?.shadowData == null;

        internal static bool IsBoulder(Thing thing) =>
            thing is Mineable && ShadowRenderer.Enabled(ShadowSystem.Boulders)
            && NeedsShadow(thing.def) && thing.def.defName?.StartsWith("RG_BoulderRock", StringComparison.Ordinal) == true;

        internal static bool NeedsRazorWireShadow(Thing thing, Graphic_Linked graphic) =>
            thing is Building && thing.def.defName == "AncientRazorWire" && DebugViewSettings.drawShadows
            && ForBuilding(thing, ShadowSystem.Ancients) != ShadowSystem.None && NeedsShadow(thing.def)
            && graphic.ShadowGraphic == null && thing.Graphic == graphic;

        internal static float AncientShadowHeight(Thing thing)
        {
            if (thing is not Building || !ShadowRenderer.Enabled(ShadowSystem.Ancients)
                || !DebugViewSettings.drawShadows || thing.def.dontPrint || !NeedsShadow(thing.def))
                return 0f;

            var extension = thing.def.GetModExtension<ShadowExtensionAncients>();
            return extension is { shadowHeight: > 0f and <= 1f } && thing.Graphic?.ShadowGraphic == null
                ? extension.shadowHeight : 0f;
        }

        internal static bool DoorVisible(Building_Door door) =>
            ShadowRenderer.Enabled(ShadowSystem.Doors) && DebugViewSettings.drawShadows
            && door.Spawned && door.Map == Find.CurrentMap
            && door.Map.Biome?.disableShadows != true && !door.Position.Fogged(door.Map);

        // Static and realtime layers only request the systems they can render.
        internal static ShadowSystem ForBuilding(Thing thing, ShadowSystem eligible)
        {
            var enabled = ShadowRenderer.Active & eligible;
            if (enabled == ShadowSystem.None || thing == null)
                return ShadowSystem.None;
            if (thing is Building_Door)
                return enabled & ShadowSystem.Doors;

            var def = thing.def;
            if (def.building?.isNaturalRock == true)
                return def.size.x == 1 && def.size.z == 1 ? enabled & ShadowSystem.Rocks : ShadowSystem.None;
            if ((enabled & ShadowSystem.Structures) == 0 || thing is not Building || def.category != ThingCategory.Building)
                return ShadowSystem.None;

            // Wood and stone fences can share the same atlas. Check the actual material.
            if (def.defName == "Fence")
                return (enabled & ShadowSystem.Walls) != 0
                    && thing.Stuff?.stuffProps?.categories?.Contains(StuffCategoryDefOf.Woody) == true
                    ? ShadowSystem.Walls : ShadowSystem.None;

            var data = def.graphicData;
            if (def.IsWall || (data != null && data.Linked
                && ((data.linkFlags & (LinkFlags.Wall | LinkFlags.BurrowWall)) != 0
                    || def.defName?.EndsWith("Wall", StringComparison.OrdinalIgnoreCase) == true)))
                return enabled & ShadowSystem.Walls;

            if ((enabled & ShadowSystem.AncientStructures) == 0)
                return ShadowSystem.None;

            // Include prefixed mod definitions, wreck variants and the Biotech exostrider.
            static bool Contains(string value, string token) =>
                value?.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;

            if (Contains(def.defName, "Exostrider"))
                return enabled & ShadowSystem.Exostriders;
            return (ShadowExtensionAncients.HasHeights && def.GetModExtension<ShadowExtensionAncients>() != null)
                || Contains(def.defName, "Ancient")
                || Contains(def.defName, "Wreck") || Contains(data?.texPath, "/Ruins/")
                || Contains(data?.texPath, "/Ancient/") ? enabled & ShadowSystem.Ancients : ShadowSystem.None;
        }
    }
}
