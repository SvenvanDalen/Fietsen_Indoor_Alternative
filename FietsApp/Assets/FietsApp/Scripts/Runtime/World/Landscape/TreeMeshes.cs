using FietsApp.World;
using UnityEngine;

namespace FietsApp
{
    /// <summary>
    /// Bouwt lichte boommodellen: een stam en vlakken met takken of bladtrossen uit <see cref="TreeAtlas"/>. De normalen
    /// wijzen uit de kruin naar buiten, zodat de losse vlakken samen als één volle boom belicht worden. Vertexkleur:
    /// r = hoeveel daglicht er komt (binnenin donkerder), g = hoe ver het punt meewaait, b = verschil per tak.
    /// </summary>
    public static class TreeMeshes
    {
        /// <summary>Hoogte (m) van elk model bij schaal 1, in de volgorde van <see cref="TreeSpecies"/>.</summary>
        public static readonly float[] Heights = { 14f, 16f, 10f, 13f };

        /// <summary>Het model van een soort; altijd hetzelfde, want de toeval-reeks begint steeds gelijk.</summary>
        public static Mesh Tree(TreeSpecies species)
        {
            var builder = new Builder(71 + (int)species);
            float height = Heights[(int)species];
            switch (species)
            {
                case TreeSpecies.Fir: builder.Fir(height, crownRadius: 3f, crownFrom: 0.08f, branchesPerWhorl: 6); break;
                case TreeSpecies.SlenderFir: builder.Fir(height, crownRadius: 2.2f, crownFrom: 0.2f, branchesPerWhorl: 5); break;
                case TreeSpecies.Broadleaf: builder.Broadleaf(height, new Vector3(4f, 3.4f, 4f), trunkRadius: 0.24f, clumps: 170); break;
                default: builder.Broadleaf(height, new Vector3(2.9f, 4.8f, 2.9f), trunkRadius: 0.22f, clumps: 170); break;
            }
            return builder.ToMesh(species.ToString());
        }

        /// <summary>Struik van ongeveer 1,6 m hoog, zonder stam.</summary>
        public static Mesh Bush()
        {
            var builder = new Builder(97);
            builder.Crown(new Vector3(0f, 0.65f, 0f), new Vector3(1.15f, 0.85f, 1.15f), clumps: 26, clumpSize: 1.05f);
            return builder.ToMesh("Struik");
        }

        sealed class Builder
        {
            readonly MeshSink _sink = new MeshSink();
            readonly System.Random _random;

            public Builder(int seed) => _random = new System.Random(seed);

            public Mesh ToMesh(string name) => _sink.ToMesh(name);

            float Range(float from, float to) => from + (to - from) * (float)_random.NextDouble();

            /// <summary>Den: kransen van doorhangende takken, onder lang en naar de top steeds korter en steiler omhoog.</summary>
            public void Fir(float height, float crownRadius, float crownFrom, int branchesPerWhorl)
            {
                Trunk(new Vector3(0f, -0.6f, 0f), new Vector3(0f, height * 0.97f, 0f), 0.2f + height * 0.004f, 0.02f, TreeAtlas.FirBark, 5);
                const int whorls = 30;
                for (int w = 0; w < whorls; w++)
                {
                    float t = w / (whorls - 1f);
                    float y = Mathf.Lerp(height * crownFrom, height * 0.97f, Mathf.Pow(t, 0.92f));
                    float reach = crownRadius * Mathf.Pow(1f - t, 0.8f) + 0.35f;
                    if (w < 3) reach *= 0.75f + 0.08f * w; // onderste takken krijgen te weinig licht
                    int count = t > 0.85f ? branchesPerWhorl - 1 : branchesPerWhorl;
                    float start = Range(0f, 360f);
                    for (int b = 0; b < count; b++)
                    {
                        float yaw = start + b * 360f / count + Range(-14f, 14f);
                        float rise = Mathf.Lerp(-16f, 42f, t * t) + Range(-7f, 7f);
                        FirBranch(new Vector3(0f, y + Range(-0.15f, 0.15f), 0f), yaw, rise, reach * Range(0.82f, 1.12f), Mathf.Lerp(0.5f, 0.85f, t), height);
                    }
                }
            }

            /// <summary>
            /// Eén tak: twee stukken in de lengte (de punt hangt door) en in het midden gevouwen, zodat hij ook van
            /// opzij vlees op de botten heeft.
            /// </summary>
            void FirBranch(Vector3 root, float yaw, float rise, float length, float light, float height)
            {
                var cell = TreeAtlas.FirBranch[_random.Next(2)];
                var turn = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(-rise, 0f, 0f) * Quaternion.Euler(0f, 0f, Range(-22f, 22f));
                float half = length * 0.3f, fold = half * 0.55f, droop = length * 0.13f, tint = Range(0f, 1f);
                bool flip = _random.Next(2) == 0;
                int first = _sink.VertexCount;
                for (int i = 0; i <= 2; i++)
                for (int j = -1; j <= 1; j++)
                {
                    float along = i / 2f;
                    var local = new Vector3(j * half, -Mathf.Abs(j) * fold * (0.4f + 0.6f * along) - droop * along * along * 2f, along * length);
                    var p = root + turn * local;
                    // Naar buiten en wat omhoog, alsof het oppervlak van de kegelvormige kruin belicht wordt.
                    // Deels ook het vlak zelf, zodat takken onderling verschillen.
                    var normal = (new Vector3(p.x, 0.45f * length + 0.35f * (p.y - root.y), p.z).normalized + turn * Vector3.up * 0.5f).normalized;
                    float across = (flip ? -j : j) * 0.5f + 0.5f;
                    _sink.Vertex(p, normal, new Color(Mathf.Lerp(light * 0.25f, 1f, along * along), along * p.y / height, tint),
                        new Vector4(cell.x + cell.width * along, cell.y + cell.height * across, 0f, 0f));
                }
                for (int i = 0; i < 2; i++)
                for (int j = 0; j < 2; j++)
                {
                    int a = first + i * 3 + j;
                    _sink.Quad(a, a + 3, a + 4, a + 1);
                }
            }

