using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FietsApp
{
    /// <summary>Verzamelt hoekpunten en driehoeken met gedeelde punten en maakt er één mesh van.</summary>
    sealed class MeshSink
    {
        readonly List<Vector3> _vertices = new List<Vector3>();
        readonly List<Vector3> _normals = new List<Vector3>();
        readonly List<Color> _colors = new List<Color>();
        readonly List<Vector4> _uvs = new List<Vector4>();
        readonly List<Vector4> _uvs2 = new List<Vector4>();
        readonly List<int> _triangles = new List<int>();

        public int VertexCount => _vertices.Count;
        public bool HasGeometry => _triangles.Count > 0;

        public int Vertex(Vector3 position, Vector3 normal, Color color, Vector4 uv = default)
        {
            _vertices.Add(position);
            _normals.Add(normal);
            _colors.Add(color);
            _uvs.Add(uv);
            return _vertices.Count - 1;
        }

        /// <summary>Tweede stel UV's; geef het dan bij elk hoekpunt mee.</summary>
        public void Uv2(Vector4 uv) => _uvs2.Add(uv);

        public void Triangle(int a, int b, int c)
        {
            _triangles.Add(a);
            _triangles.Add(b);
            _triangles.Add(c);
        }

        public void Quad(int a, int b, int c, int d)
        {
            Triangle(a, b, c);
            Triangle(a, c, d);
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name };
            if (_vertices.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(_vertices);
            mesh.SetNormals(_normals);
            mesh.SetColors(_colors);
            mesh.SetUVs(0, _uvs);
            if (_uvs2.Count == _vertices.Count) mesh.SetUVs(1, _uvs2);
            mesh.SetTriangles(_triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
