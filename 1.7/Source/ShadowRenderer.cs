using RimWorld;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    internal static class ShadowRenderer
    {
        internal static ShadowSystem Configured { get; private set; }
        internal static ShadowSystem Mode { get; set; } = ShadowSystem.All;
        internal static ShadowSystem Active => Configured & Mode;
        internal static bool FadeTreeShadows { get; private set; }

        internal static bool Enabled(ShadowSystem systems) => (Active & systems) != 0;

        internal static void Configure(ShadowSystem selected, bool fadeTreeShadows, bool profiler)
        {
            if (selected == Configured && fadeTreeShadows == FadeTreeShadows && profiler == ShadowProfiler.Enabled)
                return;

            var previous = Active;
            bool fadeChanged = fadeTreeShadows != FadeTreeShadows;
            Configured = selected;
            FadeTreeShadows = fadeTreeShadows;
            Mode = ShadowSystem.All;
            ShadowProfiler.Reset(profiler);
            Invalidate((previous ^ Active) | (fadeChanged ? ShadowSystem.Trees : ShadowSystem.None));
        }

        internal static void Invalidate(ShadowSystem changed)
        {
            if (Current.ProgramState != ProgramState.Playing)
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
            if (data.volume.y <= 0f || (ShadowEligibility.ForBuilding(thing) & ShadowSystem.Structures) == 0)
                return false;

            var graphic = thing.Graphic;
            if (data != thing.def.graphicData.shadowData && data != graphic.data?.shadowData)
                return false;
            if (graphic is Graphic_Random random && random.ShadowGraphic == current
                && random.SubGraphicFor(thing).data?.shadowData == data)
                return true;

            return TryRenderStructure(thing, graphic, data.volume.y, facing, angle, layer, origin);
        }

        internal static bool TryRenderStructure(Thing thing, Graphic graphic, float height, Rot4 facing, float angle,
            SectionLayer layer, Vector3 origin)
        {
            if (!StructureShadow.TryGet(thing, graphic, facing, angle, out var shadow))
                return false;
            if (layer != null)
                shadow.Print(layer.GetSubMesh(MatBases.SunShadowFade), thing, height, true);
            else
                shadow.Draw(origin, height, true);
            return true;
        }
    }
}
