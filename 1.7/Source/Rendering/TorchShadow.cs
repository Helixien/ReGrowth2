using RimWorld;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    internal static class TorchShadow
    {
        private static readonly MaterialPropertyBlock light = new();
        private static readonly int lightId = Shader.PropertyToID("_RGLight");

        internal static void Draw(Map map, List<Thing> sources, CellRect view)
        {
            var material = ShadowDefOf.RG_TorchShadow?.Material;
            if (material == null || !material.shader.isSupported)
                return;

            foreach (var source in sources)
            {
                if (source.TryGetComp<CompGlower>() is not { Glows: true } glower)
                    continue;

                var cell = source.Position;
                float radius = Mathf.Min(glower.GlowRadius, GenRadial.MaxRadialPatternRadius);
                if (!(radius > 0f) || !view.ExpandedBy(Mathf.CeilToInt(radius)).Contains(cell) || cell.Fogged(map))
                    continue;

                float strength = map.roofGrid.Roofed(cell) ? 1f : Mathf.Clamp01(1f - map.skyManager.CurSkyGlow);
                if (strength < 0.02f)
                    continue;

                var origin = cell.ToVector3Shifted();
                light.SetVector(lightId, new Vector4(origin.x, origin.z, 1f / radius, 0.42f * strength));
                DrawNearby(map, cell, origin, radius, material);
            }
        }

        private static void DrawNearby(Map map, IntVec3 source, Vector3 origin, float radius, Material material)
        {
            // The first cell is the torch itself. Only visit a multi-cell object at its root.
            int count = GenRadial.NumCellsInRadius(radius);
            for (int i = 1; i < count; i++)
            {
                var cell = source + GenRadial.RadialPattern[i];
                if (!cell.InBounds(map))
                    continue;

                var things = map.thingGrid.ThingsListAtFast(cell);
                if (things.Count == 0 || cell.Fogged(map))
                    continue;

                foreach (var thing in things)
                {
                    if (thing.Position != cell)
                        continue;

                    if (thing is Pawn pawn)
                    {
                        if (DrawPawn(pawn, map, source, origin, material))
                            ShadowProfiler.Drawing?.RecordDraw(ShadowSystem.Torches);
                        continue;
                    }

                    float height = Height(thing);
                    if (height <= 0f || !GenSight.LineOfSight(source, cell, map, true))
                        continue;

                    if (StructureShadow.TryGet(thing, thing.Graphic, thing.Rotation, 0f, out var shadow))
                    {
                        shadow.DrawLocal(thing.TrueCenter(), height, material, light);
                        ShadowProfiler.Drawing?.RecordDraw(ShadowSystem.Torches);
                    }
                }
            }
        }

        private static float Height(Thing thing)
        {
            var def = thing.def;
            if (thing is Building)
            {
                // Full light blockers already stop the game's glow. Projecting
                // them again would shade the room on the other side of a wall.
                if (def.blockLight || thing is Building_Door || def == ThingDefOf.TorchLamp)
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
