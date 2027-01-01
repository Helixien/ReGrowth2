using RimWorld;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    internal static class ShadowRenderer
    {
        private static bool initialized;
        private static (ShadowSystem selected, bool fadeTreeShadows, bool profiler) pending;

        internal static ShadowSystem Configured { get; private set; }
        internal static ShadowSystem Mode { get; private set; } = ShadowSystem.All;
        internal static ShadowSystem Active { get; private set; }
        internal static bool FadeTreeShadows { get; private set; }

        internal static bool Enabled(ShadowSystem systems) => (Active & systems) != 0;

        internal static void Initialize()
        {
            initialized = true;
            Configure(pending.selected, pending.fadeTreeShadows, pending.profiler);
        }

        internal static void Configure(ShadowSystem selected, bool fadeTreeShadows, bool profiler)
        {
            // ModSettingsFramework can apply settings before the optional wall definitions exist.
            if (!initialized)
            {
                pending = (selected, fadeTreeShadows, profiler);
                return;
            }
            if ((selected & ShadowSystem.GlassWalls) != 0 && !ShadowEligibility.HasGlassWalls)
                selected &= ~ShadowSystem.GlassWalls;

            if (selected == Configured && fadeTreeShadows == FadeTreeShadows && profiler == ShadowProfiler.Enabled)
                return;

            bool fadeChanged = fadeTreeShadows != FadeTreeShadows;
            Configured = selected;
            FadeTreeShadows = fadeTreeShadows;
            ShadowProfiler.Reset(profiler);
            Invalidate(SetMode(ShadowSystem.All, fadeChanged));
        }

        // The benchmark rebuilds its test map synchronously after this transition.
        internal static ShadowSystem SetMode(ShadowSystem mode, bool fadeChanged = false)
        {
            var previous = Active;
            Mode = mode;
            Active = Configured & mode;
            ShadowPatches.Apply();

            var changed = previous ^ Active;
            if (fadeChanged && Enabled(ShadowSystem.Trees))
                changed |= ShadowSystem.Trees;
            if ((previous & changed & ShadowSystem.Trees) != 0)
            {
                RealtimeTreeShadow.Clear();
                if (!Enabled(ShadowSystem.Trees))
                    TreeShadow.StopWind();
            }
            if ((previous & ShadowSystem.SunLayer) != 0 && !Enabled(ShadowSystem.SunLayer))
                SectionShadow.Clear();
            return changed;
        }

        internal static void Invalidate(ShadowSystem changed)
        {
            if (changed == ShadowSystem.None || Current.ProgramState != ProgramState.Playing || Current.Game == null)
                return;
            ulong flags = 0;
            if ((changed & (ShadowSystem.Sprites | ShadowSystem.Structures)) != 0)
                flags |= MapMeshFlagDefOf.Things;
            if ((changed & ShadowSystem.SunLayer) != 0)
                flags |= MapMeshFlagDefOf.Buildings;
            if (flags != 0)
                foreach (var map in Find.Maps)
                    map.mapDrawer.WholeMapChanged(flags);
        }

        internal static bool TryReplaceStructure(Thing thing, Graphic_Shadow current, ShadowData data,
            Rot4 facing, float angle, SectionLayer layer, Vector3 origin)
        {
            if (!Enabled(ShadowSystem.Structures) || data.volume.y <= 0f)
                return false;
            bool overridden = ShadowEligibility.BuildingExtension(thing.def) != null;
            if (!overridden && (ShadowEligibility.ForBuilding(thing) & ShadowSystem.Structures) == 0)
                return false;

            var graphic = thing.Graphic;
            if (data != thing.def.graphicData.shadowData && data != graphic.data?.shadowData)
                return false;
            if (overridden)
                return true;
            if (graphic is Graphic_Random random && random.ShadowGraphic == current
                && random.SubGraphicFor(thing).data?.shadowData == data)
                return true;

            return TryRenderStructure(thing, graphic, data.volume.y, facing, angle, layer, origin);
        }

        internal static bool TryRenderStructure(Thing thing, Graphic graphic, float height, Rot4 facing, float angle,
            SectionLayer layer, Vector3 origin, ShadowExtensionBuildings building = null, string shadowMaskPath = null)
        {
            if (building != null && height <= 0f)
                return true;
            if (!StructureShadow.TryGet(thing, graphic, facing, angle, out var shadow,
                building?.shadowMaskPath ?? shadowMaskPath, allowRectangle: building != null))
                return false;
            if (layer != null)
                shadow.Print(layer, thing, height, building == null, building?.shadowStrength ?? 1f);
            else
                shadow.Draw(origin, height, true);
            return true;
        }
    }
}
