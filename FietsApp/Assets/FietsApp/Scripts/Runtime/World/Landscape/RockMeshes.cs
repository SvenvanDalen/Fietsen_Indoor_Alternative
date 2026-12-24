using System.Collections.Generic;
using FietsApp.World;
using UnityEngine;

namespace FietsApp
{
    /// <summary>
    /// Rotsblokken: een bol waar vlakke stukken vanaf gehakt zijn en die daarna met ruis verweerd is, zodat ze brede
    /// breukvlakken en ronde randen krijgen. Een paar vormen op drie niveaus van detail; de kleur komt van de rotslaag
    /// van de terreinshader. Rond elk blok liggen wat kleinere stenen.
    /// </summary>
    sealed class RockMeshes
    {
        const int Shapes = 5, Details = 3;
        const float NearDistance = 45f, MiddleDistance = 160f; // m van de weg
        static readonly Color RockLayer = new Color(0f, 1f, 0f, 0f);

        readonly struct Shape
        {
            public readonly Vector3[] Vertices, Normals;
            public readonly int[] Triangles;

            public Shape(Vector3[] vertices, Vector3[] normals, int[] triangles)
            {
                Vertices = vertices;
                Normals = normals;
                Triangles = triangles;
            }
        }

        readonly Shape[,] _shapes = new Shape[Shapes, Details];

        public RockMeshes()
        {
            for (int shape = 0; shape < Shapes; shape++)
            for (int detail = 0; detail < Details; detail++)
                _shapes[shape, detail] = Carve(shape, subdivisions: 3 - detail);
        }

        /// <summary>Voegt het blok van dit item met de stenen eromheen toe; <paramref name="ground"/> geeft de hoogte.</summary>
        public void Add(MeshSink sink, ScatterItem item, HeightGrid ground)
        {
            var random = new System.Random(Mathf.RoundToInt(item.X * 31f) ^ Mathf.RoundToInt(item.Z * 17f));
            float Range(float from, float to) => from + (to - from) * (float)random.NextDouble();

            int detail = item.RoadDistance < NearDistance ? 0 : item.RoadDistance < MiddleDistance ? 1 : 2;
            float pick = Range(0f, 1f), size = (0.45f + 1.9f * pick * pick * pick) * item.Scale; // vooral kleine, soms een joekel
            Place(item.X, item.Z, size, detail);
            if (detail == 2) return;
            int stones = random.Next(2, 7);
            for (int i = 0; i < stones; i++)
            {
                float angle = Range(0f, Mathf.PI * 2f), away = size * Range(1.2f, 3.2f);
                Place(item.X + Mathf.Cos(angle) * away, item.Z + Mathf.Sin(angle) * away, size * Range(0.12f, 0.38f), detail + 1);
            }

            void Place(float x, float z, float radius, int level)
            {
                var stretch = new Vector3(Range(0.9f, 1.4f), Range(0.65f, 0.95f), Range(0.8f, 1.1f)) * radius;
                var pose = Matrix4x4.TRS(new Vector3(x, ground.HeightAt(x, z) + stretch.y * 0.3f, z),
                    Quaternion.Euler(Range(-14f, 14f), Range(0f, 360f), Range(-14f, 14f)), stretch);
                var shape = _shapes[random.Next(Shapes), Mathf.Min(level, Details - 1)];
                var normals = pose.inverse.transpose;
                int first = sink.VertexCount;
                for (int i = 0; i < shape.Vertices.Length; i++)
                    sink.Vertex(pose.MultiplyPoint3x4(shape.Vertices[i]), normals.MultiplyVector(shape.Normals[i]).normalized, RockLayer);
                for (int i = 0; i < shape.Triangles.Length; i += 3)
                    sink.Triangle(first + shape.Triangles[i], first + shape.Triangles[i + 1], first + shape.Triangles[i + 2]);
            }
        }

        static Shape Carve(int seed, int subdivisions)
        {
            var (vertices, triangles) = Sphere(subdivisions);
            var random = new System.Random(500 + seed);
            var noise = new Noise(900 + seed);
            var cuts = new List<Vector4>(); // vlak: normaal en afstand
            for (int i = 0; i < 11; i++)
            {
                var n = new Vector3((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f).normalized;
                cuts.Add(new Vector4(n.x, n.y, n.z, 0.58f + 0.3f * (float)random.NextDouble()));
            }
            for (int i = 0; i < vertices.Length; i++)
            {
                var p = vertices[i];
                foreach (var cut in cuts)
                {
                    var n = new Vector3(cut.x, cut.y, cut.z);
                    float over = Vector3.Dot(p, n) - cut.w;
                    if (over > 0f) p -= n * (over * 0.94f);
                }
                float weather = noise.Fbm(p.x * 1.7f + p.y * 1.1f, p.z * 1.7f - p.y * 1.3f, octaves: 4);
                vertices[i] = p * (1f + 0.13f * weather);
            }

            var normals = new Vector3[vertices.Length];
            for (int i = 0; i < triangles.Length; i += 3)
            {
                int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                var n = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
                normals[a] += n;
                normals[b] += n;
                normals[c] += n;
            }
            for (int i = 0; i < normals.Length; i++) normals[i].Normalize();
            return new Shape(vertices, normals, triangles);
        }

        /// <summary>Bol uit een octaëder, elke ronde in vieren gedeeld; hoekpunten gedeeld.</summary>
        static (Vector3[] vertices, int[] triangles) Sphere(int subdivisions)
        {
            var vertices = new List<Vector3> { Vector3.up, Vector3.forward, Vector3.right, Vector3.back, Vector3.left, Vector3.down };
            var triangles = new List<int> { 0, 1, 2, 0, 2, 3, 0, 3, 4, 0, 4, 1, 5, 2, 1, 5, 3, 2, 5, 4, 3, 5, 1, 4 };
            for (int s = 0; s < subdivisions; s++)
            {
                var middles = new Dictionary<(int, int), int>();
                int Middle(int a, int b)
                {
                    var key = a < b ? (a, b) : (b, a);
                    if (middles.TryGetValue(key, out int index)) return index;
                    vertices.Add((vertices[a] + vertices[b]).normalized);
                    return middles[key] = vertices.Count - 1;
                }
                var finer = new List<int>(triangles.Count * 4);
                for (int i = 0; i < triangles.Count; i += 3)
                {
                    int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2], ab = Middle(a, b), bc = Middle(b, c), ca = Middle(c, a);
                    finer.AddRange(new[] { a, ab, ca, ab, b, bc, ca, bc, c, ab, bc, ca });
                }
                triangles = finer;
            }
            return (vertices.ToArray(), triangles.ToArray());
        }
    }
}
