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

        internal static bool IsBarrierField(Building_Door door, Graphic part) =>
            door is Building_VacBarrier && part == door.Graphic
            && door.GetType().FullName == "VanillaGravshipExpanded.Building_VacBarrier_Recolorable";

        internal static bool CanDraw(Building_Door door)
        {
            var type = door.GetType();
            if (!knownRenderers.TryGetValue(type, out bool known))
            {
                var renderer = AccessTools.Method(type, "DrawAt", [typeof(Vector3), typeof(bool)]).DeclaringType;
                known = renderer == typeof(Building_Door) || renderer == typeof(Building_SupportedDoor)
                    || renderer == typeof(Building_MultiTileDoor) || renderer == typeof(Building_JammedDoor)
                    || renderer == typeof(Building_VacBarrier)
                    || renderer.FullName == "VanillaGravshipExpanded2.Building_MultiTileAirlock";
                knownRenderers.Add(type, known);
            }
            return known && (door is Building_VacBarrier
                || ShadowAtlas.ForMaterial(door.Graphic.MatAt(door.Rotation, door)) is not null);
        }
    }
}
