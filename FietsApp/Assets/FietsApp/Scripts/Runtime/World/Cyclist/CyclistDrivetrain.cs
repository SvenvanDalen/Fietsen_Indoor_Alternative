using System.Collections.Generic;
using FietsApp.Training;
using UnityEngine;

namespace FietsApp
{
    /// <summary>
    /// De kleine stilstaande onderdelen van de fiets: de ketting, schakel voor schakel over kettingblad, cassette en de
    /// twee wieltjes van de derailleur, en de bidonhouders.
    /// </summary>
    static class CyclistDrivetrain
    {
        const int Metal = (int)CyclistSlot.Metal, Black = (int)CyclistSlot.Black;
        const float LinkLength = 0.0127f; // een halve inch, zoals elke fietsketting
        const float RingRadius = 0.103f, CassetteRadius = 0.045f, JockeyRadius = 0.021f;

        public static void Chain(MeshKit kit, CyclistGeometry g)
        {
            var ring = g.BottomBracket + Vector3.right * 0.065f;
            var cassette = g.RearAxle + Vector3.right * 0.05f;
            var upper = g.RearAxle + new Vector3(0.05f, -0.07f, 0.012f);
            var lower = g.RearAxle + new Vector3(0.05f, -0.125f, 0.034f);

            // Hoeken van voren (0°) via boven (90°) naar achteren (180°), gezien van rechts.
            var path = new List<Vector3>();
            Arc(path, ring, RingRadius, 95f, -85f);
            Arc(path, lower, JockeyRadius, -85f, -210f);
            Arc(path, upper, JockeyRadius, -30f, 60f);
            Arc(path, cassette, CassetteRadius, -60f, -275f);
            path.Add(path[0]);
            Links(kit, path);

            foreach (var jockey in new[] { upper, lower })
            {
                kit.Torus(Black, jockey, JockeyRadius - 0.006f, 0.004f, 20, 6, 0.6f);
                kit.Tube(Metal, jockey + Vector3.left * 0.007f, jockey + Vector3.right * 0.009f, 0.004f, 0.004f, 8);
            }
            foreach (float x in new[] { -0.007f, 0.007f })
                kit.FlatTube(Black, upper + Vector3.right * x, lower + Vector3.right * x, 0.0015f, 0.0095f, 10);
            // Het lijf van de derailleur, van de uitval naar het bovenste wieltje.
            kit.FlatTube(Black, g.RearAxle + new Vector3(0.068f, -0.02f, -0.006f), upper + new Vector3(0.014f, 0.006f, -0.004f), 0.008f, 0.012f, 12);
        }

        static void Arc(List<Vector3> path, Vector3 center, float radius, float from, float to)
        {
            int steps = Mathf.Max(3, Mathf.CeilToInt(Mathf.Abs(to - from) / 12f));
            for (int i = 0; i <= steps; i++)
            {
                float a = Mathf.Lerp(from, to, i / (float)steps) * Mathf.Deg2Rad;
                path.Add(center + new Vector3(0f, Mathf.Sin(a) * radius, Mathf.Cos(a) * radius));
            }
        }

        /// <summary>Legt schakels op gelijke afstand langs de lijn, om en om een smalle en een brede.</summary>
        static void Links(MeshKit kit, List<Vector3> path)
        {
            var previous = path[0];
            float carried = 0f;
            bool wide = false;
            for (int i = 1; i < path.Count; i++)
            {
                Vector3 a = path[i - 1], b = path[i];
                float length = Vector3.Distance(a, b);
                for (float at = LinkLength - carried; at <= length; at += LinkLength)
                {
                    var point = Vector3.Lerp(a, b, at / length);
                    var gap = (point - previous) * 0.06f;
                    kit.FlatTube(Metal, previous + gap, point - gap, wide ? 0.0033f : 0.0022f, 0.004f, 6);
                    previous = point;
                    wide = !wide;
                }
                carried = Mathf.Repeat(carried + length, LinkLength);
            }
        }

        /// <summary>Houder om elke bidon: twee gebogen armen vanaf de framebuis en een steun onderaan.</summary>
        public static void Cages(MeshKit kit, CyclistGeometry g)
        {
            foreach (var (foot, along, outward) in g.Bottles())
            {
                const float r = CyclistGeometry.BottleRadius + 0.003f;
                Vector3 P(float x, float up, float away) => foot + Vector3.right * x + along * up + outward * away;
                for (int side = -1; side <= 1; side += 2)
                    kit.Curve(Black, new[]
                    {
                        P(0.006f * side, 0.12f, -r), P(r * 0.75f * side, 0.115f, -r * 0.66f), P(r * side, 0.095f, 0f),
                        P(r * 0.72f * side, 0.06f, r * 0.7f), P(0f, 0.04f, r),
                    }, new Vector2(0.0024f, 0.0045f), 8, Vector3.right);
                kit.Curve(Black, new[] { P(0f, 0.12f, -r), P(0f, 0.02f, -r), P(0f, -0.004f, -r * 0.4f), P(0f, -0.004f, r * 0.5f) },
                    new Vector2(0.008f, 0.0022f), 8, Vector3.right);
            }
        }
    }
}
