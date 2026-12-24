using System;
using System.Collections.Generic;
using System.Linq;
using FietsApp.World;
using NUnit.Framework;
using UnityEngine;

namespace FietsApp.Tests
{
    public class HorizonHeightsTests
    {
        static readonly Route Route = new RouteBuilder().Straight(2000f, 8f).Build();
        static readonly HeightGrid Grid = TerrainHeights.Generate(Route, new TerrainSettings { Margin = 200f });

        sealed class Plateau : IHeightSource, IHeightCoverage
        {
            public float Covered = 1f;
            public float HeightAt(float x, float z) => 2500f;
            public float Coverage(float x, float z) => Covered;
        }

        [Test]
        public void ContinuesFromTheEdgeOfTheTerrain()
        {
            var horizon = new HorizonHeights(Grid, Route, new Plateau(), seed: 1);
            for (float z = Grid.MinZ; z <= Grid.MaxZ; z += 37f)
            {
                Assert.That(horizon.HeightAt(Grid.MaxX, z), Is.EqualTo(Grid.HeightAt(Grid.MaxX, z)).Within(0.001f));
                Assert.That(horizon.HeightAt(Grid.MaxX + 1f, z), Is.EqualTo(Grid.HeightAt(Grid.MaxX, z)).Within(1f), "geen sprong vlak buiten de rand");
            }
        }

        [Test]
        public void ShowsTheRealMountainsBeyondTheTransition()
        {
            var horizon = new HorizonHeights(Grid, Route, new Plateau(), seed: 1);
            Assert.That(horizon.HeightAt(Grid.MaxX + HorizonHeights.Blend, 0f), Is.EqualTo(2500f).Within(0.01f));
            Assert.That(horizon.HeightAt(Grid.MinX - 9000f, Grid.MinZ - 9000f), Is.EqualTo(2500f).Within(0.01f));
        }

        [Test]
        public void InventsMountains_WhereNoneAreKnown()
        {
            // De route klimt van 0 naar 160 m: bergen tot 1,3 keer zo hoog.
            foreach (var source in new IHeightSource[] { null, new Plateau { Covered = 0f } })
            {
                var horizon = new HorizonHeights(Grid, Route, source, seed: 1);
                var heights = new List<float>();
                for (int i = 0; i < 360; i += 3)
                {
                    double a = i * Math.PI / 180.0;
                    heights.Add(horizon.HeightAt((float)Math.Cos(a) * 9000f, (float)Math.Sin(a) * 9000f));
                }
                Assert.That(heights.Min(), Is.GreaterThanOrEqualTo(-0.01f));
                Assert.That(heights.Max(), Is.LessThanOrEqualTo(208.1f));
                Assert.That(heights.Max() - heights.Min(), Is.GreaterThan(50f), "geen vlakke horizon");
            }
        }

        [Test]
        public void VentouxPackage_HasItsSurroundings()
        {
            // De top van de Ventoux (1910 m, 44,1740 N 5,2788 O) ligt in het horizonbestand, met 25 km land eromheen.
            var field = GeoHeightField.Parse(TestPackages.Load("MontVentoux_Bedoin").Horizon);
            float highest = float.MinValue;
            for (double lat = 44.16; lat <= 44.19; lat += 0.002)
            for (double lon = 5.25; lon <= 5.31; lon += 0.002)
                highest = Math.Max(highest, field.HeightAt(lat, lon));
            Assert.That(highest, Is.InRange(1780f, 1915f)); // 250 m raster: de spits vlakt wat af
            Assert.That(field.EdgeDistance(44.1740, 5.2788), Is.GreaterThan(24000));
        }
    }

    public class RoadCurveTests
    {
        static readonly Route Hairpin = new RouteBuilder().Straight(100f, 5f).Curve(12f, 8f, 180f).Straight(100f, 5f).Build();

        [Test]
        public void KeepsEveryRoutePoint_AndDistancesRise()
        {
            var smooth = RoadCurve.Smooth(Hairpin.Points);
            foreach (var p in Hairpin.Points)
                Assert.That(smooth.Exists(s => s.X == p.X && s.Z == p.Z && s.Elevation == p.Elevation), Is.True);
            for (int i = 1; i < smooth.Count; i++) Assert.That(smooth[i].Distance, Is.GreaterThan(smooth[i - 1].Distance));
        }

