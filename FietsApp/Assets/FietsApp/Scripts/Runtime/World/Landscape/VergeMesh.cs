using System.Collections.Generic;
using FietsApp.World;
using UnityEngine;

namespace FietsApp
{
    /// <summary>
    /// Berm aan beide kanten van de weg: een randje grind tegen het asfalt, dan de bodem van de plek zelf. De buitenkant
    /// duikt onder het terrein, zodat er geen kier naast de weg zit. Waar de grond wegvalt eindigt de berm op een
    /// stenen keermuur (<see cref="RoadEdges"/>).
    /// </summary>
    sealed class VergeMesh
    {
        const float Coping = 0.35f, CopingHeight = 0.12f; // de rij dekstenen bovenop de muur

        const float DipFrom = 4.5f; // m uit het midden; vlak naast het asfalt blijft de berm vlak

        static readonly Color Gravel = new Color(0f, 0f, 1f, 0f);

        readonly IReadOnlyList<RoutePoint> _road;
        readonly RoadEdges _edges;
        readonly System.Func<Vector3, float, Color> _mix;
        readonly System.Func<float, bool> _bareAt;
        readonly (float offset, float drop, float gravel)[] _steps;

        /// <param name="half">Halve wegbreedte (m).</param>
        /// <param name="mix">Bodemlagen op een plek, gegeven de y van de normaal.</param>
        /// <param name="bareAt">Of de berm op deze wereldhoogte uit grind bestaat.</param>
        public VergeMesh(IReadOnlyList<RoutePoint> road, RoadEdges edges, float half,
            System.Func<Vector3, float, Color> mix, System.Func<float, bool> bareAt)
        {
            _road = road;
            _edges = edges;
            _mix = mix;
            _bareAt = bareAt;
            _steps = new[]
            {
                (half - 0.05f, -0.01f, 0.5f), (half + 0.3f, -0.04f, 0.32f), (half + 0.9f, -0.1f, 0.06f),
                (half + 2.5f, -0.2f, 0f), (half + 5.5f, -0.75f, 0f),
            };
        }

        public void Build(Transform parent, Material verge, Material wall, GeneratedContent generated)
        {
            foreach (bool right in new[] { false, true })
            {
                var ground = generated.Track(Ground(right).ToMesh(right ? "Berm rechts" : "Berm links"));
                generated.NewRenderer(ground.name, parent, ground, verge);
                var stones = Wall(right);
                if (!stones.HasGeometry) continue;
                var mesh = generated.Track(stones.ToMesh(right ? "Keermuur rechts" : "Keermuur links"));
                generated.NewRenderer(mesh.name, parent, mesh, wall);
            }
        }

        MeshSink Ground(bool right)
        {
            var sink = new MeshSink();
            for (int i = 0; i < _road.Count; i++)
            {
                var edge = _edges.At(i, right);
                foreach (var step in _steps)
                {
                    bool cut = edge.HasWall && step.offset > edge.Offset;
                    var position = Place(i, right, cut ? edge.Offset : step.offset, cut ? -0.12f : step.offset > DipFrom ? step.drop - edge.Dip : step.drop);
                    sink.Vertex(position, Vector3.up, Layers(position, step.gravel));
                }
            }
            for (int i = 0; i < _road.Count - 1; i++)
            for (int k = 0; k < _steps.Length - 1; k++)
            {
                int a = i * _steps.Length + k, b = a + _steps.Length;
                Quad(sink, right, a, b, b + 1, a + 1);
            }
            return sink;
        }

        /// <summary>De muur: binnenkant van de dekstenen, bovenkant, en de hoge buitenkant tot in de grond.</summary>
        MeshSink Wall(bool right)
        {
            var sink = new MeshSink();
            for (int i = 0; i < _road.Count - 1; i++)
            {
                RoadEdge a = _edges.At(i, right), b = _edges.At(i + 1, right);
                if (!a.HasWall || !b.HasWall) continue;
                float top = CopingHeight - 0.12f;
                Vector3 outerA = Place(i, right, a.Offset, top), outerB = Place(i + 1, right, b.Offset, top);
                Vector3 innerA = Place(i, right, a.Offset - Coping, top), innerB = Place(i + 1, right, b.Offset - Coping, top);
                Vector3 outwardA = Outward(i, right), outwardB = Outward(i + 1, right);
                var low = Vector3.down * (CopingHeight + 0.1f);
                float s = _road[i].Distance, t = _road[i + 1].Distance;

                Panel(sink, right, innerA + low, innerB + low, innerB, innerA, -outwardA, -outwardB, s, t, 0.05f, 0.2f);
                Panel(sink, right, innerA, innerB, outerB, outerA, Vector3.up, Vector3.up, s, t, 0.04f, 0.26f);
                Vector3 footA = outerA, footB = outerB;
                footA.y = Mathf.Min(a.Foot, outerA.y - 0.3f);
                footB.y = Mathf.Min(b.Foot, outerB.y - 0.3f);
                int v = sink.VertexCount;
                sink.Vertex(outerA, outwardA, Color.white, new Vector4(s, outerA.y));
                sink.Vertex(outerB, outwardB, Color.white, new Vector4(t, outerB.y));
                sink.Vertex(footB, outwardB, Color.white, new Vector4(t, footB.y));
                sink.Vertex(footA, outwardA, Color.white, new Vector4(s, footA.y));
                Quad(sink, right, v, v + 1, v + 2, v + 3);
            }
            return sink;
        }

        static void Panel(MeshSink sink, bool right, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normalA, Vector3 normalB,
            float from, float to, float low, float high)
        {
            int v = sink.VertexCount;
            sink.Vertex(a, normalA, Color.white, new Vector4(from, low));
            sink.Vertex(b, normalB, Color.white, new Vector4(to, low));
            sink.Vertex(c, normalB, Color.white, new Vector4(to, high));
            sink.Vertex(d, normalA, Color.white, new Vector4(from, high));
            Quad(sink, right, v, v + 1, v + 2, v + 3);
        }

        /// <summary>Vierhoek die van buiten gezien aan de rechterkant de goede kant op draait; links gespiegeld.</summary>
        static void Quad(MeshSink sink, bool right, int a, int b, int c, int d)
        {
            if (right) sink.Quad(a, b, c, d);
            else sink.Quad(a, d, c, b);
        }

        Vector3 Place(int i, bool right, float offset, float drop)
        {
            var p = _road[i];
            return new Vector3(p.X, p.Elevation + drop, p.Z) + Outward(i, right) * offset;
        }

        Vector3 Outward(int i, bool right)
        {
            var (x, z) = RoadCurve.RightAt(_road, i);
            return new Vector3(x, 0f, z) * (right ? 1f : -1f);
        }

        Color Layers(Vector3 position, float stones) =>
            Color.Lerp(_mix(position, 1f), Gravel, _bareAt(position.y) ? Mathf.Max(stones, 0.8f) : stones);
    }
}
