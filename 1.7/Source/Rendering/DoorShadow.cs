using HarmonyLib;
using RimWorld;
using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace ReGrowthCore
{
    internal static class DoorShadow
    {
        private static readonly Dictionary<Type, bool> knownRenderers = new();
        internal static bool MoversPatched;
        internal static bool StaticShadowsPatched;

        public static bool CanDraw(Building_Door door)
        {
            if (!MoversPatched || !StaticShadowsPatched)
                return false;

            // An overhaul which replaces DrawAt may bypass DrawMovers entirely.
            // In that case leave a static silhouette in the map layer.
            var type = door.GetType();
            if (!knownRenderers.TryGetValue(type, out bool known))
            {
                var renderer = AccessTools.Method(type, "DrawAt", [typeof(Vector3), typeof(bool)])?.DeclaringType;
                known = renderer == typeof(Building_Door) || renderer == typeof(Building_SupportedDoor)
                    || renderer == typeof(Building_MultiTileDoor) || renderer == typeof(Building_JammedDoor)
                    || renderer == typeof(Building_VacBarrier);
                knownRenderers.Add(type, known);
            }
            // The vacuum barrier has an invisible field in some orientations.
            // Its visible frame is drawn separately by Building_SupportedDoor.
            return known && (door is Building_VacBarrier
                || ShadowAtlas.ForMaterial(door.Graphic?.MatAt(door.Rotation, door)) != null);
        }

        public static bool Visible(Building_Door door)
        {
            return ShadowRenderer.SystemFor(door, ShadowSystem.Doors) != ShadowSystem.None && DebugViewSettings.drawShadows
                && door.Spawned && door.Map == Find.CurrentMap
                && door.Map.Biome?.disableShadows != true && !door.Position.Fogged(door.Map);
        }
    }
}
