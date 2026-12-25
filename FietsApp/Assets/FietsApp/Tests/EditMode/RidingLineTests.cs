using System;
using System.Collections.Generic;
using System.Linq;
using FietsApp.World;
using NUnit.Framework;

namespace FietsApp.Tests
{
    public class RidingLineTests
    {
        /// <summary>100 m rechtdoor (+Z), een haarspeldbocht naar rechts met straal 12 m, en 100 m terug; punten om de 10 m.</summary>
        static Route Hairpin()
        {
            var xz = new List<(double x, double z)>();
            for (int d = 0; d < 100; d += 10) xz.Add((0, d));
            for (int i = 0; i <= 4; i++)
            {
                double a = Math.PI * i / 4;
                xz.Add((12 - 12 * Math.Cos(a), 100 + 12 * Math.Sin(a)));
            }
            for (int d = 90; d >= 0; d -= 10) xz.Add((24, d));
            return Of(xz);
        }

        static Route Of(List<(double x, double z)> xz)
        {
            var points = new List<RoutePoint>();
            double distance = 0;
            for (int i = 0; i < xz.Count; i++)
            {
                if (i > 0) distance += Math.Sqrt(Math.Pow(xz[i].x - xz[i - 1].x, 2) + Math.Pow(xz[i].z - xz[i - 1].z, 2));
                points.Add(new RoutePoint((float)distance, (float)xz[i].x, (float)xz[i].z, 0f));
            }
            return new Route(points);
        }

        [Test]
        public void KeepsToTheRightOfTheRoad()
        {
            var line = new RidingLine(Hairpin());
            Assert.That(line.At(50f, 1.6f).X, Is.EqualTo(1.6f).Within(1e-3), "heen, +Z: rechts is +X");
            Assert.That(line.At(180f, 1.6f).X, Is.EqualTo(22.4f).Within(1e-3), "terug, -Z: rechts is -X");
        }

        /// <summary>Nergens een sprong: per 10 cm hooguit een graad of drie draaien en een paar decimeter opschuiven.</summary>
        [Test]
        public void TurnsWithoutJerks()
        {
            var route = Hairpin();
            var line = new RidingLine(route);
            var before = line.At(0f, 1.6f);
            for (float d = 0.1f; d < route.Length; d += 0.1f)
            {
                var here = line.At(d, 1.6f);
                double turn = Math.Acos(Math.Min(1.0, before.HeadingX * here.HeadingX + before.HeadingZ * here.HeadingZ)) * 180 / Math.PI;
                double step = Math.Sqrt(Math.Pow(here.X - before.X, 2) + Math.Pow(here.Z - before.Z, 2));
                Assert.That(turn, Is.LessThan(3), $"draai op {d} m");
                Assert.That(step, Is.LessThan(0.25), $"stap op {d} m");
                before = here;
            }
        }

        [Test]
        public void ChangesSidesThroughTheMiddleWhereTheRouteTurnsBack()
        {
            var up = Enumerable.Range(0, 11).Select(i => (0.0, i * 10.0)).ToList();
            var route = Of(up.Concat(Enumerable.Reverse(up).Skip(1)).ToList());
            var line = new RidingLine(route, turn: 100f);
            Assert.That(line.At(50f, 1.6f).X, Is.EqualTo(1.6f).Within(1e-3));
            Assert.That(line.At(150f, 1.6f).X, Is.EqualTo(-1.6f).Within(1e-3));
            Assert.That(line.At(99.99f, 1.6f).X, Is.EqualTo(line.At(100.01f, 1.6f).X).Within(0.01), "geen sprong opzij op de top");
        }
    }
}
