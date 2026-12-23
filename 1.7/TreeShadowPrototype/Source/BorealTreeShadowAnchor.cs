using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    internal static class BorealTreeShadowAnchor
    {
        public static Vector2? Get(ThingDef def, Material source)
        {
            // Match the artwork wherever the tree grows. A replacement with a
            // different path, size or sprite name keeps automatic detection.
            if (def.graphicData.texPath is not ("Things/Plant/RG_TreePine" or "Things/Plant/RG_BlueTreePine"
                or "Things/Plant/RG_LargeTreePine" or "Things/Plant/RG_OrangeTreePine" or "Things/Plant/RG_TreeGrayPine"
                or "Things/Plant/RG_TreeBirch" or "Things/Plant/RG_TreePoplar" or "Things/Plant/TreePine"
                or "Things/Plant/TreeGrayPine" or "Things/Plant/TreeBirch" or "Things/Plant/TreePoplar"))
                return null;

            if (source?.mainTexture is Texture2D texture && texture.width == texture.height
                && source.mainTextureOffset == Vector2.zero && source.mainTextureScale == Vector2.one)
            {
                var point = texture.width switch
                {
                    256 => ReGrowth(texture.name),
                    128 => Vanilla(texture.name),
                    _ => null
                };
                if (point.HasValue)
                    return point.Value / texture.width;
            }

            // An unreadable or unnamed variant must never go back to the old
            // box shadow's centre, which is a quarter of the way up a large pine.
            return TreeShadowAnchor.Get(source) ?? new Vector2(0.5f, 0f);
        }

        // Pixel coordinates from the lower left, just inside the solid trunk.
        // Leafless and recoloured variants with identical feet share a point.
        private static Vector2? ReGrowth(string name) => name switch
        {
            "TreePineA" or "OrangeTreePineA" => new(127.5f, 3.5f),
            "TreePineB" or "OrangeTreePineB" => new(129f, 2.5f),
            "TreePineC" or "OrangeTreePineC" => new(127.5f, 2.5f),
            "TreePine_Immature" or "OrangeTreePine_Immature" => new(129.5f, 6.5f),
            "TreePine_Polluted" => new(129.5f, 3.5f),

            "BlueTreePineA" => new(125.5f, 4.5f),
            "BlueTreePineB" => new(126f, 4.5f),
            "BlueTreePineC" or "BlueTreePine_Polluted" => new(127f, 4.5f),
            "BlueTreePine_Immature" => new(129.5f, 5.5f),

            "LargeTreePineA" => new(131.5f, 3.5f),
            "LargeTreePineB" => new(124.5f, 3.5f),
            "LargeTreePineC" => new(131f, 4.5f),
            "LargeTreePine_Immature" => new(129.5f, 5.5f),
            "LargeTreePine_Polluted" => new(131.5f, 4.5f),

            "TreeGrayPineA" => new(124.5f, 5.5f),
            "TreeGrayPineB" => new(132f, 7.5f),
            "TreeGrayPineC" => new(129.5f, 6.5f),

            "TreeBirchA" or "TreeBirch_LeaflessA" => new(128f, 8.5f),
            "TreeBirchB" or "TreeBirch_LeaflessB" => new(125.5f, 11.5f),
            "TreeBirchC" or "TreeBirch_LeaflessC" => new(123.5f, 12.5f),
            "TreeBirch_Immature" => new(130f, 7.5f),

            "TreePoplarA" => new(127f, 6.5f),
            "TreePoplarB" => new(121f, 7.5f),
            "TreePoplarC" => new(127f, 6.5f),
            "TreePoplar_LeaflessA" or "TreePoplar_LeaflessC" => new(128.5f, 5.5f),
            "TreePoplar_LeaflessB" => new(127f, 5.5f),
            "TreePoplar_Immature" => new(128f, 10.5f),
            _ => null
        };

        private static Vector2? Vanilla(string name) => name switch
        {
            "TreePineA" => new(63.5f, 6.5f),
            "TreePineImmature" => new(63.5f, 7.5f),
            "TreeGrayPineA" => new(63.5f, 7.5f),
            "TreeGrayPineB" => new(66f, 7.5f),
            "TreeGrayPineC" => new(65f, 8.5f),
            "TreeBirchA" or "TreeBirchA_Leafless" => new(61f, 5.5f),
            "TreeBirchImmature" or "TreeBirchLeaflessImmature" => new(63.5f, 10.5f),
            "TreePoplarA" => new(61.5f, 5.5f),
            "TreePoplar_LeaflessA" => new(60.5f, 4.5f),
            "TreePoplarImmature" or "TreePoplarLeaflessImmature" => new(63f, 7.5f),
            _ => null
        };
    }
}
