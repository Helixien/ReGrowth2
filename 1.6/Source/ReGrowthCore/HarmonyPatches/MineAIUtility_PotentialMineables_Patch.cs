using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace ReGrowthCore
{
    [HarmonyPatch(typeof(MineAIUtility), nameof(MineAIUtility.PotentialMineables))]
    public static class MineAIUtility_PotentialMineables_Patch
    {
        private sealed class MiningSearch
        {
            public readonly HashSet<Thing> seen = new();
            public readonly List<Designation> orders = new();
        }

        public static IEnumerable<Thing> Postfix(IEnumerable<Thing> __result, Pawn pawn)
        {
            // Each active iterator owns its scratch data, including when a search stops early.
            var search = SimplePool<MiningSearch>.Get();
            try
            {
                foreach (var thing in __result)
                {
                    if (thing != null && thing.def.size != IntVec2.One && !search.seen.Add(thing))
                        continue;

                    yield return thing;
                }

                // Vanilla checks around the order cell. Larger rocks can have an open face farther away.
                var map = pawn.Map;
                var orders = map.designationManager.designationsByDef;
                search.orders.AddRange(orders[DesignationDefOf.Mine]);
                search.orders.AddRange(orders[DesignationDefOf.MineVein]);
                foreach (var order in search.orders)
                {
                    var rock = order.target.Cell.GetFirstMineable(map);
                    if (rock == null || rock.def.size == IntVec2.One || !search.seen.Add(rock))
                        continue;

                    foreach (var cell in rock.OccupiedRect().ExpandedBy(1).EdgeCells)
                    {
                        if (!cell.InBounds(map) || !cell.Walkable(map)) continue;
                        yield return rock;
                        break;
                    }
                }
            }
            finally
            {
                search.seen.Clear();
                search.orders.Clear();
                SimplePool<MiningSearch>.Return(search);
            }
        }
    }
}
