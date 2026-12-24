using System.Collections.Generic;
using FietsApp.Climbs;
using FietsApp.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace FietsApp
{
    /// <summary>
    /// Bouwt het landschap rond de route (story 3.2): terrein, bomen, rotsen, vangrails en de bergen tot de horizon. Het terrein is glad belicht en mengt
    /// gras, rots, kale grond en bosbodem met zachte overgangen (<see cref="TerrainBlend"/>, shader FietsApp/Terrein).
    /// Alles in stukken (chunks), zodat Unity wat buiten beeld valt niet tekent. Ook zichtbaar in de bewerkmodus, zonder in de scène te worden opgeslagen.
    /// </summary>
    [ExecuteAlways]
    public sealed class TerrainView : MonoBehaviour
    {
        [SerializeField] RouteView routeView;
        [Tooltip("Materiaal met de shader FietsApp/Terrein; de bodemlagen komen uit de vertexkleur.")]
        [SerializeField] Material terrainMaterial;
        [Tooltip("Bomen en struiken dichtbij (shader FietsApp/Boom).")]
        [SerializeField] Material treeMaterial;
        [Tooltip("Plaatjes van dezelfde bomen verder weg (shader FietsApp/BoomVer).")]
        [SerializeField] Material treeImpostorMaterial;
        [SerializeField] Material stoneMaterial;
        [Tooltip("Rotsen op een kale top, zoals de witte kalksteen van de Ventoux.")]
        [SerializeField] Material paleStoneMaterial;
        [SerializeField] Material guardrailMaterial;
        [Tooltip("Keermuren onder de weg (shader FietsApp/Stenen).")]
        [SerializeField] Material wallMaterial;
        [SerializeField] int seed = 42;

        const int ChunkCells = 32;
        const float FarChunkDistance = 200f; // m van de weg; verder weg grovere driehoeken
        const int FarStep = 4;
        const float SkirtDepth = 25f;
        static readonly Color SkirtMix = new Color(0f, 1f, 0f, 0f); // rots

        readonly TerrainSettings _settings = new TerrainSettings();
        readonly GeneratedContent _generated = new GeneratedContent();
        TerrainBlend _blend;
        TreeField _trees;

        void OnEnable()
        {
            if (routeView == null) routeView = FindAnyObjectByType<RouteView>();
            if (routeView == null) return;
            routeView.ClimbChanged += Rebuild;
            Build();
        }

        void OnDisable()
        {
            if (routeView != null) routeView.ClimbChanged -= Rebuild;
            Clear();
        }

        void Clear()
        {
            _trees?.Dispose();
            _trees = null;
            _generated.DestroyAll();
        }

        void Rebuild()
        {
            Clear();
            Build();
        }

        void Build()
        {
            var climb = routeView.Climb;
            _blend = GroundLayers.For(routeView, _settings, seed);

            float t0 = Time.realtimeSinceStartup;
            var grid = TerrainHeights.Generate(routeView.Route, _settings, routeView.NaturalHeights);
            var items = Scatter.Place(routeView.Route, grid, _settings);
            float t1 = Time.realtimeSinceStartup;

            BuildTerrain(grid);
            BuildVerges(grid);
            BuildRocks(grid, items, climb != null && climb.AboveTreeLine == Ground.Bare);
            _trees = new TreeField(items, treeMaterial, treeImpostorMaterial, _generated, _generated.NewObject("Verre bomen", transform).transform);
            GuardrailMesh.Build(routeView.Route, Guardrails.Place(routeView.Route, grid, routeView.ClimbEnd),
                _generated.NewObject("Vangrails", transform).transform, guardrailMaterial, _generated);
            var horizon = new HorizonHeights(grid, routeView.Route, routeView.FarHeights, seed);
            new HorizonMesh(grid, horizon, Mix).Build(_generated.NewObject("Horizon", transform).transform, terrainMaterial, _generated);
            Debug.Log($"Terrein: {grid.CountX}×{grid.CountZ} punten, {items.Count} bomen, struiken en rotsen; " +
                      $"berekenen {(t1 - t0) * 1000f:0} ms, meshes {(Time.realtimeSinceStartup - t1) * 1000f:0} ms");
        }

        void BuildVerges(HeightGrid grid)
        {
            var climb = routeView.Climb;
            float gravelFrom = climb != null && climb.GravelVergeAboveTreeLine ? climb.TreeLine : float.MaxValue;
            var edges = new RoadEdges(routeView.Route, routeView.RoadPoints, grid);
            new VergeMesh(routeView.RoadPoints, edges, routeView.HalfRoadWidth, Mix, y => routeView.RealElevation(y) > gravelFrom)
                .Build(_generated.NewObject("Berm", transform).transform, terrainMaterial, wallMaterial, _generated);
        }

        void BuildTerrain(HeightGrid grid)
        {
            var root = _generated.NewObject("Terrein", transform).transform;

            for (int cz = 0; cz < grid.CountZ - 1; cz += ChunkCells)
            for (int cx = 0; cx < grid.CountX - 1; cx += ChunkCells)
            {
                int maxX = Mathf.Min(cx + ChunkCells, grid.CountX - 1), maxZ = Mathf.Min(cz + ChunkCells, grid.CountZ - 1);

                // Ver van de weg ziet niemand detail: daar driehoeken van FarStep cellen.
                float nearest = float.MaxValue;
                for (int z = cz; z <= maxZ; z++)
                for (int x = cx; x <= maxX; x++)
                    nearest = Mathf.Min(nearest, grid.RoadDistance(x, z));
                int step = nearest > FarChunkDistance ? FarStep : 1;

                var xs = Steps(cx, maxX, step);
                var zs = Steps(cz, maxZ, step);
                var vertices = new List<Vector3>();
                var normals = new List<Vector3>();
                var colors = new List<Color>();
                var triangles = new List<int>();

                // Gedeelde hoekpunten: de normaal komt uit het hoogteraster, dus glad over de driehoeken heen.
                foreach (int z in zs)
                foreach (int x in xs)
                {
                    var corner = Corner(grid, x, z);
                    var normal = GridNormal(grid, x, z, step);
                    vertices.Add(corner);
                    normals.Add(normal);
                    colors.Add(Mix(corner, normal.y));
                }

                int row = xs.Count;
                for (int j = 0; j < zs.Count - 1; j++)
                for (int i = 0; i < row - 1; i++)
                {
                    int a = j * row + i, b = a + row, c = b + 1, d = a + 1;
                    if (HeightGrid.DiagonalFromCorner(xs[i], zs[j])) triangles.AddRange(new[] { a, b, c, a, c, d });
                    else triangles.AddRange(new[] { a, b, d, b, c, d });
                }
                AddSkirts(grid, xs, zs, vertices, normals, colors, triangles);

                var mesh = _generated.Track(new Mesh { name = $"Terrein {cx},{cz}", indexFormat = IndexFormat.UInt32 });
                mesh.SetVertices(vertices);
                mesh.SetNormals(normals);
                mesh.SetColors(colors);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
                _generated.NewRenderer(mesh.name, root, mesh, terrainMaterial);
            }
        }

        /// <summary>Rasterpunten van <paramref name="from"/> tot en met <paramref name="to"/> om de <paramref name="step"/>.</summary>
        static List<int> Steps(int from, int to, int step)
        {
            var list = new List<int>();
            for (int i = from; i < to; i += step) list.Add(i);
            list.Add(to);
            return list;
        }

        /// <summary>Gladde normaal uit de hoogteverschillen met de buren op <paramref name="step"/> cellen afstand.</summary>
        static Vector3 GridNormal(HeightGrid grid, int x, int z, int step)
        {
            int x0 = Mathf.Max(x - step, 0), x1 = Mathf.Min(x + step, grid.CountX - 1);
            int z0 = Mathf.Max(z - step, 0), z1 = Mathf.Min(z + step, grid.CountZ - 1);
            float dhdx = (grid[x1, z] - grid[x0, z]) / ((x1 - x0) * grid.CellSize);
            float dhdz = (grid[x, z1] - grid[x, z0]) / ((z1 - z0) * grid.CellSize);
            return new Vector3(-dhdx, 1f, -dhdz).normalized;
        }

        /// <summary>De bodemmenging als vertexkleur: r gras, g rots, b kale grond, a bosbodem.</summary>
        Color Mix(Vector3 position, float normalY) => GroundLayers.Weights(_blend, position, normalY);

        /// <summary>
        /// Verticale rand ("rok") langs de vier zijden van een stuk, naar beneden. Waar een grof en een fijn stuk
        /// aan elkaar grenzen kloppen de randhoogtes niet precies; de rok verbergt de naad. Beide kanten zichtbaar.
        /// </summary>
        static void AddSkirts(HeightGrid grid, List<int> xs, List<int> zs,
            List<Vector3> vertices, List<Vector3> normals, List<Color> colors, List<int> triangles)
        {
            void Edge(int x0, int z0, int x1, int z1)
            {
                Vector3 p = Corner(grid, x0, z0), q = Corner(grid, x1, z1);
                Vector3 pd = p + Vector3.down * SkirtDepth, qd = q + Vector3.down * SkirtDepth;
                Vector3 n = Vector3.Cross(q - p, Vector3.down).normalized;
                foreach (var (v0, v1, v2, normal) in new[] { (p, q, qd, n), (p, qd, pd, n), (p, qd, q, -n), (p, pd, qd, -n) })
                {
                    int i = vertices.Count;
                    vertices.Add(v0); vertices.Add(v1); vertices.Add(v2);
                    normals.Add(normal); normals.Add(normal); normals.Add(normal);
                    colors.Add(SkirtMix); colors.Add(SkirtMix); colors.Add(SkirtMix);
                    triangles.Add(i); triangles.Add(i + 1); triangles.Add(i + 2);
                }
            }

            int minX = xs[0], maxX = xs[xs.Count - 1], minZ = zs[0], maxZ = zs[zs.Count - 1];
            for (int i = 0; i < xs.Count - 1; i++)
            {
                Edge(xs[i], minZ, xs[i + 1], minZ);
                Edge(xs[i], maxZ, xs[i + 1], maxZ);
            }
            for (int j = 0; j < zs.Count - 1; j++)
            {
                Edge(minX, zs[j], minX, zs[j + 1]);
                Edge(maxX, zs[j], maxX, zs[j + 1]);
            }
        }

        static Vector3 Corner(HeightGrid grid, int x, int z) =>
            new Vector3(grid.MinX + x * grid.CellSize, grid[x, z], grid.MinZ + z * grid.CellSize);

        /// <summary>Per stuk landschap één mesh met rotsen; boven een kale boomgrens in de kleur van de kalksteen.</summary>
        void BuildRocks(HeightGrid grid, List<ScatterItem> items, bool paleAboveTreeLine)
        {
            var root = _generated.NewObject("Rotsen", transform).transform;
            var biome = new Biome(_settings);
            var rocks = new RockMeshes();
            float chunkSize = ChunkCells * grid.CellSize;
            var groups = new Dictionary<(Vector2Int chunk, bool pale), MeshSink>();
            foreach (var item in items)
            {
                if (item.Kind != ScatterKind.Rock) continue;
                var chunk = new Vector2Int(Mathf.FloorToInt((item.X - grid.MinX) / chunkSize), Mathf.FloorToInt((item.Z - grid.MinZ) / chunkSize));
                var key = (chunk, paleAboveTreeLine && biome.IsAboveTreeLine(item.X, item.Z, item.Y));
                if (!groups.TryGetValue(key, out var sink)) groups[key] = sink = new MeshSink();
                rocks.Add(sink, item, grid);
            }
            foreach (var group in groups)
            {
                var mesh = _generated.Track(group.Value.ToMesh($"Rotsen {group.Key.chunk}"));
                _generated.NewRenderer(mesh.name, root, mesh, group.Key.pale ? paleStoneMaterial : stoneMaterial);
            }
        }
    }
}
