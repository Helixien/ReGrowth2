using RimWorld;
using System.Diagnostics;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    internal static class ShadowRenderer
    {
        private static ShadowSystem mode = ShadowSystem.All;

        internal static ShadowSystem Configured { get; private set; }
        internal static ShadowSystem Active { get; private set; }
        internal static bool FadeTreeShadows { get; private set; }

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
                mode = value;
                Active = next;
            }
        }

        internal static bool Enabled(ShadowSystem systems) => (Active & systems) != 0;

        internal static void Configure(ShadowSystem selected, bool fadeTreeShadows = false)
        {
            fadeTreeShadows &= (selected & ShadowSystem.Trees) != 0;
            bool fadeChanged = fadeTreeShadows != FadeTreeShadows;
            long start = Stopwatch.GetTimestamp();
            bool patchesChanged = ShadowPatches.Apply(selected);
            if (patchesChanged)
                ShadowProfiler.PatchMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            if (selected == Configured && !fadeChanged && !patchesChanged)
                return;

            ShadowSystem previous = Active;
            ShadowProfiler.Reset(selected);

            if ((Configured & ShadowSystem.SunLayer) != 0 && (selected & ShadowSystem.SunLayer) == 0)
                SectionShadow.ClearStencils();

            if (fadeChanged || ((Configured ^ selected) & ShadowSystem.TreePair) != 0)
                RealtimeTreeShadow.Clear();

            Configured = selected;
            FadeTreeShadows = fadeTreeShadows;
            Mode = ShadowSystem.All;
            Invalidate((previous ^ Active) | (fadeChanged ? ShadowSystem.Trees : ShadowSystem.None));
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

        // Both sprite hooks use the four corners that the game just printed.
        // Eligibility is checked before looking up materials or touching the mesh.
        internal static bool TryGetSprite(ShadowSystem system, MapDrawLayer layer, Material material, out ShadowPlane plane)
        {
            plane = default;
            if (system == ShadowSystem.None || !DebugViewSettings.drawShadows)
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
            var system = ShadowEligibility.ForBuilding(thing, ShadowSystem.Structures);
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
            if (layer != null)
            {
                shadow.Print(layer.GetSubMesh(MatBases.SunShadowFade), thing, height, true);
                ShadowProfiler.Building?.RecordBuild(system, start, true);
            }
            else
            {
                shadow.Draw(origin, height, true, false);
                ShadowProfiler.Drawing?.RecordDraw(system);
            }
            return true;
        }
    }
}
