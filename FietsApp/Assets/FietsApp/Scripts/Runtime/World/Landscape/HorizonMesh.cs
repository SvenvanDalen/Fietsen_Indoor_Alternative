using FietsApp.World;
using UnityEngine;

namespace FietsApp
{
    /// <summary>
    /// Het land buiten het gedetailleerde terrein: ringen van rechthoeken die vanaf de rand steeds verder uit elkaar
    /// liggen, tot 25 km. Dichtbij fijn en ver weg grof, dus met weinig driehoeken tot de horizon.
    /// </summary>
    sealed class HorizonMesh
    {
        const int Around = 720, Rings = 44, Sectors = 12;
        const float Reach = 25000f, FirstStep = 60f;
        const float Tuck = 30f, TuckDepth = 6f; // de binnenste ring schuift onder het terrein, zodat er geen kier is

        readonly HeightGrid _grid;
        readonly HorizonHeights _heights;
        readonly System.Func<Vector3, float, Color> _mix;

        /// <param name="mix">Bodemlagen voor een plek en de verticale component van de normaal (<see cref="TerrainBlend"/>).</param>
        public HorizonMesh(HeightGrid grid, HorizonHeights heights, System.Func<Vector3, float, Color> mix)
        {
            _grid = grid;
            _heights = heights;
            _mix = mix;
        }

        public void Build(Transform parent, Material material, GeneratedContent generated)
        {
            var positions = new Vector3[Rings + 1, Around];
            for (int r = 0; r <= Rings; r++)
            for (int a = 0; a < Around; a++)
            {
                var (x, z) = Perimeter(a / (float)Around, Outward(r));
                positions[r, a] = new Vector3(x, _heights.HeightAt(x, z) - (r == 0 ? TuckDepth : 0f), z);
            }

            for (int s = 0; s < Sectors; s++)
            {
                var sink = new MeshSink();
                int per = Around / Sectors;
                for (int r = 0; r <= Rings; r++)
                for (int i = 0; i <= per; i++)
                {
                    int a = (s * per + i) % Around;
                    var normal = Normal(positions, r, a);
                    // Van ver af zijn ook steile hellingen begroeid; alleen echte wanden zijn rots.
                    float outside = Mathf.Clamp01(Outward(r) / HorizonHeights.Blend);
                    sink.Vertex(positions[r, a], normal, _mix(positions[r, a], 1f - (1f - normal.y) * (1f - 0.5f * outside)));
                }
                for (int r = 0; r < Rings; r++)
                for (int i = 0; i < per; i++)
                {
                    int p = r * (per + 1) + i;
                    sink.Quad(p, p + per + 1, p + per + 2, p + 1);
                }
                var mesh = generated.Track(sink.ToMesh($"Horizon {s}"));
                generated.NewRenderer(mesh.name, parent, mesh, material).shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        /// <summary>Meters buiten de rand voor ring <paramref name="r"/>; de stappen groeien naar buiten.</summary>
        static float Outward(int r)
        {
            if (r == 0) return -Tuck;
            float t = (r - 1f) / (Rings - 1f);
            return FirstStep * (r - 1) + (Reach - FirstStep * (Rings - 1)) * t * t * t;
        }

        /// <summary>Punt op de omtrek van het terrein, <paramref name="outward"/> m groter; met de klok mee van bovenaf.</summary>
        (float x, float z) Perimeter(float t, float outward)
        {
            float side = t * 4f, along = side - Mathf.Floor(side);
            float x0 = _grid.MinX - outward, x1 = _grid.MaxX + outward, z0 = _grid.MinZ - outward, z1 = _grid.MaxZ + outward;
            switch ((int)side)
            {
                case 0: return (Mathf.Lerp(x0, x1, along), z1);
                case 1: return (x1, Mathf.Lerp(z1, z0, along));
                case 2: return (Mathf.Lerp(x1, x0, along), z0);
                default: return (x0, Mathf.Lerp(z0, z1, along));
            }
        }

        static Vector3 Normal(Vector3[,] p, int r, int a)
        {
            var outward = p[Mathf.Min(r + 1, Rings), a] - p[Mathf.Max(r - 1, r == 0 ? 0 : 1), a];
            var along = p[r, (a + 1) % Around] - p[r, (a + Around - 1) % Around];
            var normal = Vector3.Cross(outward, along).normalized;
            return normal.y < 0f ? -normal : normal;
        }
    }
}
