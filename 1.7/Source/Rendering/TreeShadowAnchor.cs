using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace ReGrowthCore
{
    internal static class TreeShadowAnchor
    {
        // Same cutoff as CutoutPlant. Keep only the result for each source region.
        private const float AlphaCutoff = 0.35f;
        private static readonly ConditionalWeakTable<Texture2D, Dictionary<Rect, Vector2?>> anchors = new();

        private static readonly Dictionary<string, Dictionary<(string sprite, int width, int height), Vector2>>
            positions = new(StringComparer.Ordinal);

        static TreeShadowAnchor()
        {
            RegisterBuiltInTrees();
            RegisterOptionalModTrees();
        }

        // Match the definition's path AND the actual variant chosen by Plant.Print.
        // Mirroring and atlas packing are applied later by TreeShadow.
        internal static Vector2? Resolve(string path, Material source, out bool crop)
        {
            if (path != null && positions.TryGetValue(path, out var variants))
            {
                crop = true;
                if (source?.mainTexture is Texture2D texture &&
                    source.mainTextureOffset == Vector2.zero && source.mainTextureScale == Vector2.one &&
                    variants.TryGetValue((texture.name, texture.width, texture.height), out var point))
                    return point;

                // If a retexture has changed the art, use its own foot. An
                // unreadable sprite should still start at ground level.
                return Detect(source) ?? new Vector2(0.5f, 0f);
            }

            crop = false;
            return Detect(source);
        }

        private static Vector2? Detect(Material source)
        {
            if (source?.mainTexture is not Texture2D texture)
                return null;

            var region = new Rect(source.mainTextureOffset, source.mainTextureScale);
            var cache = anchors.GetOrCreateValue(texture);
            if (!cache.TryGetValue(region, out var anchor))
            {
                anchor = FindAnchor(texture, region);
                cache.Add(region, anchor);
            }
            return anchor;
        }

        private static Vector2? FindAnchor(Texture2D texture, Rect region)
        {
            var pixels = ShadowPixels.ReadTrunk(texture, region, out int width, out int height);
            if (pixels == null)
                return null;

            // A rounded trunk can start with one off-centre pixel. Find the widest
            // continuous span near its foot, ignoring isolated flecks below it.
            int band = Math.Max(2, height / 64);
            int rows = height / 2;
            int first = -1;
            int bestWidth = 0;
            float center = 0f;
            int baseRow = 0;
            for (int row = 0; row + 1 < rows && (first < 0 || row < first + band); row++)
            {
                int run = 0;
                for (int col = 0; col < width; col++)
                {
                    int i = row * width + col;
                    if (pixels[i].a < AlphaCutoff || pixels[i + width].a < AlphaCutoff)
                    {
                        run = 0;
                        continue;
                    }

                    if (first < 0)
                        first = row;
                    if (++run <= bestWidth)
                        continue;

                    bestWidth = run;
                    center = col + 1 - run * 0.5f;
                    baseRow = row;
                }
            }

            if (first < 0)
                return null;

            // Follow the centre of that span back down to the last visible texel.
            while (baseRow > first && pixels[(baseRow - 1) * width + (int)center].a >= AlphaCutoff)
                baseRow--;
            return new Vector2(center / width, (baseRow + 0.5f) / height);
        }

        // Coordinates are pixels from the bottom left, just inside the trunk.
        // Keep the original sprite dimensions so differently sized retextures
        // fall back to detection. Entries never require a mod or DLC to load.
        private static void Add(string path, int width, int height, params (string sprite, float x, float y)[] points)
        {
            if (!positions.TryGetValue(path, out var variants))
                positions.Add(path, variants = new());
            foreach (var (sprite, x, y) in points)
                variants[(sprite, width, height)] = new Vector2(x / width, y / height);
        }

        private static void RegisterOptionalModTrees()
        {
            // Group entries by package ID. A matching path, sprite name and size
            // overrides the built-in anchor only while that mod is active.
            // Use graphicData.texPath for every stage, including polluted
            // sprites. Snow overlays inherit the selected sprite's anchor.
            //
            // if (Verse.ModsConfig.IsActive("author.exampletrees"))
            //     Add("Things/Plant/ExampleCedar", 256, 256,
            //         ("ExampleCedarA", 125.5f, 4.5f), ("ExampleCedar_Immature", 128f, 6.5f),
            //         ("ExampleCedar_Polluted", 122.5f, 7.5f));
        }

        private static void RegisterBuiltInTrees()
        {
            // ReGrowth trees and retextures, including shared growth stages.
            Add("Things/Plant/RG_BlueTreePine", 256, 256,
                ("BlueTreePineA", 125.5f, 4.5f), ("BlueTreePineB", 126f, 4.5f), ("BlueTreePineC", 127f, 4.5f),
                ("BlueTreePine_Immature", 129.5f, 5.5f), ("BlueTreePine_Polluted", 127f, 4.5f));
            Add("Things/Plant/RG_BonsaiTree", 128, 128,
                ("BonsaiTreeA", 64.5f, 33.5f), ("BonsaiTreeB", 67f, 38.5f), ("BonsaiTreeC", 65.5f, 40.5f));
            Add("Things/Plant/RG_Fibercorn", 128, 128,
                ("FibercornA", 66.5f, 5.5f), ("FibercornB", 65f, 8.5f), ("FibercornC", 67f, 11.5f));
            Add("Things/Plant/RG_GauranlenTree", 256, 256,
                ("GauranlenTreeA", 136f, 4.5f), ("GauranlenTreeB", 125f, 5.5f),
                ("GauranlenTree_Immature", 123f, 11.5f));
            Add("Things/Plant/RG_GauranlenTree", 128, 128,
                ("TreeGauranlenmmature", 63.5f, 5.5f));
            Add("Things/Plant/RG_LargeTreePine", 256, 256,
                ("LargeTreePineA", 131.5f, 3.5f), ("LargeTreePineB", 124.5f, 3.5f), ("LargeTreePineC", 131f, 4.5f),
                ("LargeTreePine_Immature", 129.5f, 5.5f), ("LargeTreePine_Polluted", 131.5f, 4.5f));
            Add("Things/Plant/RG_OrangeTreePine", 256, 256,
                ("OrangeTreePineA", 127.5f, 3.5f), ("OrangeTreePineB", 129f, 2.5f), ("OrangeTreePineC", 127.5f, 2.5f),
                ("OrangeTreePine_Immature", 129.5f, 6.5f), ("TreePine_Polluted", 129.5f, 3.5f));
            Add("Things/Plant/RG_PoluxTree", 256, 256,
                ("PoluxTreeA", 125.5f, 37.5f), ("PoluxTreeB", 126.5f, 31.5f), ("PoluxTreeC", 131f, 35.5f));
            Add("Things/Plant/RG_PoluxTree", 128, 128,
                ("TreePoluxImmature", 67f, 20.5f));
            Add("Things/Plant/RG_RatPalm", 256, 256,
                ("RatPalmA", 121.5f, 23.5f), ("RatPalmB", 135f, 23.5f), ("RatPalmC", 135.5f, 25.5f));
            Add("Things/Plant/RG_SaguaroCactus", 256, 256,
                ("SaguaroCactusA", 123.5f, 7.5f), ("SaguaroCactusB", 127f, 7.5f), ("SaguaroCactusC", 124.5f, 7.5f),
                ("SaguaroCactusD", 124.5f, 8.5f), ("SaguaroCactus_LeaflessA", 123.5f, 7.5f),
                ("SaguaroCactus_LeaflessB", 127f, 7.5f), ("SaguaroCactus_LeaflessC", 124.5f, 7.5f),
                ("SaguaroCactus_LeaflessD", 124.5f, 8.5f));
            Add("Things/Plant/RG_Timbershroom", 256, 256,
                ("TimbershroomA", 129.5f, 2.5f), ("TimbershroomB", 123f, 4.5f), ("TimbershroomC", 129.5f, 2.5f),
                ("Timbershroom_Immature", 125f, 6.5f), ("Timbershroom_PollutedA", 126.5f, 4.5f),
                ("Timbershroom_PollutedB", 127f, 4.5f));
            Add("Things/Plant/RG_TreeAnima", 256, 256,
                ("TreeAnimaA", 121.5f, 9.5f), ("TreeAnimaB", 125.5f, 3.5f), ("TreeAnimaC", 93.5f, 6.5f),
                ("TreeAnimaD", 127.5f, 13.5f), ("TreeAnimaE", 117f, 8.5f), ("TreeAnima_Immature", 128.5f, 11.5f));
            Add("Things/Plant/RG_TreeAnima", 128, 128,
                ("TreeAnimaImmature", 60.5f, 6.5f));
            Add("Things/Plant/RG_TreeBamboo", 256, 256,
                ("TreeBambooA", 125f, 4.5f), ("TreeBambooB", 124f, 3.5f), ("TreeBamboo_Immature", 126.5f, 17.5f),
                ("TreeBamboo_Leafless", 132.5f, 3.5f));
            Add("Things/Plant/RG_TreeBirch", 256, 256,
                ("TreeBirchA", 128f, 8.5f), ("TreeBirchB", 125.5f, 11.5f), ("TreeBirchC", 123.5f, 12.5f),
                ("TreeBirch_Immature", 130f, 7.5f), ("TreeBirch_LeaflessA", 128f, 8.5f),
                ("TreeBirch_LeaflessB", 125.5f, 11.5f), ("TreeBirch_LeaflessC", 123.5f, 12.5f));
            Add("Things/Plant/RG_TreeBirch", 128, 128,
                ("TreeBirchImmature", 63.5f, 10.5f), ("TreeBirchLeaflessImmature", 63.5f, 10.5f));
            Add("Things/Plant/RG_TreeCecropia", 256, 256,
                ("TreeCecropiaA", 128f, 10.5f), ("TreeCecropiaB", 128.5f, 10.5f),
                ("TreeCecropia_Immature", 125f, 11.5f), ("TreeCecropia_Leafless", 130f, 10.5f),
                ("TreeCecropia_Polluted", 130f, 10.5f));
            Add("Things/Plant/RG_TreeCecropia", 128, 128,
                ("TreeCecropiaImmature", 61.5f, 6.5f), ("TreeCecropiaLeaflessImmature", 61.5f, 6.5f));
            Add("Things/Plant/RG_TreeCornish", 256, 256,
                ("TreeCornishA", 128f, 4.5f), ("TreeCornishB", 131.5f, 4.5f), ("TreeCornish_Immature", 122.5f, 5.5f));
            Add("Things/Plant/RG_TreeCypress", 256, 256,
                ("TreeCypressA", 143.5f, 3.5f), ("TreeCypressB", 118f, 3.5f), ("TreeCypress_Immature", 119.5f, 18.5f),
                ("TreeCypress_LeaflessA", 144f, 3.5f), ("TreeCypress_LeaflessB", 118f, 3.5f),
                ("TreeCypress_Polluted", 143.5f, 3.5f));
            Add("Things/Plant/RG_TreeCypress", 128, 128,
                ("TreeCypressImmature", 61.5f, 4.5f), ("TreeCypressLeaflessImmature", 61.5f, 4.5f));
            Add("Things/Plant/RG_TreeDrago", 256, 256,
                ("TreeDragoA", 121.5f, 12.5f), ("TreeDragoB", 120f, 12.5f), ("TreeDrago_Immature", 126f, 22.5f));
            Add("Things/Plant/RG_TreeDrago", 128, 128,
                ("TreeDragoImmature", 64.5f, 11.5f));
            Add("Things/Plant/RG_TreeGrayPine", 256, 256,
                ("TreeGrayPineA", 124.5f, 5.5f), ("TreeGrayPineB", 132f, 7.5f), ("TreeGrayPineC", 129.5f, 6.5f));
            Add("Things/Plant/RG_TreeMaple", 256, 256,
                ("TreeMapleA", 128f, 6.5f), ("TreeMapleB", 128.5f, 6.5f), ("TreeMaple_Immature", 124.5f, 8.5f),
                ("TreeMaple_Leafless", 128f, 6.5f));
            Add("Things/Plant/RG_TreeMaple", 128, 128,
                ("TreeMapleImmature", 63f, 7.5f), ("TreeMapleLeaflessImmature", 63f, 7.5f));
            Add("Things/Plant/RG_TreeOak", 256, 256,
                ("TreeOakA", 134f, 3.5f), ("TreeOakB", 129f, 4.5f), ("TreeOakC", 124f, 3.5f),
                ("TreeOakD", 123f, 4.5f), ("TreeOak_Immature", 126f, 12.5f), ("TreeOak_LeaflessA", 134.5f, 3.5f),
                ("TreeOak_LeaflessB", 129f, 4.5f), ("TreeOak_LeaflessC", 124f, 3.5f),
                ("TreeOak_LeaflessD", 123f, 4.5f));
            Add("Things/Plant/RG_TreeOak", 128, 128,
                ("TreeOakImmature", 63.5f, 4.5f), ("TreeOakLeaflessImmature", 63.5f, 4.5f));
            Add("Things/Plant/RG_TreePalm", 256, 256,
                ("TreePalmA", 117f, 5.5f), ("TreePalmB", 126.5f, 7.5f), ("TreePalmC", 135.5f, 10.5f),
                ("TreePalm_Immature", 126f, 15.5f));
            Add("Things/Plant/RG_TreePalm", 128, 128,
                ("TreePalmImmature", 63f, 6.5f));
            Add("Things/Plant/RG_TreePine", 256, 256,
                ("TreePineA", 127.5f, 3.5f), ("TreePineB", 129f, 2.5f), ("TreePineC", 127.5f, 2.5f),
                ("TreePine_Immature", 129.5f, 6.5f), ("TreePine_Polluted", 129.5f, 3.5f));
            Add("Things/Plant/RG_TreePine", 128, 128,
                ("TreePineA", 63.5f, 6.5f), ("TreePineImmature", 63.5f, 7.5f));
            Add("Things/Plant/RG_TreePoplar", 256, 256,
                ("TreePoplarA", 127f, 6.5f), ("TreePoplarB", 121f, 7.5f), ("TreePoplarC", 127f, 6.5f),
                ("TreePoplar_Immature", 128f, 10.5f), ("TreePoplar_LeaflessA", 128.5f, 5.5f),
                ("TreePoplar_LeaflessB", 127f, 5.5f), ("TreePoplar_LeaflessC", 128.5f, 5.5f));
            Add("Things/Plant/RG_TreePoplar", 128, 128,
                ("TreePoplarImmature", 63f, 7.5f), ("TreePoplarLeaflessImmature", 63f, 7.5f));
            Add("Things/Plant/RG_TreeRedAspen", 256, 256,
                ("TreeRedAspenA", 126.5f, 8.5f), ("TreeRedAspenB", 125f, 11.5f), ("TreeRedAspenC", 124f, 12.5f),
                ("TreeBirch_LeaflessA", 128f, 8.5f), ("TreeBirch_LeaflessB", 125.5f, 11.5f),
                ("TreeBirch_LeaflessC", 123.5f, 12.5f), ("TreeRedAspen_Immature", 129.5f, 8.5f),
                ("TreeYellowAspen_Immature", 129.5f, 8.5f));
            Add("Things/Plant/RG_TreeTallPalm", 256, 256,
                ("TreeTallPalmA", 143f, 7.5f), ("TreeTallPalmB", 113.5f, 7.5f), ("TreePalm_Immature", 126f, 15.5f));
            Add("Things/Plant/RG_TreeTeak", 256, 256,
                ("TreeTeakA", 124f, 7.5f), ("TreeTeakB", 131f, 6.5f), ("TreeTeakC", 126.5f, 6.5f),
                ("TreeTeak_Immature", 125.5f, 6.5f), ("TreeTeak_LeaflessA", 124f, 9.5f),
                ("TreeTeak_LeaflessB", 131.5f, 8.5f), ("TreeTeak_LeaflessC", 126f, 9.5f));
            Add("Things/Plant/RG_TreeTeak", 128, 128,
                ("TreeTeakImmature", 62.5f, 9.5f));
            Add("Things/Plant/RG_TreeWillow", 256, 256,
                ("TreeWillowA", 142.5f, 7.5f), ("TreeWillowB", 143f, 7.5f), ("TreeWillow_Immature", 122f, 9.5f),
                ("TreeWillow_Leafless", 142.5f, 7.5f), ("TreeWillow_Polluted", 142.5f, 7.5f));
            Add("Things/Plant/RG_TreeWillow", 128, 128,
                ("TreeWillowImmature", 62.5f, 5.5f), ("TreeWillowLeaflessImmature", 62.5f, 5.5f));
            Add("Things/Plant/RG_TreeYellowAspen", 256, 256,
                ("TreeYellowAspenA", 126.5f, 8.5f), ("TreeYellowAspenB", 125f, 11.5f),
                ("TreeYellowAspenC", 124f, 12.5f), ("TreeBirch_LeaflessA", 128f, 8.5f),
                ("TreeBirch_LeaflessB", 125.5f, 11.5f), ("TreeBirch_LeaflessC", 123.5f, 12.5f),
                ("TreeRedAspen_Immature", 129.5f, 8.5f), ("TreeYellowAspen_Immature", 129.5f, 8.5f));
            Add("Things/Plant/RG_TundraTreePine", 256, 256,
                ("TundraTreePineA", 125f, 8.5f), ("TundraTreePineB", 128.5f, 8.5f),
                ("TundraTreePine_Immature", 129f, 6.5f), ("TundraTreePine_Polluted", 125f, 8.5f));
            Add("Things/Plant/RG_WhiteWillow", 256, 256,
                ("WhiteWillowA", 142.5f, 7.5f), ("WhiteWillowB", 143f, 7.5f), ("TreeWillow_Leafless", 142.5f, 7.5f),
                ("TreeWillow_Polluted", 142.5f, 7.5f), ("WhiteWillow_Immature", 122f, 9.5f));
            Add("Things/Plant/RG_Witchwood", 256, 256,
                ("WitchwoodA", 126f, 9.5f), ("WitchwoodB", 111f, 8.5f), ("WitchwoodC", 127f, 9.5f));
            Add("Things/Plant/SplitPine", 256, 256,
                ("SplitPineA", 128f, 7.5f), ("SplitPineB", 128.5f, 7.5f));
            Add("Things/Plant/Toxipine", 256, 256,
                ("ToxipineA", 130f, 8.5f), ("ToxipineB", 129.5f, 7.5f));
            Add("Things/Plant/TreeToxiTeak", 256, 256,
                ("ToxiTeakA", 134f, 18.5f), ("ToxiTeakB", 117.5f, 23.5f), ("ToxiTeakC", 117.5f, 23.5f),
                ("ToxiTeakD", 125f, 7.5f), ("ToxiTeak_LeaflessA", 134f, 18.5f), ("ToxiTeak_LeaflessB", 117.5f, 23.5f),
                ("ToxiTeak_LeaflessC", 117.5f, 23.5f), ("ToxiTeak_LeaflessD", 125f, 7.5f));

            // Vanilla and DLC trees without replacement art, including stumps.
            Add("Things/Plant/BurnedTree", 128, 128,
                ("BurnedTreeA", 63.5f, 5.5f), ("BurnedTreeB", 61f, 5.5f));
            Add("Things/Plant/Stumps/Chopped", 128, 128,
                ("StumpChoppedA", 62f, 7.5f), ("StumpChoppedB", 67f, 10.5f));
            Add("Things/Plant/Stumps/Smashed", 128, 128,
                ("StumpSmashedA", 63.5f, 6.5f), ("StumpSmashedB", 67f, 7.5f));
            Add("Things/Plant/TreeCocoa", 128, 128,
                ("TreeCocoaA", 62.5f, 3.5f), ("TreeCocoaImmature", 62.5f, 6.5f));
            Add("Things/Plant/Stumps/AnimaChopped", 128, 128,
                ("StumpChoppedAnimaA", 66.5f, 12.5f), ("StumpChoppedAnimaB", 63f, 10.5f));
            Add("Things/Plant/Stumps/AnimaSmashed", 128, 128,
                ("StumpSmashedAnimaA", 63.5f, 9.5f), ("StumpSmashedAnimaB", 63.5f, 9.5f));
            Add("Things/Plant/Stumps/StumpChoppedGauranlen", 128, 128,
                ("StumpChoppedGauranlen", 66f, 12.5f));
            Add("Things/Plant/Stumps/StumpSmashedGauranlen", 128, 128,
                ("StumpSmashedGauranlen", 65.5f, 7.5f));
            Add("Things/Plant/PebbleCactus", 64, 64,
                ("PebbleCactusA", 28f, 2.5f), ("PebbleCactusB", 36.5f, 2.5f), ("PebbleCactusC", 29f, 2.5f));
            Add("Things/Plant/Stumps/PollutedChopped", 128, 128,
                ("StumpChoppedPollutedA", 57.5f, 14.5f), ("StumpChoppedPollutedB", 60.5f, 17.5f),
                ("StumpChoppedPollutedC", 65f, 19.5f));
            Add("Things/Plant/Stumps/PollutedSmashed", 128, 128,
                ("StumpSmashedPollutedA", 57.5f, 14.5f), ("StumpSmashedPollutedB", 60.5f, 17.5f),
                ("StumpSmashedPollutedC", 65.5f, 20.5f));
            Add("Things/Plant/Stumps/TreePolux/Chopped", 128, 128,
                ("StumpChoppedPoluxA", 63f, 14.5f), ("StumpChoppedPoluxB", 71.5f, 13.5f));
            Add("Things/Plant/Stumps/TreePolux/Smashed", 128, 128,
                ("StumpSmashedPoluxA", 62.5f, 11.5f), ("StumpSmashedPoluxB", 69.5f, 11.5f));
            Add("Things/Plant/Stumps/StumpChopped_HarbingerTree", 128, 128,
                ("StumpChopped_HarbingerTree", 61.5f, 9.5f));
            Add("Things/Plant/Stumps/StumpSmashed_HarbingerTree", 128, 128,
                ("StumpSmashed_HarbingerTree", 61.5f, 9.5f));
            Add("Things/Plant/TreeHarbinger", 128, 128,
                ("HarbingerTree_1", 61.5f, 9.5f), ("HarbingerTree_2", 61.5f, 9.5f), ("HarbingerTree_3", 61.5f, 9.5f),
                ("HarbingerTree_4", 61.5f, 9.5f));
            Add("Things/Plant/TreeArchean/ArcheanTree", 128, 128,
                ("ArcheanTree", 61.5f, 6.5f), ("ArcheanTree_Leafless", 61.5f, 6.5f));
            Add("Things/Plant/TreeArchean/StumpChoppedArcheanTree", 128, 128,
                ("StumpChoppedArcheanTree", 61.5f, 6.5f));
            Add("Things/Plant/TreeArchean/StumpSmashedArcheanTree", 128, 128,
                ("StumpSmashedArcheanTree", 61.5f, 6.5f));
            Add("Things/Plant/TreeSnagroot", 128, 128,
                ("SnagrootA", 64.5f, 14.5f), ("SnagrootB", 66.5f, 13.5f), ("SnagrootC", 64f, 15.5f),
                ("SnagrootD", 63f, 15.5f), ("TreeSnagroot_Immature", 61.5f, 15.5f));

            // Preserve the original boreal sprites when their vanilla paths are used.
            Add("Things/Plant/TreeBirch", 128, 128,
                ("TreeBirchA", 61f, 5.5f), ("TreeBirchImmature", 63.5f, 10.5f),
                ("TreeBirchLeaflessImmature", 63.5f, 10.5f), ("TreeBirchA_Leafless", 61f, 5.5f));
            Add("Things/Plant/TreePine", 128, 128,
                ("TreePineA", 63.5f, 6.5f), ("TreePineImmature", 63.5f, 7.5f));
            Add("Things/Plant/TreePoplar", 128, 128,
                ("TreePoplarA", 61.5f, 5.5f), ("TreePoplarImmature", 63f, 7.5f),
                ("TreePoplarLeaflessImmature", 63f, 7.5f), ("TreePoplar_LeaflessA", 60.5f, 4.5f));
            Add("Things/Plant/TreeGrayPine", 128, 128,
                ("TreeGrayPineA", 63.5f, 7.5f), ("TreeGrayPineB", 66f, 7.5f), ("TreeGrayPineC", 65f, 8.5f));
        }
    }
}
