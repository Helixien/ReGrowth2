using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    public sealed class ShadowExtensionPlants : DefModExtension
    {
        // Omitted flags preserve the plant's normal tree or ground-cover behavior.
        public bool? castRealisticShadow;
        public bool? isLowPlant;
        public List<TreeShadowAnchor> ShadowAnchor;
        public float? shadowHeight;
        public float? minimumGrowth;
        public bool contactShadow = true;
        public float contactShadowScale = 1f;

        internal static bool HasGrowthThresholds { get; private set; }
        private Dictionary<(string sprite, Vector2 size), Vector2> positions;
        private string resolvedPath;

        public override void ResolveReferences(Def parentDef)
        {
            if (parentDef is not ThingDef { plant: { } plant })
            {
                Log.Error($"Config error in {parentDef.defName}: ShadowExtensionPlants requires a plant.");
                return;
            }

            positions = null;
            if (minimumGrowth.HasValue && !(minimumGrowth >= 0f && minimumGrowth <= 1f))
            {
                Log.Error($"Config error in {parentDef.defName}: minimumGrowth must be between 0 and 1.");
                minimumGrowth = null;
            }
            if (shadowHeight.HasValue && (!float.IsFinite(shadowHeight.Value) || shadowHeight <= 0f))
            {
                Log.Error($"Config error in {parentDef.defName}: shadowHeight must be a positive, finite number.");
                shadowHeight = null;
            }
            if (!float.IsFinite(contactShadowScale) || contactShadowScale <= 0f)
            {
                Log.Error($"Config error in {parentDef.defName}: contactShadowScale must be a positive, finite number.");
                contactShadowScale = 1f;
            }
            if (minimumGrowth > 0f && (castRealisticShadow ?? plant.IsTree))
                HasGrowthThresholds = true;

            if (ShadowAnchor == null)
                return;
            foreach (var anchor in ShadowAnchor)
                if (anchor == null || !anchor.Valid)
                    Log.Error($"Config error in {parentDef.defName}: ShadowAnchor requires a position within the sprite and below its top edge.");
        }

        // Build only when a shadow is actually printed. One definition can have
        // different trunk positions for immature, polluted and leafless sprites.
        internal Vector2? AnchorFor(string path, Texture2D texture)
        {
            if (positions == null || resolvedPath != path)
            {
                resolvedPath = path;
                positions = new();
                foreach (var anchor in ShadowAnchor)
                {
                    if (anchor == null || !anchor.Valid || (anchor.texPath != null && anchor.texPath != path))
                        continue;
                    var size = anchor.size ?? Vector2.one;
                    positions[(anchor.sprite, anchor.size ?? Vector2.zero)] =
                        new Vector2(anchor.position.x / size.x, anchor.position.y / size.y);
                }
            }

            string name = texture.name;
            var dimensions = new Vector2(texture.width, texture.height);
            return positions.TryGetValue((name, dimensions), out var point)
                || positions.TryGetValue((name, Vector2.zero), out point)
                || positions.TryGetValue((null, dimensions), out point)
                || positions.TryGetValue((null, Vector2.zero), out point) ? point : null;
        }
    }
}
