using System;

namespace FietsApp.World
{
    /// <summary>Een plek op de rijlijn en de (horizontale) rijrichting daar.</summary>
    public readonly struct LinePoint
    {
        public readonly float X, Z, HeadingX, HeadingZ;

        public LinePoint(float x, float z, float headingX, float headingZ)
        {
            X = x;
            Z = z;
            HeadingX = headingX;
            HeadingZ = headingZ;
        }
    }

    /// <summary>
    /// De lijn waarover je rijdt: dezelfde vloeiende bochten als de getekende weg (<see cref="RoadCurve"/>), een vast
    /// stuk naast het midden. Zo rijdt de renner op zijn eigen weghelft en draait hij gelijkmatig door een bocht in
    /// plaats van met een knik bij elk routepunt. Waar de route omkeert (de top) loopt de lijn even naar het midden, want
    /// daar wisselt de weghelft.
    /// </summary>
    public sealed class RidingLine
    {
        const float MergeLength = 25f; // m waarover de lijn bij het keerpunt naar het midden loopt

        readonly Route _route;
        readonly float _turn;

        /// <param name="turn">Afstand waar de route omkeert; oneindig als dat nergens is.</param>
        public RidingLine(Route route, float turn = float.PositiveInfinity)
        {
            _route = route;
            _turn = turn;
        }

        /// <param name="offset">Meters rechts van het midden van de weg, gezien in de rijrichting.</param>
        public LinePoint At(float distance, float offset)
        {
            var points = _route.Points;
            int i = _route.SegmentIndex(distance);
            RoutePoint p1 = points[i], p2 = points[i + 1];
            RoutePoint p0 = i > 0 ? points[i - 1] : p1, p3 = i + 2 < points.Count ? points[i + 2] : p2;
            float span = p2.Distance - p1.Distance;
            float t = span > 0f ? Math.Max(0f, Math.Min(1f, (distance - p1.Distance) / span)) : 0f;

            float x = RoadCurve.Spline(p0.X, p1.X, p2.X, p3.X, t), z = RoadCurve.Spline(p0.Z, p1.Z, p2.Z, p3.Z, t);
            float hx = RoadCurve.Slope(p0.X, p1.X, p2.X, p3.X, t), hz = RoadCurve.Slope(p0.Z, p1.Z, p2.Z, p3.Z, t);
            float length = (float)Math.Sqrt(hx * hx + hz * hz);
            if (length < 0.05f * span || length < 1e-4f) // op het keerpunt zelf heeft de boog geen richting
            {
                hx = p2.X - p1.X;
                hz = p2.Z - p1.Z;
                length = (float)Math.Sqrt(hx * hx + hz * hz);
            }
            if (length < 1e-6f) { hx = 0f; hz = 1f; length = 1f; }
            hx /= length;
            hz /= length;

            offset *= Merge(Math.Abs(distance - _turn) / MergeLength);
            return new LinePoint(x + hz * offset, z - hx * offset, hx, hz);
        }

        static float Merge(float t) => t >= 1f ? 1f : t * t * (3f - 2f * t);
    }
}
