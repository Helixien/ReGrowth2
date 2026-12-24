using HarmonyLib;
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
        TreePair = Trees | TreeMask,
        AncientStructures = Ancients | Exostriders,
        Buildings = Walls | Doors,
        Structures = AncientStructures | Buildings,
        SunLayer = Rocks | Structures,
        Sprites = TreePair | Boulders,
        All = SunLayer | Sprites | Pawns
    }

    internal static class ShadowRenderer
    {
        private static readonly Harmony harmony = new("ReGrowthCore.RealisticShadows");

        // Install each hook once, and only while a selected feature uses it.
        // The profiler can temporarily narrow the selection without repatching.
        private static readonly (ShadowSystem systems, Type patch)[] patches = [
            (ShadowSystem.SunLayer, typeof(SectionLayer_SunShadows_Regenerate_Patch)),
            (ShadowSystem.Structures, typeof(Graphic_Shadow_Print_Structure_Patch)),
            (ShadowSystem.Structures | ShadowSystem.Pawns, typeof(Graphic_Shadow_DrawWorker_Patch)),
            (ShadowSystem.Doors, typeof(Building_Door_DrawMovers_Patch)),
            (ShadowSystem.Doors, typeof(DoorGraphic_Draw_Patch)),
            (ShadowSystem.TreePair, typeof(Plant_Print_Patch)),
            (ShadowSystem.Boulders, typeof(Graphic_Print_BoulderShadow_Patch)),
            (ShadowSystem.Sprites, typeof(SkyManager_SkyManagerUpdate_Patch)),
            (ShadowSystem.All, typeof(ShadowLoad_Patch))
        ];

        internal static ShadowSystem Configured { get; private set; }
        internal static ShadowSystem Mode = ShadowSystem.All;
        internal static ShadowSystem Active => Configured & Mode;
        internal static bool Enabled(ShadowSystem systems) => (Active & systems) != 0;

        internal static void Configure(ShadowSystem selected)
        {
            if (selected == Configured)
                return;

            long start = Stopwatch.GetTimestamp();
            ShadowSystem previous = Active;
            ShadowProfiler.Reset(selected);
            foreach (var (systems, type) in patches)
            {
                bool install = (selected & systems) != 0;
                if (install == ((Configured & systems) != 0))
                    continue;

                var processor = harmony.CreateClassProcessor(type);
                if (install)
                    processor.Patch();
                else
                    processor.Unpatch();
            }

            if ((Configured & ShadowSystem.TreePair) != 0 && (selected & ShadowSystem.TreePair) == 0)
                TreeShadow.StopWind();
            if ((Configured & ShadowSystem.SunLayer) != 0 && (selected & ShadowSystem.SunLayer) == 0)
                SectionLayer_SunShadows_Regenerate_Patch.ClearStencils();

            Configured = selected;
            Mode = ShadowSystem.All;
            ShadowProfiling.PatchMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            Invalidate(previous ^ Active);
        }

        internal static void CountRebuilds(bool enable)
        {
            var counter = harmony.CreateClassProcessor(typeof(ShadowRebuildCount_Patch));
            if (enable)
                counter.Patch();
            else
                counter.Unpatch();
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
            return enabled & StructureShadow.SystemFor(def);
        }

        // Called immediately after the game printed the sprite. Its last four
        // vertices describe the actual atlas variant, flip and world position.
        internal static bool PrintSprite(Thing thing, MapDrawLayer layer, Material material, Vector2 size,
            Material source = null, bool baseSprite = true)
        {
            if (!DebugViewSettings.drawShadows)
                return false;

            var system = SystemFor(thing, ShadowSystem.Sprites);
            if (system == ShadowSystem.None)
                return false;
            bool boulder = system == ShadowSystem.Boulders;
            bool maskOnly = !boulder && (!baseSprite || (system & ShadowSystem.Trees) == 0);
            if (maskOnly && (system & ShadowSystem.TreeMask) == 0)
                return false;

            var sample = ShadowProfiling.Building;
            long start = sample == null ? 0 : Stopwatch.GetTimestamp();
            bool cast = false;
            if (ShadowPlane.TryGet(layer, material, out var plane))
                cast = boulder ? plane.PrintBoulder(Mathf.Clamp01(thing.def.fillPercent))
                    : TreeShadow.TryPrint(plane, (Plant)thing, size, source, maskOnly, ref start);
            if (!maskOnly)
                sample?.RecordBuild(boulder ? ShadowSystem.Boulders : ShadowSystem.Trees, start, cast, !cast);
            return cast;
        }

        // Graphic_Shadow has separate static and realtime entry points. Both
        // must agree on eligibility, duplicate suppression and fallback.
        internal static bool TryReplaceStructure(Thing thing, Graphic_Shadow current, ShadowData data,
            Rot4 facing, float angle, SectionLayer layer, Vector3 origin)
        {
            if (data == null || data.volume.y <= 0f)
                return false;
            var system = SystemFor(thing, ShadowSystem.Structures);
            if (system == ShadowSystem.None ||
                (data != thing.def.graphicData?.shadowData && data != thing.Graphic?.data?.shadowData))
                return false;

            // Graphic_Random prints the variant before the collection. Skip
            // the latter if both inherited the same shadow data.
            if (thing.Graphic is Graphic_Random random && random.ShadowGraphic == current
                && random.SubGraphicFor(thing)?.data?.shadowData == data)
                return true;

            var sample = ShadowProfiling.Building;
            long start = sample == null ? 0 : Stopwatch.GetTimestamp();
            if (!StructureShadow.TryGet(thing, thing.Graphic, facing, angle, out var shadow))
                return false;
            if (layer != null)
            {
                shadow.Print(layer.GetSubMesh(MatBases.SunShadowFade), thing, data.volume.y, true);
                sample?.RecordBuild(system, start, true);
            }
            else
            {
                shadow.Draw(origin, data.volume.y, true, false);
                ShadowProfiling.Drawing?.RecordDraw(system);
            }
            return true;
        }
    }
}
