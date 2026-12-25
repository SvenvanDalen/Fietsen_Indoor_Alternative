using System;
using System.Collections.Generic;

namespace FietsApp.World
{
    /// <summary>
    /// Maakt de weg rond in bochten: routepunten liggen om de 10 m, wat in een haarspeldbocht een zichtbare hoek geeft.
    /// Tussen twee punten komt een Catmull-Rom-boog die door alle punten gaat. De hoogte blijft recht tussen de punten,
    /// zodat de wielen (die de route volgen) op het asfalt blijven.
    /// </summary>
    public static class RoadCurve
    {
        const int Steps = 5;
        const double StraightCos = 0.99995; // minder dan ~0,6° knik: recht genoeg

        /// <param name="end">Alleen punten tot en met deze afstand (m).</param>
        public static List<RoutePoint> Smooth(IReadOnlyList<RoutePoint> points, float end = float.MaxValue)
        {
            int count = 0;
            while (count < points.Count && points[count].Distance <= end + 0.01f) count++;
            var result = new List<RoutePoint>(count * 2);
            for (int i = 0; i < count - 1; i++)
            {
                RoutePoint p1 = points[i], p2 = points[i + 1];
                RoutePoint p0 = i > 0 ? points[i - 1] : p1, p3 = i + 2 < count ? points[i + 2] : p2;
                result.Add(p1);
                if (Straight(p0, p1, p2) && Straight(p1, p2, p3)) continue;
                for (int k = 1; k < Steps; k++)
                {
                    float t = k / (float)Steps;
                    result.Add(new RoutePoint(p1.Distance + (p2.Distance - p1.Distance) * t,
                        Spline(p0.X, p1.X, p2.X, p3.X, t), Spline(p0.Z, p1.Z, p2.Z, p3.Z, t),
                        p1.Elevation + (p2.Elevation - p1.Elevation) * t));
                }
            }
            if (count > 0) result.Add(points[count - 1]);
            return result;
        }

        /// <summary>Horizontale eenheidsvector naar rechts op punt <paramref name="i"/>, uit de richting tussen de buurpunten.</summary>
        public static (float x, float z) RightAt(IReadOnlyList<RoutePoint> points, int i)
        {
            RoutePoint a = points[Math.Max(0, i - 1)], b = points[Math.Min(points.Count - 1, i + 1)];
            float dx = b.X - a.X, dz = b.Z - a.Z, length = (float)Math.Sqrt(dx * dx + dz * dz);
            return length < 1e-6f ? (0f, 0f) : (dz / length, -dx / length);
        }

        static bool Straight(RoutePoint a, RoutePoint b, RoutePoint c)
        {
            double ux = b.X - a.X, uz = b.Z - a.Z, vx = c.X - b.X, vz = c.Z - b.Z;
            double lengths = Math.Sqrt((ux * ux + uz * uz) * (vx * vx + vz * vz));
            return lengths < 1e-6 || (ux * vx + uz * vz) / lengths > StraightCos;
        }

        internal static float Spline(float a, float b, float c, float d, float t) =>
            0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t * t + (3f * b - a - 3f * c + d) * t * t * t);

        /// <summary>Afgeleide van <see cref="Spline"/> naar t: de richting van de boog.</summary>
        internal static float Slope(float a, float b, float c, float d, float t) =>
            0.5f * (c - a + 2f * (2f * a - 5f * b + 4f * c - d) * t + 3f * (3f * b - a - 3f * c + d) * t * t);
    }
}
