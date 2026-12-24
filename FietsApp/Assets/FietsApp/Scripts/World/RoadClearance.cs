using System;
using System.Collections.Generic;

namespace FietsApp.World
{
    /// <summary>Een plek waar het terrein boven het wegdek uitkomt.</summary>
    public readonly struct BuriedSpot
    {
        public readonly float Distance; // m langs de route
        public readonly float Offset;   // m uit het midden, rechts positief
        public readonly float Height;   // m boven de weg

        public BuriedSpot(float distance, float offset, float height)
        {
            Distance = distance;
            Offset = offset;
            Height = height;
        }
    }

    /// <summary>
    /// Houdt de weg vrij van terrein. Het hoogteraster is grof (cellen van 10 m), dus waar twee benen van een
    /// haarspeldbocht dicht naast elkaar liggen kan de grond van het hoge been over het lage been steken.
    /// </summary>
    public sealed class RoadClearance
    {
        const float SideStep = 1f, AlongStep = 2f;

        readonly List<RoutePoint> _road;
        readonly float _halfWidth;

        /// <param name="halfWidth">Halve breedte die vrij moet blijven (m).</param>
        public RoadClearance(Route route, float halfWidth)
        {
            _road = RoadCurve.Smooth(route.Points);
            _halfWidth = halfWidth;
        }

        /// <summary>Per plek langs de weg het punt dat het diepst onder het terrein ligt, als dat meer is dan <paramref name="tolerance"/>.</summary>
        public List<BuriedSpot> Buried(HeightGrid grid, float tolerance = 0f)
        {
            var spots = new List<BuriedSpot>();
            foreach (var row in Rows())
            {
                float worst = tolerance, at = 0f;
                for (float side = -_halfWidth; side <= _halfWidth; side += SideStep)
                {
                    float above = grid.SurfaceAt(row.X + row.RightX * side, row.Z + row.RightZ * side) - row.Elevation;
                    if (above > worst) (worst, at) = (above, side);
                }
                if (worst > tolerance) spots.Add(new BuriedSpot(row.Distance, at, worst));
            }
            return spots;
        }

        /// <summary>Verlaagt het terrein waar het minder dan <paramref name="depth"/> m onder de weg ligt; de rest blijft staan.</summary>
        public void Carve(HeightGrid grid, float depth)
        {
            foreach (var row in Rows())
                for (float side = -_halfWidth; side <= _halfWidth; side += SideStep)
                    grid.LowerTo(row.X + row.RightX * side, row.Z + row.RightZ * side, row.Elevation - depth);
        }

        readonly struct Row
        {
            public readonly float X, Z, Elevation, Distance, RightX, RightZ;

            public Row(float x, float z, float elevation, float distance, float rightX, float rightZ)
            {
                X = x; Z = z; Elevation = elevation; Distance = distance; RightX = rightX; RightZ = rightZ;
            }
        }

        /// <summary>Dwarsdoorsneden van de weg, om de paar meter.</summary>
        IEnumerable<Row> Rows()
        {
            for (int i = 0; i < _road.Count - 1; i++)
            {
                RoutePoint a = _road[i], b = _road[i + 1];
                float dx = b.X - a.X, dz = b.Z - a.Z, length = (float)Math.Sqrt(dx * dx + dz * dz);
                if (length < 1e-4f) continue;
                int count = Math.Max(1, (int)Math.Ceiling(length / AlongStep));
                for (int k = 0; k < count; k++)
                {
                    float t = k / (float)count;
                    yield return new Row(a.X + dx * t, a.Z + dz * t, a.Elevation + (b.Elevation - a.Elevation) * t,
                        a.Distance + (b.Distance - a.Distance) * t, dz / length, -dx / length);
                }
            }
        }
    }
}
