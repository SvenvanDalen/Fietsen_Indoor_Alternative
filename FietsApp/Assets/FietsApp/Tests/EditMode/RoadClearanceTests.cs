using System.Linq;
using System.Threading.Tasks;
using FietsApp.World;
using NUnit.Framework;

namespace FietsApp.Tests
{
    public class RoadClearanceTests
    {
        const float HalfRoad = 3f;

        /// <summary>Vlak plateau op 10 m; ten oosten van x = 5 een afgrond tot 0 m, eventueel met een wand erachter.</summary>
        static HeightGrid Cliff(float beyond)
        {
            var grid = new HeightGrid(-50f, -50f, 5f, 21, 41);
            for (int z = 0; z < grid.CountZ; z++)
            for (int x = 0; x < grid.CountX; x++)
            {
                float at = grid.MinX + x * grid.CellSize;
                grid[x, z] = at < 5f ? 9.6f : at < 11f ? 0f : beyond;
            }
            return grid;
        }

        static Route NorthAt(float elevation) =>
            new Route(Enumerable.Range(0, 11).Select(i => new RoutePoint(i * 10f, 0f, i * 10f, elevation)).ToList());

        [Test]
        public void SurfaceAt_FollowsTheDrawnTriangles()
        {
            var grid = new HeightGrid(0f, 0f, 10f, 3, 3);
            grid[1, 1] = 4f;
            // Cel (0,0) is gedeeld van (0,0) naar (1,1): op die diagonaal loopt de hoogte recht van 0 naar 4.
            Assert.That(grid.SurfaceAt(5f, 5f), Is.EqualTo(2f).Within(1e-4f));
            // Cel (1,0) is gedeeld van (2,0) naar (1,1): in de hoek bij (2,1) blijft het punt op de driehoek 0-0-4.
            Assert.That(grid.SurfaceAt(15f, 5f), Is.EqualTo(2f).Within(1e-4f));
            Assert.That(grid.SurfaceAt(17.5f, 7.5f), Is.EqualTo(1f).Within(1e-4f));
        }

        [Test]
        public void Carve_FreesTheRoad_AndLeavesTheRestAlone()
        {
            var grid = Cliff(beyond: 0f);
            var road = new RoadClearance(NorthAt(8f), HalfRoad);
            Assert.That(road.Buried(grid), Is.Not.Empty);
            road.Carve(grid, depth: 0.25f);
            Assert.That(road.Buried(grid, tolerance: -0.2f), Is.Empty);
            Assert.That(grid.SurfaceAt(-30f, 50f), Is.EqualTo(9.6f).Within(1e-4f));
        }

        [Test]
        public void Wall_StandsWhereTheGroundFallsAway()
        {
            var route = NorthAt(10f);
            var grid = Cliff(beyond: 0f);
            var edges = new RoadEdges(route, route.Points, grid);
            var edge = edges.At(5, right: true);
            Assert.That(edge.HasWall, Is.True);
            Assert.That(edge.Foot, Is.LessThan(grid.SurfaceAt(edge.Offset, 50f)));
            Assert.That(edges.At(5, right: false).HasWall, Is.False);
        }

        [Test]
        public void Ditch_BeforeARisingSlope_GetsNoWall()
        {
            var route = NorthAt(10f);
            var edge = new RoadEdges(route, route.Points, Cliff(beyond: 30f)).At(5, right: true);
            Assert.That(edge.HasWall, Is.False);
            Assert.That(edge.Dip, Is.GreaterThan(5f), "de berm zakt mee tot in de greppel");
        }

        [Test]
        public void EveryClimb_KeepsItsRoadAboveTheTerrain()
        {
            var climbs = ClimbLibrary.All.ToArray();
            var world = WorldMap.Build(climbs.Select(c => new WorldClimb(c.Id, c.Name, c.Region, ClimbImport.FromGpx(Gpx.Parse(c.Gpx)))));
            var results = new string[climbs.Length];
            Parallel.For(0, climbs.Length, i =>
            {
                var placed = world.Find(climbs[i].Id);
                var journey = world.Journey(placed);
                var natural = climbs[i].Terrain == null || placed.Route.Projection == null ? null
                    : new WorldHeights(GeoHeightField.Parse(climbs[i].Terrain), placed.Route.Projection, placed.Placement);
                var grid = TerrainHeights.Generate(journey.Route, new TerrainSettings(), natural);
                var buried = new RoadClearance(journey.Route, HalfRoad).Buried(grid);
                if (buried.Count == 0) return;
                var worst = buried.OrderByDescending(b => b.Height).First();
                results[i] = $"{climbs[i].Id}: {buried.Count} plekken, ergste {worst.Height:0.00} m op {worst.Distance:0} m ({worst.Distance / journey.Route.Length:0.000}), {worst.Offset:0} m opzij";
            });
            Assert.That(results.Where(r => r != null), Is.Empty);
        }
    }
}
