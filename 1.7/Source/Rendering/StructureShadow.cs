using RimWorld;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    internal readonly struct StructureShadow
    {
        private readonly ShadowOutline outline;
        private readonly BuildingShadowMask.Part[] mask;
        private readonly Quaternion rotation;
        private readonly Vector2 size;
        private readonly bool flip;
        private readonly bool linked;
        private readonly Vector3 offset;

        private StructureShadow(ShadowOutline outline, Quaternion rotation, Vector2 size, bool flip,
            Vector3 offset, bool linked = false, BuildingShadowMask.Part[] mask = null)
        {
            this.outline = outline;
            this.mask = mask;
            this.rotation = rotation;
            this.size = size;
            this.flip = flip;
            this.offset = offset;
            this.linked = linked;
        }

        public static bool TryGet(Thing thing, Graphic graphic, Rot4 facing, float extraRotation,
            out StructureShadow shadow, string shadowMaskPath = null, bool allowRectangle = false)
        {
            shadow = default;
            if (graphic is Graphic_RandomRotated rotated)
            {
                var angle = thing.def.graphicData.onGroundRandomRotateAngle;
                if (angle > 0f && extraRotation == 0f)
                    extraRotation = -angle + (thing.thingIDNumber * 542) % (2f * angle);
                graphic = rotated.SubGraphic;
            }
            if (graphic is Graphic_Random random)
                graphic = random.SubGraphicFor(thing);
            if (graphic is Graphic_Appearances appearances)
                graphic = appearances.SubGraphicFor(thing);

            if (graphic is Graphic_Linked linked)
            {
                var material = linked.MatSingleFor(thing);
                var parts = BuildingShadowMask.ForMaterial(shadowMaskPath, material);
                var shape = parts == null ? ShadowAtlas.ForMaterial(material, thing, linked) : null;
                if (parts == null && !allowRectangle && (shape == null || shape == ShadowOutline.Rectangle))
                    return false;
                shadow = new StructureShadow(shape ?? ShadowOutline.Rectangle, Quaternion.identity, Vector2.one,
                    false, Vector3.zero, linked: true, mask: parts);
                return true;
            }

            if (thing.def.building?.isNaturalRock == true)
                return false;

            var source = graphic.MatAt(facing, thing);
            var mask = BuildingShadowMask.ForMaterial(shadowMaskPath, source);
            var outline = mask == null ? ShadowAtlas.ForMaterial(source) : null;
            if (outline == null && mask == null && !allowRectangle)
                return false;

            var size = graphic.drawSize;
            bool flip = false;
            if (!graphic.ShouldDrawRotated && facing.IsHorizontal)
            {
                size = size.Rotated();
                flip = facing == Rot4.West ? graphic.WestFlipped : graphic.EastFlipped;
                if (flip)
                    extraRotation += graphic.data?.flipExtraRotation ?? 0f;
            }

            var rotation = graphic.QuatFromRot(facing) * Quaternion.AngleAxis(extraRotation, Vector3.up);
            shadow = new StructureShadow(outline ?? ShadowOutline.Rectangle, rotation, size, flip,
                graphic.DrawOffset(facing), mask: mask);
            return true;
        }

        public void Print(SectionLayer layer, Thing thing, float height, bool fade, float strength = 1f)
        {
            if (mask != null)
            {
                // Solid parts use the earlier SunShadow pass. Its stencil keeps later glass from stacking.
                foreach (var part in mask)
                    PrintPart(layer, thing, part.Outline, height * part.EndHeight, false, part.Strength, part.StartHeight);
                return;
            }
            if (strength > 0f)
                PrintPart(layer, thing, outline, height, fade, strength, 0f);
        }

        private void PrintPart(SectionLayer layer, Thing thing, ShadowOutline shape, float height, bool fade,
            float strength, float startHeight)
        {
            var mesh = layer.GetSubMesh(fade || strength < 1f ? MatBases.SunShadowFade : MatBases.SunShadow);
            if (linked && !fade)
                shape.Print(mesh, thing.Position, height, strength, startHeight);
            else
                shape.PrintSprite(mesh, thing.TrueCenter() + offset, rotation, size, flip, height, fade, strength, startHeight);
        }

        public void DrawPart(Vector3 position, float height) => Draw(position + offset, height, false);

        public void Draw(Vector3 position, float height, bool fade)
        {
            position.y = AltitudeLayer.Shadows.AltitudeFor();
            var transform = Matrix4x4.TRS(position, rotation, new Vector3(size.x, 1f, size.y));
            Graphics.DrawMesh(outline.GetMesh(height, fade, flip), transform,
                fade ? MatBases.SunShadowFade : MatBases.SunShadow, 0);
        }
    }
}
