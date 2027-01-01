using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    public sealed class ShadowExtensionBuildings : DefModExtension
    {
        public float? shadowHeight;
        public float shadowStrength = 1f;
        public string shadowMaskPath;
        public bool isGlassWall;

        internal ShadowSystem System => isGlassWall ? ShadowSystem.GlassWalls : ShadowSystem.Walls;

        internal float HeightFor(ThingDef def)
        {
            float height = shadowHeight ?? (def.staticSunShadowHeight > 0f
                ? def.staticSunShadowHeight : def.graphicData?.shadowData?.volume.y ?? 1f);
            return Mathf.Clamp01(height);
        }
    }
}