        [Test]
        public void AddsPointsInBendsOnly_CloseToTheRoute()
        {
            var straight = new RouteBuilder().Straight(500f, 5f).Build();
            Assert.That(RoadCurve.Smooth(straight.Points).Count, Is.EqualTo(straight.Points.Count));

            var smooth = RoadCurve.Smooth(Hairpin.Points);
            Assert.That(smooth.Count, Is.GreaterThan(Hairpin.Points.Count));
            foreach (var p in smooth)
                Assert.That(RouteDistance.Nearest(Hairpin, p.X, p.Z).Distance, Is.LessThan(1.5f), "rijder blijft midden op de weg");
        }

        [Test]
        public void StopsAtTheEnd()
        {
            var smooth = RoadCurve.Smooth(Hairpin.Points, end: 50f);
            Assert.That(smooth[smooth.Count - 1].Distance, Is.EqualTo(50f).Within(10f));
        }
    }

    public class GuardrailTests
    {
        /// <summary>Hoogte volgt alleen uit x: links van de weg vlak, rechts een afgrond (of niet).</summary>
        sealed class Cliff : IHeightSource
        {
            readonly float _drop;
            public Cliff(float drop) => _drop = drop;
            public float HeightAt(float x, float z) => x > 5f ? -_drop : 0f;
        }

        static List<GuardrailSection> Along(float drop, float end = float.MaxValue)
        {
            var route = new RouteBuilder().Straight(400f, 0f).Build(); // langs +Z, dus rechts is +X
            var grid = TerrainHeights.Generate(route, new TerrainSettings { Margin = 200f, ClearWidth = 6f, Falloff = 8f }, new Cliff(drop));
            return Guardrails.Place(route, grid, Math.Min(end, route.Length));
        }

        [Test]
        public void StandOnTheValleySideOnly()
        {
            var sections = Along(drop: 20f);
            Assert.That(sections, Has.Count.EqualTo(1));
            Assert.That(sections[0].Right, Is.True);
            Assert.That(sections[0].To - sections[0].From, Is.GreaterThan(380f));
        }

        [Test]
        public void NotNeededWithoutADrop() => Assert.That(Along(drop: 2f), Is.Empty);

        [Test]
        public void StopAtTheEnd() => Assert.That(Along(drop: 20f, end: 200f)[0].To, Is.LessThanOrEqualTo(200f));
    }

    public class SeamSmootherTests
    {
        [Test]
        public void StraightensAJaggedColourBorder_WithinTheSurface()
        {
            // Vlak rooster in x en y; de kleurgrens springt om en om een cel op en neer.
            const int n = 21;
            var vertices = new Vector3[n * n];
            for (int i = 0; i < vertices.Length; i++) vertices[i] = new Vector3(i % n, i / n, 0f);
            var slots = new[] { new List<int>(), new List<int>() };
            for (int y = 0; y < n - 1; y++)
            for (int x = 0; x < n - 1; x++)
            {
                int a = y * n + x, border = 10 + (x & 1);
                slots[y < border ? 0 : 1].AddRange(new[] { a, a + n, a + n + 1, a, a + n + 1, a + 1 });
            }
            var mesh = new MeshData
            {
                Vertices = vertices, Normals = Enumerable.Repeat(Vector3.back, n * n).ToArray(),
                Triangles = slots.Select(s => s.ToArray()).ToArray(),
            };

            SeamSmoother.Smooth(mesh);

            var border2 = mesh.Triangles[0].Intersect(mesh.Triangles[1]).Select(i => mesh.Vertices[i]).Where(v => v.x > 5f && v.x < 15f).ToArray();
            Assert.That(border2, Is.Not.Empty);
            Assert.That(border2.Max(v => v.y) - border2.Min(v => v.y), Is.LessThan(0.4f), "was 1");
            Assert.That(mesh.Vertices.All(v => v.z == 0f), Is.True, "blijft op het oppervlak");
            Assert.That(mesh.Vertices[0], Is.EqualTo(Vector3.zero), "buiten de grens verandert niets");
        }
    }

    public class TreeMeshTests
    {
        [Test]
        public void ModelsStayLight_AndHaveTheirHeight([Values] TreeSpecies species)
        {
            var mesh = TreeMeshes.Tree(species);
            try
            {
                Assert.That(mesh.triangles.Length / 3, Is.InRange(200, 1800));
                Assert.That(mesh.bounds.max.y, Is.EqualTo(TreeMeshes.Heights[(int)species]).Within(1.5f));
            }
            finally { UnityEngine.Object.DestroyImmediate(mesh); }
        }
    }
}