            public void Broadleaf(float height, Vector3 radii, float trunkRadius, int clumps)
            {
                var center = new Vector3(0f, height - radii.y * 0.95f, 0f);
                var fork = new Vector3(Range(-0.2f, 0.2f), center.y - radii.y * 0.55f, Range(-0.2f, 0.2f));
                Trunk(new Vector3(0f, -0.6f, 0f), fork, trunkRadius, trunkRadius * 0.7f, TreeAtlas.LeafBark, 4);
                for (int i = 0; i < 6; i++) // dikke takken de kruin in
                {
                    var direction = Quaternion.Euler(0f, i * 60f + Range(-20f, 20f), 0f) * new Vector3(0f, Range(0.7f, 1.3f), 1f).normalized;
                    Trunk(fork, fork + Vector3.Scale(direction, radii) * Range(0.75f, 0.95f), trunkRadius * 0.5f, 0.03f, TreeAtlas.LeafBark, 2);
                }
                Crown(center, radii, clumps, clumpSize: 1.75f);
            }

            /// <summary>Kruin van bladtrossen: de meeste aan de buitenkant, in bobbels, elk vlak losjes naar buiten gekeerd.</summary>
            public void Crown(Vector3 center, Vector3 radii, int clumps, float clumpSize)
            {
                var lobes = new Vector3[7];
                for (int i = 0; i < lobes.Length; i++)
                    lobes[i] = Vector3.Scale(OnSphere(i, lobes.Length), new Vector3(0.45f, 0.45f, 0.45f));
                for (int i = 0; i < clumps; i++)
                {
                    var offset = lobes[i % lobes.Length] + OnSphere(i, clumps) * (0.55f * Mathf.Pow(Range(0.2f, 1f), 0.4f));
                    var p = center + Vector3.Scale(offset, radii);
                    if (p.y < 0.2f) p.y = 0.2f;
                    var outward = new Vector3(offset.x, offset.y + 0.12f, offset.z).normalized;
                    var facing = Quaternion.LookRotation((outward + new Vector3(Range(-0.7f, 0.7f), Range(-0.6f, 0.6f), Range(-0.7f, 0.7f))).normalized)
                                 * Quaternion.Euler(0f, 0f, Range(0f, 360f));
                    float depth = Mathf.Clamp01(offset.magnitude), low = Mathf.InverseLerp(-1f, 0.6f, offset.y);
                    float light = Mathf.Lerp(0.15f, 1f, depth * depth) * Mathf.Lerp(0.45f, 1f, low);
                    Clump(p, facing, clumpSize * Range(0.75f, 1.15f), outward, light);
                }
            }

            void Clump(Vector3 center, Quaternion facing, float size, Vector3 outward, float light)
            {
                var cell = TreeAtlas.LeafClump[_random.Next(2)];
                float tint = Range(0f, 1f);
                var face = facing * Vector3.forward;
                int first = _sink.VertexCount;
                for (int j = 0; j <= 1; j++)
                for (int i = 0; i <= 1; i++)
                {
                    var corner = facing * new Vector3((i - 0.5f) * size, (j - 0.5f) * size, 0f);
                    // Binnen een tros bolt de normaal nog wat, zodat hij niet als een plat vlak oplicht.
                    _sink.Vertex(center + corner, (outward + corner / size + face * 0.55f).normalized, new Color(light, 0.6f, tint),
                        new Vector4(cell.x + cell.width * i, cell.y + cell.height * j, 0f, 0f));
                }
                _sink.Quad(first, first + 1, first + 3, first + 2);
            }

            void Trunk(Vector3 from, Vector3 to, float radiusFrom, float radiusTo, Rect bark, int segments)
            {
                const int sides = 7;
                var rotation = Quaternion.FromToRotation(Vector3.up, to - from);
                int first = _sink.VertexCount;
                for (int s = 0; s <= segments; s++)
                {
                    float t = s / (float)segments, radius = Mathf.Lerp(radiusFrom, radiusTo, t);
                    var center = Vector3.Lerp(from, to, t);
                    for (int i = 0; i <= sides; i++)
                    {
                        float angle = i * Mathf.PI * 2f / sides;
                        var normal = rotation * new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                        // De schors ligt in een atlas en kan niet doortegelen; daarom om en om gespiegeld.
                        var uv = new Vector4(bark.x + bark.width * i / sides, bark.y + bark.height * (s & 1), 0f, 0f);
                        _sink.Vertex(center + normal * radius, normal, new Color(0.75f, 0f, 0.5f), uv);
                    }
                }
                for (int s = 0; s < segments; s++)
                for (int i = 0; i < sides; i++)
                {
                    int a = first + s * (sides + 1) + i;
                    _sink.Quad(a, a + 1, a + sides + 2, a + sides + 1);
                }
            }

            /// <summary>Punten gelijk verdeeld over een bol (gulden hoek).</summary>
            static Vector3 OnSphere(int i, int count)
            {
                float y = 1f - 2f * (i + 0.5f) / count, r = Mathf.Sqrt(1f - y * y), a = i * 2.39996f;
                return new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
            }
        }
    }
}
