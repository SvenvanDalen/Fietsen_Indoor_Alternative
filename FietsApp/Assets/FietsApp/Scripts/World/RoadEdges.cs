using System;
using System.Collections.Generic;

namespace FietsApp.World
{
    /// <summary>De rand van de weg op één plek, aan één kant.</summary>
    public readonly struct RoadEdge
    {
        public readonly bool HasWall;
        public readonly float Offset; // m uit het midden waar de muur staat
        public readonly float Foot;   // hoogte van de onderkant van de muur, net in de grond
        public readonly float Dip;    // m die de buitenkant van de berm extra zakt om de grond te raken (zonder muur)

        RoadEdge(bool hasWall, float offset, float foot, float dip)
        {
            HasWall = hasWall;
            Offset = offset;
            Foot = foot;
            Dip = dip;
        }

        public static RoadEdge Wall(float offset, float foot) => new RoadEdge(true, offset, foot, 0f);
        public static RoadEdge Slope(float dip) => new RoadEdge(false, 0f, 0f, dip);
    }

    /// <summary>
    /// Bepaalt waar de berm op een keermuur moet eindigen: daar waar de grond naast de weg wegvalt, meestal boven het
    /// lagere been van een haarspeldbocht. Zonder muur zou de weg er in de lucht hangen. Is het alleen een greppel en
    /// loopt het terrein daarachter weer op, dan zakt de berm mee.
    /// </summary>
    public sealed class RoadEdges
    {
        public const float WallOffset = 4.35f;  // m uit het midden; de vangrail (4 m) staat er net binnen
        const float NarrowestOffset = 3.15f, LowerRoadHalf = 3.3f;
        const float MaxGap = 0.4f;              // m lucht onder de berm voordat er een muur komt
        const float Bridge = 12f, RunOut = 2f;  // m; kleinere gaten tussen muren dichten, en iets doorlopen
        const float Bury = 0.8f;
        const float BeyondAt = 14f, BeyondDrop = 1f; // zo ver opzij moet de grond nog steeds lager liggen dan de weg

        // Vorm van de berm zonder muur: (m uit het midden, hoogte ten opzichte van de weg).
        static readonly (float offset, float drop)[] Verge = { (5.5f, -0.2f), (7f, -0.47f), (8.5f, -0.75f) };

        readonly RoadEdge[] _left, _right;

        /// <param name="road">De getekende weg (zie <see cref="RoadCurve"/>).</param>
        public RoadEdges(Route route, IReadOnlyList<RoutePoint> road, HeightGrid grid)
        {
            var index = new RouteIndex(route);
            _left = Side(road, grid, index, -1f);
            _right = Side(road, grid, index, 1f);
        }

        public RoadEdge At(int point, bool right) => (right ? _right : _left)[point];

        static RoadEdge[] Side(IReadOnlyList<RoutePoint> road, HeightGrid grid, RouteIndex index, float side)
        {
            var walled = new bool[road.Count];
            for (int i = 0; i < road.Count; i++)
                walled[i] = Air(road, i, grid, side) > MaxGap && FallsAway(road[i], RoadCurve.RightAt(road, i), grid, side);
            Close(road, walled);

            var edges = new RoadEdge[road.Count];
            for (int i = 0; i < road.Count; i++)
            {
                if (!walled[i])
                {
                    edges[i] = RoadEdge.Slope(Math.Max(0f, Air(road, i, grid, side) + 0.1f));
                    continue;
                }
                var p = road[i];
                var (rx, rz) = RoadCurve.RightAt(road, i);
                rx *= side; rz *= side;
                float offset = WallOffset;
                // Ligt de lage weg pal naast deze, dan schuift de muur op tot naast het asfalt.
                var other = index.Nearest(p.X + rx * offset, p.Z + rz * offset);
                if (other.Distance < LowerRoadHalf && other.Elevation < p.Elevation - 1f)
                    offset = Math.Max(NarrowestOffset, offset - (LowerRoadHalf - other.Distance));
                float ground = grid.SurfaceAt(p.X + rx * offset, p.Z + rz * offset);
                edges[i] = RoadEdge.Wall(offset, Math.Min(ground, p.Elevation) - Bury);
            }
            return edges;
        }

        /// <summary>Of het aan deze kant echt naar beneden gaat, en niet alleen een greppel voor de helling is.</summary>
        static bool FallsAway(RoutePoint p, (float x, float z) right, HeightGrid grid, float side) =>
            p.Elevation - grid.SurfaceAt(p.X + right.x * side * BeyondAt, p.Z + right.z * side * BeyondAt) > BeyondDrop;

        /// <summary>Hoeveel lucht (m) er hooguit tussen de berm en de grond zit; negatief als de berm in de grond steekt.</summary>
        static float Air(IReadOnlyList<RoutePoint> road, int i, HeightGrid grid, float side)
        {
            float air = float.MinValue;
            var p = road[i];
            var (rx, rz) = RoadCurve.RightAt(road, i);
            foreach (var (offset, drop) in Verge)
                air = Math.Max(air, p.Elevation + drop - grid.SurfaceAt(p.X + rx * side * offset, p.Z + rz * side * offset));
            return air;
        }

        /// <summary>Verlengt elke muur een stukje en maakt van muren die bijna aansluiten één geheel.</summary>
        static void Close(IReadOnlyList<RoutePoint> road, bool[] walled)
        {
            var raw = (bool[])walled.Clone();
            int last = -1;
            for (int i = 0; i < raw.Length; i++)
            {
                if (!raw[i]) continue;
                if (last >= 0 && road[i].Distance - road[last].Distance <= Bridge)
                    for (int k = last + 1; k < i; k++) walled[k] = true;
                last = i;
                for (int k = i - 1; k >= 0 && road[i].Distance - road[k].Distance <= RunOut; k--) walled[k] = true;
                for (int k = i + 1; k < raw.Length && road[k].Distance - road[i].Distance <= RunOut; k++) walled[k] = true;
            }
        }
    }
}
