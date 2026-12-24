using RimWorld;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    internal static class LightShadow
    {
        private static readonly MaterialPropertyBlock light = new();
        private static readonly int lightId = Shader.PropertyToID("_RGLight");

        private static List<(ThingDef def, LightShadowExtension settings)> sources;
        private static readonly List<Source> visible = new();

        private readonly record struct Source(int Id, IntVec3 Position, LightOcclusion Occlusion,
            Vector3 Anchor, Vector4 Projection, float Intensity, bool Roofed);

        internal static void Clear()
        {
            sources = null;
            visible.Clear();
            LightMix.Clear();
            light.Clear();
            LightOcclusion.Clear();
        }

        // Only index opted-in definitions when this setting is active. The map
        // maintains each definition's spawned buildings as they come and go.
        private static List<(ThingDef, LightShadowExtension)> FindSources()
        {
            var result = new List<(ThingDef, LightShadowExtension)>();
            foreach (var def in DefDatabase<ThingDef>.AllDefsListForReading)
                if (def.GetModExtension<LightShadowExtension>() is { Valid: true } extension)
                    result.Add((def, extension));
            return result;
        }

        internal static void Draw(Map map, CellRect view)
        {
            var material = ShadowDefOf.RG_TorchShadow?.Material;
            if (material == null || !material.shader.isSupported)
                return;

            Collect(map, view);
            if (visible.Count == 0)
                return;

            // Compute each light's share before drawing any shadows. Light without
            // the extension contributes to the total but never submits geometry.
            if (LightMix.NeedsUpdate(map))
            {
                LightMix.Begin(map);
                foreach (var source in visible)
                    LightMix.Add(map, source.Id, source.Position, source.Occlusion, source.Intensity);
                LightMix.AddOtherLights(map);
                foreach (var source in visible)
                    source.Occlusion.UpdateShares(map, source.Position, source.Intensity);
            }

            foreach (var source in visible)
            {
                var cell = source.Position;
                var occlusion = source.Occlusion;
                var projection = source.Projection;
                light.SetVector(lightId, projection);
                occlusion.Bind(light);
                if (occlusion.Overlaps)
                    ResetOverlap(cell, occlusion);
                var origin = new Vector3(projection.x, 0f, projection.y);
                DrawNearby(map, cell, origin, occlusion, material);
                if (occlusion.Draw(source.Anchor, material, light))
                    ShadowProfiler.Drawing?.RecordDraw(ShadowSystem.LightSources);
            }
        }

        private static void Collect(Map map, CellRect view)
        {
            int count = 0;
            sources ??= FindSources();
            foreach (var (def, settings) in sources)
            foreach (var source in map.listerThings.ThingsOfDef(def))
            {
                if (source.TryGetComp<CompGlower>() is not { Glows: true } glower)
                    continue;

                var cell = source.Position;
                float radius = Mathf.Min(glower.GlowRadius, GlowGrid.MaxLightRadius);
                if (!(radius > 0f) || !view.ExpandedBy(Mathf.CeilToInt(radius)).Contains(cell) || cell.Fogged(map))
                    continue;

                bool roofed = map.roofGrid.Roofed(cell);
                float strength = roofed ? 1f : Mathf.Clamp01(1f - map.skyManager.CurSkyGlow);
                if (strength < 0.02f)
                    continue;

                var color = glower.GlowColor;
                float intensity = Mathf.Max(color.r, Mathf.Max(color.g, color.b));
                if (intensity <= 0f)
                    continue;

                var fire = def.GetCompProperties<CompProperties_FireOverlay>();
                var offset = fire?.DrawOffsetForRot(source.Rotation) ?? Vector3.zero;
                var center = cell.ToVector3Shifted();
                // Only move the projection. Wall corners and the roof mask stay
                // anchored to the fixture and share the changing brightness.
                var anchor = InSourceTile(offset);
                var occlusion = LightOcclusion.For(source, radius, anchor);
                occlusion.Prepare(map, cell, roofed);
                occlusion.Motion.Apply(settings, map, roofed, source.thingIDNumber, ref offset, ref strength);
                var origin = center + InSourceTile(offset);
                var projection = new Vector4(origin.x, origin.z, 1f / radius, 0.42f * strength);
                var current = new Source(source.thingIDNumber, cell, occlusion, center + anchor, projection, intensity, roofed);
                if (count < visible.Count)
                {
                    var previous = visible[count];
                    // Ignore animated changes to the projection when comparing fixtures.
                    if (previous.Occlusion != occlusion || previous.Position != cell
                        || previous.Intensity != intensity || previous.Roofed != roofed)
                        LightMix.Invalidate();
                    visible[count] = current;
                }
                else
                {
                    visible.Add(current);
                    LightMix.Invalidate();
                }
                count++;
            }

            if (count < visible.Count)
            {
                visible.RemoveRange(count, visible.Count - count);
                LightMix.Invalidate();
            }
        }

        // The map's transparent queue preserves submission order. Reset just
        // the local shadow bit between lights whose reachable floors overlap.
        private static void ResetOverlap(IntVec3 cell, LightOcclusion occlusion)
        {
            var reset = ShadowDefOf.RG_LightShadowReset?.Material;
            if (reset == null)
                return;
            var center = cell.ToVector3Shifted();
            center.y = AltitudeLayer.Shadows.AltitudeFor();
            var matrix = Matrix4x4.TRS(center, Quaternion.identity, Vector3.one * occlusion.Width);
            Graphics.DrawMesh(MeshPool.plane10, matrix, reset, 0);
            ShadowProfiler.Drawing?.RecordDraw(ShadowSystem.LightSources);
        }

        private static Vector3 InSourceTile(Vector3 offset) =>
            new(Mathf.Clamp(offset.x, -0.49f, 0.49f), 0f, Mathf.Clamp(offset.z, -0.49f, 0.49f));

        private static void DrawNearby(Map map, IntVec3 source, Vector3 origin, LightOcclusion occlusion, Material material)
        {
            foreach (var tile in occlusion.Floor)
            {
                if (tile.Delta == IntVec3.Zero)
                    continue;
                var cell = source + tile.Delta;
                foreach (var thing in map.thingGrid.ThingsListAtFast(cell))
                {
                    // Only visit a multi-cell object at its root.
                    if (thing.Position != cell)
                        continue;

                    if (thing is Pawn pawn)
                    {
                        if (DrawPawn(pawn, map, source, origin, material))
                            ShadowProfiler.Drawing?.RecordDraw(ShadowSystem.LightSources);
                        continue;
                    }

                    float height = Height(thing);
                    if (height <= 0f || !GenSight.LineOfSight(source, cell, map, true))
                        continue;

                    if (StructureShadow.TryGet(thing, thing.Graphic, thing.Rotation, 0f, out var shadow))
                    {
                        shadow.DrawLocal(thing.TrueCenter(), height, material, light);
                        ShadowProfiler.Drawing?.RecordDraw(ShadowSystem.LightSources);
                    }
                }
            }
        }

        private static float Height(Thing thing)
        {
            var def = thing.def;
            if (thing is Building)
            {
                // The occlusion mesh handles wall and doorway edges at full height.
                if (def.blockLight || thing is Building_Door || def.HasModExtension<LightShadowExtension>())
                    return 0f;
                return def.graphicData?.shadowData?.volume.y
                    ?? Mathf.Max(def.staticSunShadowHeight, def.fillPercent);
            }
            if (def.category != ThingCategory.Item)
                return 0f;
            return def.graphicData?.shadowData?.volume.y
                ?? (def.IsWithinCategory(ThingCategoryDefOf.Chunks) ? 0.25f : 0f);
        }

        private static bool DrawPawn(Pawn pawn, Map map, IntVec3 source, Vector3 origin, Material material)
        {
            if (!pawn.RaceProps.Humanlike || pawn.story?.bodyType is not { } type
                || pawn.RaceProps.specialShadowData is not { } data || pawn.GetPosture() != PawnPosture.Standing
                || pawn.IsHiddenFromPlayer() || !GenSight.LineOfSight(source, pawn.Position, map, true)
                || PawnShadow.Get(type, data) is not { } shadow)
                return false;

            var foot = pawn.DrawPos;
            foot.x += shadow.Foot.x;
            foot.z += shadow.Foot.y;
            var direction = new Vector3(foot.x - origin.x, 0f, foot.z - origin.z);
            if (direction.sqrMagnitude < 0.001f)
                return false;
            foot.y = AltitudeLayer.Shadows.AltitudeFor();
            Graphics.DrawMesh(shadow.Mesh, foot, Quaternion.LookRotation(direction), material, 0, null, 0, light);
            return true;
        }
    }
}
