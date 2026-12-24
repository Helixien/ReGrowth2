using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    internal static class GravshipArmorShadow
    {
        private delegate bool CornerCheck<T>(IntVec3 position, Map map, TerrainGrid terrain, out T corner, out Color color);
        private static readonly Func<Thing, SectionLayer, bool> printCorners = Bind();

        internal static bool Print(Thing armor, SectionLayer layer) => printCorners?.Invoke(armor, layer) == true;

        // Bind once, on the first armor tile. Chapter 2 owns both the corner rules
        // and the enum, so there is no assembly dependency or second map scan.
        private static Func<Thing, SectionLayer, bool> Bind()
        {
            const string name = "VanillaGravshipExpanded2.SectionLayer_GravshipArmorHull";
            var type = AccessTools.TypeByName(name);
            if (type == null)
                return null;

            try
            {
                var corner = type.GetNestedType("CornerType", BindingFlags.Public | BindingFlags.NonPublic);
                var bind = AccessTools.DeclaredMethod(typeof(GravshipArmorShadow), nameof(CreatePrinter));
                return (Func<Thing, SectionLayer, bool>)bind.MakeGenericMethod(corner).Invoke(null, [type]);
            }
            catch (Exception ex)
            {
                Log.Warning($"[ReGrowth] Could not bind gravship armor corners. Keeping wall shadows. {ex.GetBaseException().Message}");
                return null;
            }
        }

        private static Func<Thing, SectionLayer, bool> CreatePrinter<T>(Type type) where T : struct, Enum
        {
            var check = AccessTools.DeclaredMethod(type, "ShouldDrawCornerPiece").CreateDelegate<CornerCheck<T>>();
            var material = AccessTools.DeclaredMethod(type, "GetMaterial").CreateDelegate<Func<T, CachedMaterial>>();
            var offset = AccessTools.DeclaredMethod(type, "GetOffset").CreateDelegate<Func<T, IntVec3>>();
            float scale = (float)AccessTools.DeclaredField(type, "HullCornerScale").GetValue(null);
            var outlines = new Dictionary<T, ShadowOutline>();

            // Each corner has exactly one horizontal and one vertical neighbor.
            // The horizontal one prints it, even when they lie in different sections.
            return (armor, layer) => PrintAt(armor, layer, armor.Position + IntVec3.West)
                | PrintAt(armor, layer, armor.Position + IntVec3.East);

            bool PrintAt(Thing armor, SectionLayer layer, IntVec3 cell)
            {
                var map = armor.Map;
                if (!cell.InBounds(map) || cell.Fogged(map)
                    || !check(cell, map, map.terrainGrid, out var corner, out _))
                    return false;

                if (!outlines.TryGetValue(corner, out var outline))
                {
                    var path = material(corner).TexturePath;
                    var texture = ContentFinder<Texture2D>.Get(path, false);
                    if (texture == null)
                    {
                        var fallback = path.Replace("Things/Structures/Platform/Gravarmor/AngledGravshipArmorHull",
                            "Things/Building/Linked/GravshipHull/AngledGravshipHull");
                        texture = ContentFinder<Texture2D>.Get(fallback, false);
                    }
                    outline = texture == null ? null : ShadowAtlas.ForTexture(texture);
                    outlines.Add(corner, outline);
                }
                if (outline == null)
                    return false;

                var center = (cell + offset(corner)).ToVector3() + new Vector3(scale / 2f, 0f, scale / 2f);
                outline.PrintSprite(layer.GetSubMesh(MatBases.SunShadow), center, Quaternion.identity,
                    Vector2.one * scale, false, armor.def.staticSunShadowHeight, false);
                return true;
            }
        }
    }
}
