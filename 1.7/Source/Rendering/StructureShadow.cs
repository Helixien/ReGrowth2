using RimWorld;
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

        public static bool TryGet(Thing thing, Graphic graphic, Rot4 facing, float extraRotation,
            out StructureShadow shadow)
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
                var linkedOutline = ShadowAtlas.ForLinked(thing, linked);
                shadow = new StructureShadow(linkedOutline, Quaternion.identity, Vector2.one, false, Vector3.zero, linked: true);
                return linkedOutline is not null;
            }

            if (thing.def.building?.isNaturalRock == true)
                return false;

            var outline = ShadowAtlas.ForMaterial(graphic.MatAt(facing, thing));
            if (outline is null)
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
