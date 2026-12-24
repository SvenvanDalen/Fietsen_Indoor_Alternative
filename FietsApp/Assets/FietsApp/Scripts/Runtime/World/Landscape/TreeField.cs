using System;
using System.Collections.Generic;
using FietsApp.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace FietsApp
{
    /// <summary>
    /// Tekent alle bomen en struiken. Dichtbij het echte model (instancing, met schaduw), verder weg per boom één vlak met
    /// een plaatje van datzelfde model, dat naar de camera draait. De shaders laten beide tussen
    /// <see cref="FadeStart"/> en <see cref="FadeEnd"/> in elkaar overlopen, dus niets springt.
    /// </summary>
    sealed class TreeField : IDisposable
    {
        public const float FadeStart = 100f, FadeEnd = 113f;

        const float CellSize = 40f, ImpostorChunk = 320f;
        const int BatchSize = 500; // onder de grens van 1023 per keer
        const int BushModel = 4;
        static readonly int FadeId = Shader.PropertyToID("_BoomOvergang");

        readonly struct Cell
        {
            public readonly Bounds Bounds;
            public readonly List<Matrix4x4>[] Trees;

            public Cell(Bounds bounds, List<Matrix4x4>[] trees)
            {
                Bounds = bounds;
                Trees = trees;
            }
        }

        readonly Mesh[] _models;
        readonly Material _material;
        readonly List<Cell> _cells = new List<Cell>();
        readonly List<Matrix4x4>[] _visible = new List<Matrix4x4>[BushModel + 1];
        readonly Plane[] _frustum = new Plane[6];

        public TreeField(IReadOnlyList<ScatterItem> items, Material material, Material impostorMaterial, GeneratedContent generated, Transform parent)
        {
            _material = material;
            _models = new Mesh[BushModel + 1];
            for (int i = 0; i < BushModel; i++) _models[i] = generated.Track(TreeMeshes.Tree((TreeSpecies)i));
            _models[BushModel] = generated.Track(TreeMeshes.Bush());
            for (int i = 0; i < _visible.Length; i++) _visible[i] = new List<Matrix4x4>();

            Shader.SetGlobalVector(FadeId, new Vector4(FadeStart, FadeEnd));
            BuildCells(items);
            BuildImpostors(items, impostorMaterial, generated, parent);
            RenderPipelineManager.beginCameraRendering += Draw;
        }

        public void Dispose() => RenderPipelineManager.beginCameraRendering -= Draw;

        void BuildCells(IReadOnlyList<ScatterItem> items)
        {
            var cells = new Dictionary<Vector2Int, Cell>();
            foreach (var item in items)
            {
                if (item.Kind == ScatterKind.Rock) continue;
                var position = new Vector3(item.X, item.Y, item.Z);
                var key = new Vector2Int(Mathf.FloorToInt(item.X / CellSize), Mathf.FloorToInt(item.Z / CellSize));
                var around = new Bounds(position + Vector3.up * 8f, new Vector3(10f, 24f, 10f));
                if (cells.TryGetValue(key, out var cell)) around.Encapsulate(cell.Bounds);
                var trees = cell.Trees ?? new List<Matrix4x4>[BushModel + 1];
                int model = item.Kind == ScatterKind.Bush ? BushModel : (int)item.Species;
                (trees[model] ??= new List<Matrix4x4>()).Add(
                    Matrix4x4.TRS(position, Quaternion.Euler(0f, item.RotationDegrees, 0f), Vector3.one * item.Scale));
                cells[key] = new Cell(around, trees);
            }
            _cells.AddRange(cells.Values);
        }

        /// <summary>Per stuk landschap één mesh met een vierkant per boom; de shader zet het rechtop naar de camera.</summary>
        void BuildImpostors(IReadOnlyList<ScatterItem> items, Material material, GeneratedContent generated, Transform parent)
        {
            var chunks = new Dictionary<Vector2Int, MeshSink>();
            foreach (var item in items)
            {
                if (item.Kind != ScatterKind.Tree) continue; // struiken zijn op die afstand niet te zien
                var key = new Vector2Int(Mathf.FloorToInt(item.X / ImpostorChunk), Mathf.FloorToInt(item.Z / ImpostorChunk));
                if (!chunks.TryGetValue(key, out var sink)) chunks[key] = sink = new MeshSink();
                float size = TreeMeshes.Heights[(int)item.Species] * item.Scale;
                var foot = new Vector3(item.X, item.Y, item.Z);
                int first = sink.VertexCount;
                for (int j = 0; j <= 1; j++)
                for (int i = 0; i <= 1; i++)
                    sink.Vertex(foot, Vector3.up, Color.white, new Vector4(i, j, (int)item.Species, size));
                sink.Quad(first, first + 1, first + 3, first + 2);
            }
            foreach (var chunk in chunks)
            {
                var mesh = generated.Track(chunk.Value.ToMesh($"Verre bomen {chunk.Key}"));
                var bounds = mesh.bounds;
                bounds.Expand(new Vector3(20f, 44f, 20f)); // de shader maakt de vlakken pas groot
                mesh.bounds = bounds;
                generated.NewRenderer(mesh.name, parent, mesh, material).shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        /// <summary>Kiest per camera de modellen dichtbij; ook wat net buiten beeld staat, want de schaduw valt er wel in.</summary>
        void Draw(ScriptableRenderContext context, Camera camera)
        {
            if (_material == null || camera.cameraType == CameraType.Preview) return;
            foreach (var list in _visible) list.Clear();
            GeometryUtility.CalculateFrustumPlanes(camera, _frustum);
            for (int i = 0; i < 6; i++) _frustum[i].distance += 15f;
            var eye = camera.transform.position;
            foreach (var cell in _cells)
            {
                if (cell.Bounds.SqrDistance(eye) > FadeEnd * FadeEnd || !GeometryUtility.TestPlanesAABB(_frustum, cell.Bounds)) continue;
                for (int m = 0; m < cell.Trees.Length; m++)
                    if (cell.Trees[m] != null) _visible[m].AddRange(cell.Trees[m]);
            }

            var parameters = new RenderParams(_material)
            {
                camera = camera,
                shadowCastingMode = ShadowCastingMode.On,
                receiveShadows = true,
                worldBounds = new Bounds(eye, Vector3.one * (2f * FadeEnd + 100f)),
            };
            for (int m = 0; m < _visible.Length; m++)
                for (int start = 0; start < _visible[m].Count; start += BatchSize)
                    Graphics.RenderMeshInstanced(parameters, _models[m], 0, _visible[m], Mathf.Min(BatchSize, _visible[m].Count - start), start);
        }
    }
}
