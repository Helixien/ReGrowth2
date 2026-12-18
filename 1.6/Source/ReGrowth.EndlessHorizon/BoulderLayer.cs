using EndlessHorizon.Api;
using RimWorld;
using Verse;

namespace ReGrowth.EndlessHorizon
{
    [StaticConstructorOnStartup]
    internal static class BoulderSupport
    {
        internal static readonly System.Func<Map, CellRect, bool> Wanted = (map, _) => HorizonInfo.ThingsShown(map);

        static BoulderSupport()
        {
            if (HorizonInfo.Version >= 3)
                HorizonExtensions.RegisterLayer("regrowth.botr.core", typeof(BoulderLayer), null, Wanted, false, false);
        }
    }

    public sealed class BoulderLayer : SectionLayer
    {
        private const int SectorSize = 16;
        private const int Margin = 3;
        private const float RockRadius = 6f;

        public BoulderLayer(Section section) : base(section) { }

        public override bool Visible => subMeshes.Count > 0 && BoulderSupport.Wanted(Map, section.CellRect);

        public override void Regenerate()
        {
            if (!HorizonInfo.IsBuilding(Map))
                return;

            ClearSubMeshes(MeshParts.All);
            CellRect strip = section.CellRect;
            CellRect bounds = HorizonSpace.Bounds(Map);
            int firstX = strip.minX & -SectorSize;
            int firstZ = strip.minZ & -SectorSize;
            for (int z = firstZ; z <= strip.maxZ; z += SectorSize)
                for (int x = firstX; x <= strip.maxX; x += SectorSize)
                    PrintCluster(strip, bounds, x, z);
            FinalizeMesh(MeshParts.All);
        }

        private void PrintCluster(CellRect strip, CellRect bounds, int x, int z)
        {
            var random = new System.Random(Gen.HashCombineInt(Map.ConstantRandSeed, Map.Tile.tileId, x, z));
            var center = new IntVec3(x + random.Next(Margin, SectorSize - Margin), 0,
                z + random.Next(Margin, SectorSize - Margin));
            if (!strip.ExpandedBy(Margin).Contains(center) || !HorizonSpace.IsOutside(Map, center))
                return;

            ThingDef stone = NearbyRock(center, bounds);
            if (stone == null)
                return;

            ThingDef large = DefDatabase<ThingDef>.GetNamedSilentFail("RG_BoulderRockLarge" + stone.defName);
            ThingDef medium = DefDatabase<ThingDef>.GetNamedSilentFail("RG_BoulderRockMedium" + stone.defName);
            if (large == null || medium == null)
                return;

            TryPrint(strip, bounds, center, large, random.Next());
            int count = random.Next(1, 4);
            int start = random.Next(8);
            for (int i = 0; i < count; i++)
            {
                IntVec3 dir = GenAdj.AdjacentCellsAround[(start + i * 3) % 8];
                var anchor = new IntVec3(center.x + Offset(dir.x), 0, center.z + Offset(dir.z));
                TryPrint(strip, bounds, anchor, medium, random.Next());
            }
        }

        private static int Offset(int direction) => direction < 0 ? -3 : direction * 2;

        private ThingDef NearbyRock(IntVec3 center, CellRect bounds)
        {
            int count = GenRadial.NumCellsInRadius(RockRadius);
            for (int i = 0; i < count; i++)
            {
                IntVec3 cell = center + GenRadial.RadialPattern[i];
                if (!bounds.Contains(cell))
                    continue;

                ThingDef rock = HorizonWorld.RockAt(Map, cell);
                if (rock != null && rock.IsNonResourceNaturalRock)
                    return rock;
            }
            return null;
        }

        private void TryPrint(CellRect strip, CellRect bounds, IntVec3 anchor, ThingDef def, int variant)
        {
            if (!strip.Contains(anchor))
                return;

            CellRect footprint = GenAdj.OccupiedRect(anchor, def.defaultPlacingRot, def.size);
            foreach (IntVec3 cell in footprint)
            {
                if (!bounds.Contains(cell) || !HorizonSpace.IsOutside(Map, cell) ||
                    HorizonWorld.FoggedAt(Map, cell) || HorizonWorld.RockAt(Map, cell) != null ||
                    HorizonWorld.RoofAt(Map, cell) != null)
                    return;

                TerrainDef ground = HorizonWorld.TerrainAt(Map, cell);
                if (ground == null || !ground.natural || ground.IsWater || ground.IsIce || ground.IsRoad ||
                    ground.bridge || ground.passability == Traversability.Impassable ||
                    ground.affordances?.Contains(def.terrainAffordanceNeeded ?? TerrainAffordanceDefOf.Heavy) != true ||
                    HorizonWorld.PlantAt(Map, cell)?.def.plant.IsTree == true)
                    return;
            }

            Graphic graphic = def.graphicData?.Graphic;
            if (graphic is Graphic_Random collection)
            {
                if (collection.SubGraphicsCount == 0)
                    return;
                graphic = collection.SubGraphicAtIndex(variant);
            }
            if (graphic == null || graphic == BaseContent.BadGraphic)
                return;

            var position = footprint.CenterVector3;
            position.y = def.Altitude;
            Printer_Plane.PrintPlane(this, position, def.graphicData.drawSize, graphic.MatSingle);
        }
    }
}
