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
        // Give fruit crops the tree shadow defaults without changing their harvest or gameplay rules.
        public bool treatAsTree;
        public List<TreeShadowAnchor> ShadowAnchor;
        public float? shadowHeight;
        public float? minimumGrowth;
        public bool contactShadow = true;
        public float contactShadowScale = 1f;

        // RealtimeOnly plants opt in by adding this extension. Enable this
        // flag only when the collection's first sprite is its opaque variant.
        public bool useFirstGraphicForShadow;

        internal static bool HasGrowthThresholds { get; private set; }
        internal static bool HasRealtimePlants { get; private set; }
        private Dictionary<(string sprite, Vector2 size), Vector2> positions;
        private string resolvedPath;

        public override void ResolveReferences(Def parentDef)
        {
            if (parentDef is not ThingDef { plant: not null } def)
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
            if (def.drawerType == DrawerType.RealtimeOnly)
                HasRealtimePlants = true;
            else if (minimumGrowth > 0f && ShadowEligibility.Casts(def, this, out _))
                HasGrowthThresholds = true;

            if (ShadowAnchor == null)
                return;
            var seen = new HashSet<(string path, string sprite, Vector2? size)>();
            foreach (var anchor in ShadowAnchor)
            {
                if (anchor == null || anchor.positions is { Count: 0 })
                {
                    Log.Error($"Config error in {parentDef.defName}: ShadowAnchor requires at least one position.");
                    continue;
                }
                foreach (var (sprite, point) in anchor.Entries)
                {
                    if (!anchor.Valid(point))
                        Log.Error($"Config error in {parentDef.defName}: ShadowAnchor requires a position within the sprite and below its top edge.");
                    else if (!seen.Add((anchor.texPath, sprite, anchor.size)))
                        Log.Error($"Config error in {parentDef.defName}: Duplicate ShadowAnchor for {sprite ?? "all sprites"} at {anchor.texPath ?? "any path"}.");
                }
            }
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
                    if (anchor == null || (anchor.texPath != null && anchor.texPath != path))
                        continue;
                    var size = anchor.size ?? Vector2.one;
                    foreach (var (sprite, point) in anchor.Entries)
                        if (anchor.Valid(point))
                            positions[(sprite, anchor.size ?? Vector2.zero)] = new Vector2(point.x / size.x, point.y / size.y);
                }
            }

            string name = texture.name;
            var dimensions = new Vector2(texture.width, texture.height);
            return positions.TryGetValue((name, dimensions), out var result)
                || positions.TryGetValue((name, Vector2.zero), out result)
                || positions.TryGetValue((null, dimensions), out result)
                || positions.TryGetValue((null, Vector2.zero), out result) ? result : null;
        }
    }
}
