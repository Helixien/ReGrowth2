using HarmonyLib;
using System;
using System.Reflection;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    internal static class GravshipArmorShadow
    {
        private delegate bool CornerCheck<T>(IntVec3 position, Map map, TerrainGrid terrain, out T corner, out Color color);

        internal static readonly Action<Thing, SectionLayer> Print;

        static GravshipArmorShadow()
        {
            var type = AccessTools.TypeByName("VanillaGravshipExpanded2.SectionLayer_GravshipArmorHull");
            var corner = AccessTools.Inner(type, "CornerType");
            Print = (Action<Thing, SectionLayer>)AccessTools.DeclaredMethod(typeof(GravshipArmorShadow), nameof(CreatePrinter))
                .MakeGenericMethod(corner).Invoke(null, [type]);
        }

        private static Action<Thing, SectionLayer> CreatePrinter<T>(Type type) where T : struct, Enum
        {
            var check = AccessTools.DeclaredMethod(type, "ShouldDrawCornerPiece").CreateDelegate<CornerCheck<T>>();
            var material = AccessTools.DeclaredMethod(type, "GetMaterial").CreateDelegate<Func<T, CachedMaterial>>();
            var offset = AccessTools.DeclaredMethod(type, "GetOffset").CreateDelegate<Func<T, IntVec3>>();
            float scale = (float)AccessTools.DeclaredField(type, "HullCornerScale").GetValue(null);

            return (armor, layer) =>
            {
                PrintAt(armor, layer, armor.Position + IntVec3.West);
                PrintAt(armor, layer, armor.Position + IntVec3.East);
            };

            void PrintAt(Thing armor, SectionLayer layer, IntVec3 cell)
            {
                var map = armor.Map;
                if (!cell.InBounds(map) || cell.Fogged(map) || !check(cell, map, map.terrainGrid, out var corner, out _))
                {
                    return;
                }

                var center = (cell + offset(corner)).ToVector3() + new Vector3(scale / 2f, 0f, scale / 2f);
                ShadowAtlas.ForMaterial(material(corner)?.Material)?.PrintSprite(layer.GetSubMesh(MatBases.SunShadow), center,
                    Quaternion.identity, Vector2.one * scale, false, armor.def.staticSunShadowHeight, false);
            }
        }
    }
}
