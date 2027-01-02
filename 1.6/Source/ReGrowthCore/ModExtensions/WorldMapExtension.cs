using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    public class WorldMapExtension : DefModExtension
    {
        internal const string DefaultMaterialPath = "World/MapGraphics/Default";

        public bool forested = false;
        public float forestSnowyBelow = -9999;
        public float forestSparseBelow = -9999;
        public float forestDenseAbove = 9999;

        public bool uniqueHills = false;
        public float smallHillSizeMultiplier = 1.5f;
        public float largeHillSizeMultiplier = 2f;
        public float mountainSizeMultiplier = 1.4f;
        public float impassableSizeMultiplier = 1.3f;
        public float snowpilesBelow = -9999;

        public float mountainsSemiSnowyBelow = -9999;
        public float mountainsSnowyBelow = -9999;
        public float mountainsVerySnowyBelow = -9999;
        public float mountainsFullySnowyBelow = -9999;

        public float impassableSemiSnowyBelow = -9999;
        public float impassableSnowyBelow = -9999;
        public float impassableVerySnowyBelow = -9999;
        public float impassableFullySnowyBelow = -9999;

        public string materialPath = DefaultMaterialPath;
        public int materialLayer = 3515;
        public float materialSizeMultiplier = 1;
        public float materialOffset = 1f;
        public bool materialRandomRotation = true;
        public Hilliness materialMinHilliness;
        public Hilliness materialMaxHilliness;

        internal void Validate(BiomeDef biome)
        {
            if (materialPath != DefaultMaterialPath)
                MaterialPool.MatFrom(materialPath, ShaderDatabase.WorldOverlayTransparentLit, materialLayer);
            if (materialLayer >= 3560)
                Log.Warning($"[BiomesKit] XML Config Error: {biome}: The materialLayer is set to 3560 or higher, making the material display on top of the selection indicator.");
        }
    }
}
