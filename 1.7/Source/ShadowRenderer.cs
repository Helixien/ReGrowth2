using RimWorld;
using System;
using System.Diagnostics;
using UnityEngine;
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
        LightSources = 512,
        TreePair = Trees | TreeMask,
        AncientStructures = Ancients | Exostriders,
        Buildings = Walls | Doors,
        Structures = AncientStructures | Buildings,
        SunLayer = Rocks | Structures,
        Sprites = TreePair | Boulders,
        Defaults = SunLayer | Sprites | Pawns,
        All = Defaults | LightSources
    }

    internal static class ShadowRenderer
    {
        private static ShadowSystem mode = ShadowSystem.All;

        internal static ShadowSystem Configured { get; private set; }
        internal static ShadowSystem Active { get; private set; }

        // Settings and profiler passes use the same transition. A baseline
        // must also unregister wind updates from the previous tree pass.
        internal static ShadowSystem Mode
        {
            get => mode;
            set
            {
                var next = Configured & value;
                if (Enabled(ShadowSystem.TreePair) && (next & ShadowSystem.TreePair) == 0)
                    TreeShadow.StopWind();
                if (Enabled(ShadowSystem.LightSources) && (next & ShadowSystem.LightSources) == 0)
                    LightShadow.Clear();
                mode = value;
                Active = next;
            }
        }

        internal static bool Enabled(ShadowSystem systems) => (Active & systems) != 0;

        internal static void Configure(ShadowSystem selected)
        {
            if (selected == Configured)
                return;

            ShadowSystem previous = Active;
            ShadowProfiler.Reset(selected);
            long start = Stopwatch.GetTimestamp();
            ShadowPatches.Apply(Configured, selected);
            ShadowProfiler.PatchMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;

            if ((Configured & ShadowSystem.SunLayer) != 0 && (selected & ShadowSystem.SunLayer) == 0)
                SectionShadow.ClearStencils();

            Configured = selected;
            Mode = ShadowSystem.All;
            Invalidate(previous ^ Active);
        }

        internal static void Invalidate(ShadowSystem changed)
        {
            if (Current.ProgramState != ProgramState.Playing || Current.Game == null)
                return;
            ulong flags = 0;
            if ((changed & (ShadowSystem.Sprites | ShadowSystem.Structures)) != 0)
                flags |= MapMeshFlagDefOf.Things;
            if ((changed & ShadowSystem.SunLayer) != 0)
                flags |= MapMeshFlagDefOf.Buildings;
            if (flags != 0)
                foreach (var map in Find.Maps)
                    map.mapDrawer?.WholeMapChanged(flags);
        }

        // Every printer and realtime draw goes through this selection before
        // looking up artwork or creating meshes. Restrict it to the systems
        // handled by the calling game layer so a sprite cannot cast twice.
        internal static ShadowSystem SystemFor(Thing thing, ShadowSystem eligible)
        {
            var enabled = Active & eligible;
            if (enabled == ShadowSystem.None || thing == null)
                return ShadowSystem.None;

            if (thing is Pawn)
                return enabled & ShadowSystem.Pawns;
            if (thing is Plant tree)
            {
                // Leave the dwarf palm's vanilla shadow in place. Omitting its
                // protection mask lets nearby shadows fall across the palm.
                if (!tree.def.plant.IsTree || tree.def.defName == "RG_Plant_TreeDwarfPalm")
                    return ShadowSystem.None;
                return enabled & ShadowSystem.TreePair;
            }
            if (thing is Building_Door)
                return enabled & ShadowSystem.Doors;

            var def = thing.def;
            if ((enabled & ShadowSystem.Boulders) != 0 && thing is Mineable
                && def.staticSunShadowHeight <= 0f && def.graphicData?.shadowData == null
                && def.defName?.StartsWith("RG_BoulderRock", StringComparison.Ordinal) == true)
                return ShadowSystem.Boulders;
            if (def.building?.isNaturalRock == true)
                return def.size.x == 1 && def.size.z == 1 ? enabled & ShadowSystem.Rocks : ShadowSystem.None;

            if ((enabled & ShadowSystem.Structures) == 0 || thing is not Building)
                return ShadowSystem.None;

            // Wood and stone fences can share the same atlas. Check the actual material.
            if (def.defName == "Fence")
                return (enabled & ShadowSystem.Walls) != 0
                    && thing.Stuff?.stuffProps?.categories?.Contains(StuffCategoryDefOf.Woody) == true
                    ? ShadowSystem.Walls : ShadowSystem.None;

            return enabled & StructureShadow.SystemFor(def);
        }

        // Both sprite hooks use the four corners that the game just printed.
        // Eligibility is checked before looking up materials or touching the mesh.
        internal static bool TryGetSprite(Thing thing, MapDrawLayer layer, Material material, out ShadowPlane plane)
        {
            plane = default;
            if (!DebugViewSettings.drawShadows)
                return false;

            var system = SystemFor(thing, ShadowSystem.Sprites);
            if (system == ShadowSystem.None)
                return false;

            long start = ShadowProfiler.StartBuild();
            if (ShadowPlane.TryGet(layer, material, system, start, out plane))
                return true;

            var cast = system & (ShadowSystem.Trees | ShadowSystem.Boulders);
            if (cast != ShadowSystem.None)
                ShadowProfiler.Building?.RecordBuild(cast, start, false, true);
            return false;
        }

        // Graphic_Shadow has separate static and realtime entry points. Both
        // must agree on eligibility, duplicate suppression and fallback.
        internal static bool TryReplaceStructure(Thing thing, Graphic_Shadow current, ShadowData data,
            Rot4 facing, float angle, SectionLayer layer, Vector3 origin)
        {
            if (data == null || data.volume.y <= 0f)
                return false;
            var system = SystemFor(thing, ShadowSystem.Structures);
            if (system == ShadowSystem.None)
                return false;

            var graphic = thing.Graphic;
            if (data != thing.def.graphicData?.shadowData && data != graphic?.data?.shadowData)
                return false;

            // Graphic_Random prints the variant before the collection. Skip
            // the latter if both inherited the same shadow data.
            if (graphic is Graphic_Random random && random.ShadowGraphic == current
                && random.SubGraphicFor(thing)?.data?.shadowData == data)
                return true;

            return TryRenderStructure(thing, graphic, system, data.volume.y, facing, angle, layer, origin);
        }

        internal static bool TryRenderStructure(Thing thing, Graphic graphic, ShadowSystem system,
            float height, Rot4 facing, float angle, SectionLayer layer, Vector3 origin)
        {
            long start = ShadowProfiler.StartBuild();
            if (!StructureShadow.TryGet(thing, graphic, facing, angle, out var shadow))
                return false;

            // Thin rails and wire lose their outer edges when faded to white.
            bool fade = thing.def.defName is not ("Fence" or "AncientRazorWire");
            if (layer != null)
            {
                var material = fade ? MatBases.SunShadowFade : MatBases.SunShadow;
                shadow.Print(layer.GetSubMesh(material), thing, height, fade);
                ShadowProfiler.Building?.RecordBuild(system, start, true);
            }
            else
            {
                shadow.Draw(origin, height, fade, false);
                ShadowProfiler.Drawing?.RecordDraw(system);
            }
            return true;
        }
    }
}
