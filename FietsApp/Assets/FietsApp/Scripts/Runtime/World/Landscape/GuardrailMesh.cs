using System.Collections.Generic;
using FietsApp.World;
using UnityEngine;

namespace FietsApp
{
    /// <summary>Stalen vangrails (de bekende W-vorm op palen) voor de stukken uit <see cref="Guardrails"/>.</summary>
    static class GuardrailMesh
    {
        const float PostSpacing = 4f, ChunkLength = 240f, EndSlope = 8f; // m; de uiteinden zakken schuin de grond in
        const float VergeDrop = 0.1f;

        // Doorsnede van de plank: (naar de weg toe, hoogte). Van boven naar onder.
        static readonly Vector2[] Profile =
        {
            new Vector2(0f, 0.75f), new Vector2(0.08f, 0.70f), new Vector2(0.08f, 0.65f), new Vector2(0.01f, 0.60f),
            new Vector2(0.08f, 0.55f), new Vector2(0.08f, 0.50f), new Vector2(0f, 0.45f),
        };

        public static void Build(Route route, IEnumerable<GuardrailSection> sections, Transform parent, Material material, GeneratedContent generated)
        {
            foreach (var section in sections)
                for (float from = section.From; from < section.To; from += ChunkLength)
                {
                    var sink = new MeshSink();
                    Rail(sink, route, section, from, Mathf.Min(from + ChunkLength, section.To));
                    var mesh = generated.Track(sink.ToMesh($"Vangrail {from:0}"));
                    generated.NewRenderer(mesh.name, parent, mesh, material);
                }
        }

        static void Rail(MeshSink sink, Route route, GuardrailSection section, float from, float to)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt((to - from) / PostSpacing));
            int previous = -1;
            for (int i = 0; i <= steps; i++)
            {
                float d = Mathf.Lerp(from, to, i / (float)steps);
                var s = route.Sample(d);
                float side = section.Right ? 1f : -1f;
                // Gemiddelde richting van vlak voor en na dit punt, zodat de plank in bochten netjes aansluit.
                var a = route.Sample(Mathf.Max(0f, d - 5f));
                var b = route.Sample(Mathf.Min(route.Length, d + 5f));
                var forward = new Vector3(b.X - a.X, 0f, b.Z - a.Z).normalized;
                var outward = new Vector3(forward.z, 0f, -forward.x) * side;
                float sink01 = Mathf.Clamp01(Mathf.Min(d - section.From, section.To - d) / EndSlope);
                var foot = new Vector3(s.X, s.Elevation - VergeDrop, s.Z) + outward * Guardrails.Offset + Vector3.down * (0.75f * (1f - sink01));

                int ring = sink.VertexCount;
                for (int k = 0; k < Profile.Length; k++)
                {
                    var tangent = Profile[Mathf.Min(k + 1, Profile.Length - 1)] - Profile[Mathf.Max(k - 1, 0)];
                    var normal = (-outward * -tangent.y + Vector3.up * tangent.x).normalized;
                    sink.Vertex(foot - outward * Profile[k].x + Vector3.up * Profile[k].y, normal, Color.white);
                }
                if (previous >= 0)
                    for (int k = 0; k < Profile.Length - 1; k++)
                        sink.Quad(previous + k, ring + k, ring + k + 1, previous + k + 1); // materiaal is tweezijdig
                previous = ring;
                Post(sink, foot + outward * 0.05f, forward, outward);
            }
        }

        static void Post(MeshSink sink, Vector3 foot, Vector3 forward, Vector3 outward)
        {
            var corners = new[] { (-1f, -1f), (1f, -1f), (1f, 1f), (-1f, 1f) };
            for (int i = 0; i < 4; i++)
            {
                var (f0, o0) = corners[i];
                var (f1, o1) = corners[(i + 1) % 4];
                Vector3 p = foot + forward * (f0 * 0.05f) + outward * (o0 * 0.04f), q = foot + forward * (f1 * 0.05f) + outward * (o1 * 0.04f);
                var normal = Vector3.Cross(Vector3.up, q - p).normalized;
                var top = Vector3.up * 0.7f;
                var bottom = Vector3.down * 0.8f;
                sink.Quad(sink.Vertex(p + bottom, normal, Color.white), sink.Vertex(p + top, normal, Color.white),
                    sink.Vertex(q + top, normal, Color.white), sink.Vertex(q + bottom, normal, Color.white));
            }
        }
    }
}
