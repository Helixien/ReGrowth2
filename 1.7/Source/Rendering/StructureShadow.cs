using RimWorld;
using System;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    internal readonly struct StructureShadow
    {
        private readonly ShadowOutline outline;
        private readonly Quaternion rotation;
        private readonly Vector2 size;
        private readonly bool flip;
        private readonly bool linked;
        private readonly Vector3 offset;

        private StructureShadow(ShadowOutline outline, Quaternion rotation, Vector2 size, bool flip,
            Vector3 offset, bool linked = false)
        {
            this.outline = outline;
            this.rotation = rotation;
            this.size = size;
            this.flip = flip;
            this.offset = offset;
            this.linked = linked;
        }

        public static ShadowSystem SystemFor(ThingDef def)
        {
            if (def.category != ThingCategory.Building || def.building?.isNaturalRock == true)
                return ShadowSystem.None;

            var data = def.graphicData;
            if (def.IsWall || (data != null && data.Linked
                && ((data.linkFlags & (LinkFlags.Wall | LinkFlags.BurrowWall)) != 0
                    || def.defName?.EndsWith("Wall", StringComparison.OrdinalIgnoreCase) == true)))
                return ShadowSystem.Walls;

            if (!ShadowRenderer.Enabled(ShadowSystem.AncientStructures))
                return ShadowSystem.None;

            // Include prefixed mod definitions, wreck variants and the Biotech exostrider.
            static bool Contains(string value, string token) =>
                value?.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;

            if (Contains(def.defName, "Exostrider"))
                return ShadowSystem.Exostriders;
            return Contains(def.defName, "Ancient")
                || Contains(def.defName, "Wreck") || Contains(data?.texPath, "/Ruins/")
                || Contains(data?.texPath, "/Ancient/") ? ShadowSystem.Ancients : ShadowSystem.None;
        }

        public static bool TryGet(Thing thing, Graphic graphic, Rot4 facing, float extraRotation,
            out StructureShadow shadow)
        {
            shadow = default;
            if (graphic is Graphic_RandomRotated rotated)
            {
                // Graphic.Print passes zero to its shadow after applying the
                // seeded ground rotation to the sprite. Restore that angle.
                float angle = thing.def.graphicData?.onGroundRandomRotateAngle ?? 0f;
                if (angle > 0f && extraRotation == 0f)
                    extraRotation = -angle + (thing.thingIDNumber * 542) % (2f * angle);
                graphic = rotated.SubGraphic;
            }
            if (graphic is Graphic_Random random)
                graphic = random.SubGraphicFor(thing);
            if (graphic is Graphic_Appearances appearances)
                graphic = appearances.SubGraphicFor(thing);
            if (graphic == null)
                return false;

            if (graphic is Graphic_Linked linked)
            {
                var linkedOutline = ShadowAtlas.ForLinked(thing, linked);
                if (linkedOutline == null)
                    return false;
                shadow = new StructureShadow(linkedOutline, Quaternion.identity, Vector2.one, false, Vector3.zero, linked: true);
                return true;
            }

            // Natural rocks without a linked wall atlas keep their cell shadow.
            if (thing.def.building?.isNaturalRock == true)
                return false;

            // Directional artwork switches width and depth
            // when facing sideways, while a single sprite rotates as a whole.
            var outline = ShadowAtlas.ForMaterial(graphic.MatAt(facing, thing));
            var size = graphic.drawSize;
            if (outline == null || size.x <= 0f || size.y <= 0f)
                return false;

            bool flip = false;
            if (!graphic.ShouldDrawRotated && facing.IsHorizontal)
            {
                size = size.Rotated();
                flip = facing == Rot4.West ? graphic.WestFlipped : graphic.EastFlipped;
                if (flip)
                    extraRotation += graphic.data?.flipExtraRotation ?? 0f;
            }

            var rotation = graphic.QuatFromRot(facing);
            if (extraRotation != 0f)
                rotation *= Quaternion.AngleAxis(extraRotation, Vector3.up);
            shadow = new StructureShadow(outline, rotation, size, flip, graphic.DrawOffset(facing));
            return true;
        }

        public void Print(LayerSubMesh mesh, Thing thing, float height, bool fade)
        {
            if (linked && !fade)
                outline.Print(mesh, thing.Position, height);
            else
                outline.PrintSprite(mesh, thing.TrueCenter() + offset, rotation, size, flip, height, fade);
        }

        private Matrix4x4 Transform(Vector3 position)
        {
            position.y = AltitudeLayer.Shadows.AltitudeFor();
            return Matrix4x4.TRS(position, rotation, new Vector3(size.x, 1f, size.y));
        }

        public void DrawLocal(Vector3 center, float height, Material material, MaterialPropertyBlock light)
        {
            Graphics.DrawMesh(outline.GetMesh(height, true, flip), Transform(center + offset),
                material, 0, null, 0, light);
        }

        public void Draw(Vector3 position, float height, bool fade, bool addOffset)
        {
            var transform = Transform(addOffset ? position + offset : position);
            Graphics.DrawMesh(outline.GetMesh(height, fade, flip), transform,
                fade ? MatBases.SunShadowFade : MatBases.SunShadow, 0);
        }
    }
}
