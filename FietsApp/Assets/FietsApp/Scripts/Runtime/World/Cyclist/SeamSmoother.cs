using System.Collections.Generic;
using UnityEngine;

namespace FietsApp
{
    /// <summary>
    /// Trekt kleurgrenzen strak. Elke driehoek heeft één kleur, dus een grens volgt de cellen van het rooster in
    /// traptreden. De hoekpunten op zo'n grens schuiven langs het oppervlak naar het midden tussen hun buren op de
    /// grens, tot er een vloeiende lijn staat; de vorm zelf verandert niet.
    /// </summary>
    public static class SeamSmoother
    {
        const int Rounds = 12;

        public static void Smooth(MeshData mesh)
        {
            var neighbours = SeamNeighbours(mesh);
            var next = new Dictionary<int, Vector3>(neighbours.Count);
            for (int round = 0; round < Rounds; round++)
            {
                next.Clear();
                foreach (var (vertex, pair) in neighbours)
                {
                    if (pair.Count != 2) continue; // eind of kruispunt van grenzen blijft staan
                    var p = mesh.Vertices[vertex];
                    var pull = (mesh.Vertices[pair[0]] + mesh.Vertices[pair[1]]) * 0.5f - p;
                    next[vertex] = p + Vector3.ProjectOnPlane(pull, mesh.Normals[vertex]) * 0.5f;
                }
                foreach (var (vertex, position) in next) mesh.Vertices[vertex] = position;
            }
        }

        /// <summary>Per hoekpunt op een kleurgrens de hoekpunten waarmee het langs die grens verbonden is.</summary>
        static Dictionary<int, List<int>> SeamNeighbours(MeshData mesh)
        {
            var slotOfEdge = new Dictionary<(int, int), int>();
            var seam = new Dictionary<int, List<int>>();
            void Link(int a, int b)
            {
                if (!seam.TryGetValue(a, out var list)) seam[a] = list = new List<int>(2);
                if (!list.Contains(b)) list.Add(b);
            }
            for (int slot = 0; slot < mesh.Triangles.Length; slot++)
            {
                var triangles = mesh.Triangles[slot];
                for (int i = 0; i < triangles.Length; i++)
                {
                    int a = triangles[i], b = triangles[i % 3 == 2 ? i - 2 : i + 1];
                    var edge = a < b ? (a, b) : (b, a);
                    if (!slotOfEdge.TryGetValue(edge, out int other)) slotOfEdge[edge] = slot;
                    else if (other != slot)
                    {
                        Link(a, b);
                        Link(b, a);
                    }
                }
            }
            return seam;
        }
    }
}
