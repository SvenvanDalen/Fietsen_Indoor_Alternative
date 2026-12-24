using System;
using System.Collections.Generic;

namespace FietsApp.World
{
    /// <summary>Een aaneengesloten stuk vangrail aan één kant van de weg, tussen twee afstanden langs de route.</summary>
    public readonly struct GuardrailSection
    {
        public readonly float From, To;
        public readonly bool Right;

        public GuardrailSection(float from, float to, bool right)
        {
            From = from;
            To = to;
            Right = right;
        }
    }

    /// <summary>
    /// Bepaalt waar vangrails horen: aan de dalkant, waar het terrein naast de weg diep wegzakt. Korte onderbrekingen
    /// worden gedicht en losse stukjes vervallen, zodat het op echte bergwegen lijkt.
    /// </summary>
    public static class Guardrails
    {
        public const float Offset = 4f;          // m uit het midden van de weg
        const float Step = 4f;                   // m; ook de afstand tussen palen
        const float ProbeAt = 24f, MinDrop = 5f; // zo ver opzij kijken, en zo diep moet het daar zijn
        const float WallProbeAt = 5.5f, BeyondAt = 14f, MinWall = 1.5f; // boven op een keermuur
        const float MaxGap = 24f, MinLength = 28f;
        const float RoadClearance = 3.6f;        // blijft van een ander stuk weg af (binnenkant haarspeldbocht)

        /// <param name="end">Alleen tot deze afstand langs de route; de weg terug ligt op dezelfde plek.</param>
        public static List<GuardrailSection> Place(Route route, HeightGrid grid, float end)
        {
            var index = new RouteIndex(route);
            var sections = new List<GuardrailSection>();
            foreach (bool right in new[] { false, true })
            {
                float from = -1f, last = -1f;
                for (float d = 0f; d <= end; d += Step)
                {
                    if (!Needed(route, grid, index, d, right)) continue;
                    if (from >= 0f && d - last > MaxGap)
                    {
                        Close(sections, from, last, right);
                        from = -1f;
                    }
                    if (from < 0f) from = d;
                    last = d;
                }
                if (from >= 0f) Close(sections, from, last, right);
            }
            return sections;
        }

        static void Close(List<GuardrailSection> sections, float from, float to, bool right)
        {
            if (to - from >= MinLength) sections.Add(new GuardrailSection(from, to, right));
        }

        static bool Needed(Route route, HeightGrid grid, RouteIndex index, float distance, bool right)
        {
            var s = route.Sample(distance);
            float side = right ? 1f : -1f, rx = s.HeadingZ * side, rz = -s.HeadingX * side;
            bool slope = s.Elevation - grid.HeightAt(s.X + rx * ProbeAt, s.Z + rz * ProbeAt) >= MinDrop;
            bool wall = s.Elevation - grid.SurfaceAt(s.X + rx * WallProbeAt, s.Z + rz * WallProbeAt) >= MinWall
                        && s.Elevation - grid.SurfaceAt(s.X + rx * BeyondAt, s.Z + rz * BeyondAt) >= MinWall;
            if (!slope && !wall) return false;
            return index.Nearest(s.X + rx * Offset, s.Z + rz * Offset).Distance >= RoadClearance;
        }
    }
}
