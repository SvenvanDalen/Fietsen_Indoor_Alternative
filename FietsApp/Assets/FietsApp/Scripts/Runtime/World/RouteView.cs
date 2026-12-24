using System.Collections.Generic;
using System.Linq;
using FietsApp.Climbs;
using FietsApp.World;
using UnityEngine;

namespace FietsApp
{
    /// <summary>
    /// Bouwt de weg als mesh langs de route (story 3.1b): asfalt en berm. Het terrein eromheen
    /// komt van <see cref="TerrainView"/> (story 3.2). Ook zichtbaar in de bewerkmodus, zonder in de scène
    /// te worden opgeslagen.
    /// </summary>
    [ExecuteAlways]
    public sealed class RouteView : MonoBehaviour
    {
        [SerializeField] Material roadMaterial;
        [Tooltip("Grindweg, voor de stukken grind van een klim (story 4.13).")]
        [SerializeField] Material unpavedRoadMaterial;
        [Tooltip("Kasseien (story 4.13).")]
        [SerializeField] Material cobblesRoadMaterial;
        [Tooltip("Sneeuw op de weg (story 4.13).")]
        [SerializeField] Material snowRoadMaterial;
        [Tooltip("Zelfde materiaal als het terrein (shader FietsApp/Terrein), zodat de berm er naadloos in overloopt.")]
        [SerializeField] Material vergeMaterial;
        [SerializeField, Min(2f)] float roadWidth = 6f;
        [SerializeField, Min(0f)] float vergeWidth = 2.5f;

        [Tooltip("Id van de klim (het klimpakket in Resources/Klimmen, story 4.15). Leeg = de oefenklim.")]
        [SerializeField] string climbId = "MontVentoux_Bedoin";
        [Tooltip("Alle klimmen vormen samen de doorlopende wereld (story 4.11). Uit = alleen de klim zelf.")]
        [SerializeField] bool continuousWorld = true;

        readonly GeneratedContent _generated = new GeneratedContent();
        Route _route, _climbRoute, _ownRoute;
        Journey _journey;
        bool _journeyResolved;
        IHeightSource _naturalHeights;
        CornerSpeeds _corners;
        Climb _climb;

        static WorldMap _world;

        Climb climb => _climb ?? (_climb = string.IsNullOrEmpty(climbId) ? null : ClimbLibrary.Find(climbId));

        /// <summary>De doorlopende wereld van alle klimmen in de bibliotheek, eenmalig opgebouwd.</summary>
        public WorldMap World
        {
            get
            {
                if (!continuousWorld || ClimbLibrary.All.Count == 0) return null;
                return _world ?? (_world = WorldMap.Build(ClimbLibrary.All
                    .Select(c => new WorldClimb(c.Id, c.Name, c.Region, ClimbImport.FromGpx(Gpx.Parse(c.Gpx))))));
            }
        }

        /// <summary>De rit door de wereld voor de gekozen klim, of null buiten de wereld (oefenklim, geen bibliotheek).</summary>
        public Journey Journey
        {
            get
            {
                if (_journeyResolved) return _journey;
                _journeyResolved = true;
                var placed = climb != null ? World?.Find(climb.Id) : null;
                _journey = placed != null ? World.Journey(placed) : null;
                return _journey;
            }
        }

        /// <summary>De klim zelf in eigen meters en echte hoogte (voor geografie en statistiek).</summary>
        public Route OwnRoute => _ownRoute ?? (_ownRoute = climb != null
            ? ClimbImport.FromGpx(Gpx.Parse(climb.Gpx))
            : TestRoutes.Testklim());

        // Lui aangemaakt, zodat andere componenten de route kunnen opvragen ongeacht in welke volgorde OnEnable draait.
        /// <summary>Wat er gereden wordt: de rit door de wereld, of anders de klim zelf.</summary>
        public Route Route => _route ?? (_route = Journey?.Route ?? OwnRoute);

        /// <summary>Bochten van <see cref="Route"/> en hoe hard je erdoor kunt (afdalingen, story 4.12).</summary>
        public CornerSpeeds Corners => _corners ?? (_corners = new CornerSpeeds(Route));

        /// <summary>De klim op zijn plek in de wereld (zelfde punten als in <see cref="Route"/>); afstanden vanaf de voet.</summary>
        public Route ClimbRoute => _climbRoute ?? (_climbRoute = Journey != null ? Journey.Climb.WorldRoute() : OwnRoute);

        /// <summary>Afstand langs <see cref="Route"/> waar de klim begint (de voet) en eindigt (de top).</summary>
        public float ClimbStart => Journey != null ? Journey[JourneyPart.Climb].Start : 0f;
        public float ClimbEnd => Journey != null ? Journey[JourneyPart.Climb].End : Route.Length;

        /// <summary>Wereldhoogte = echte hoogte + deze verschuiving (0 buiten de wereld).</summary>
        public float ElevationOffset => Journey != null ? Journey.Climb.Placement.ElevationOffset : 0f;

        public float RealElevation(float worldElevation) => worldElevation - ElevationOffset;

        /// <summary>
        /// Waar je op de klim bent, in meters vanaf de voet, ook tijdens de afdaling over dezelfde weg; null op de
        /// dalweg. Voor alles wat per plek op de klim hoort (onverhard stuk, borden).
        /// </summary>
        public float? ClimbDistanceAt(float distance)
        {
            if (Journey == null) return distance;
            var up = Journey[JourneyPart.Climb];
            var down = Journey[JourneyPart.Descent];
            if (distance >= up.Start && distance <= up.End) return distance - up.Start;
            if (distance > down.Start && distance <= down.End) return up.End - up.Start - (distance - down.Start);
            return null;
        }

        /// <summary>Breedte- en lengtegraad van een plek in de wereld (via de echte ligging van de klim), of null zonder GPX.</summary>
        public (double latitude, double longitude)? ToGeo(float x, float z)
        {
            var projection = OwnRoute.Projection;
            if (projection == null) return null;
            if (Journey == null) return projection.ToGeo(x, z);
            var (lx, lz) = Journey.Climb.Placement.ToLocal(x, z);
            return projection.ToGeo(lx, lz);
        }

        /// <summary>Plek in de wereld van een echte coördinaat (bijv. de top van de Ventoux), of null zonder GPX.</summary>
        public (float x, float z)? FromGeo(double latitude, double longitude)
        {
            var projection = OwnRoute.Projection;
            if (projection == null) return null;
            var (lx, lz) = projection.ToLocal(latitude, longitude);
            return Journey == null ? (lx, lz) : Journey.Climb.Placement.ToWorld(lx, lz);
        }

        /// <summary>De gekozen klim, of null voor de oefenklim.</summary>
        public Climb Climb => climb;

        /// <summary>Na <see cref="SetClimb"/>: de weg is opnieuw gebouwd; terrein en HUD bouwen zich hierop opnieuw op.</summary>
        public event System.Action ClimbChanged;

        /// <summary>De ondergrond op <paramref name="distance"/> m langs <see cref="Route"/>; buiten de klim (dalweg) asfalt.</summary>
        public Surface SurfaceAt(float distance) =>
            climb != null && ClimbDistanceAt(distance) is float d ? climb.SurfaceAt(d) : Surface.Asphalt;

        /// <summary>Kies een andere klim tijdens het spelen (ritmenu, story 6.3).</summary>
        public void SetClimb(Climb value)
        {
            _climb = value;
            climbId = value?.Id;
            _generated.DestroyAll();
            OnEnable();
            ClimbChanged?.Invoke();
        }

        /// <summary>Echt landschap in de lokale meters van de route, of null als er geen is.</summary>
        public IHeightSource NaturalHeights =>
            _naturalHeights ?? (_naturalHeights = climb == null || climb.Terrain == null || OwnRoute.Projection == null ? null
                : Journey != null
                    ? new WorldHeights(GeoHeightField.Parse(climb.Terrain), OwnRoute.Projection, Journey.Climb.Placement)
                    : (IHeightSource)new LocalHeights(GeoHeightField.Parse(climb.Terrain), OwnRoute.Projection));

        /// <summary>De bergen tot 25 km rond de klim, of null (verzonnen klim, of een pakket van vóór formaat 2).</summary>
        public IHeightSource FarHeights
        {
            get
            {
                if (climb?.Horizon == null || OwnRoute.Projection == null) return null;
                var field = GeoHeightField.Parse(climb.Horizon);
                // Zonder plek in de wereld ligt de klim op zijn eigen meters en echte hoogte.
                var placement = Journey != null ? Journey.Climb.Placement : new ClimbPlacement(0f, 0f, 0f, 0f, 0f, 0f);
                return new WorldHeights(field, OwnRoute.Projection, placement, fade: 4000f);
            }
        }

        void OnEnable()
        {
            // Opnieuw inlezen, voor als de klim in de inspector is gewisseld.
            if (_climb != null && _climb.Id != climbId) _climb = null;
            _route = _climbRoute = _ownRoute = null;
            _journey = null;
            _journeyResolved = false;
            _naturalHeights = null;
            _corners = null;
            Build();
        }

        void OnDisable() => _generated.DestroyAll();

        void Build()
        {
            // De weg terug is dezelfde weg; tot de top tekenen is genoeg, en zo vallen er geen twee lagen over elkaar.
            var pts = RoadCurve.Smooth(Route.Points, ClimbEnd);
            float half = roadWidth / 2f;

            // Submesh per ondergrond, in de volgorde van Surface: asfalt, grind, kasseien, sneeuw.
            AddStrip("Weg", new[] { new Vector2(-half, 0f), new Vector2(half, 0f) }, new[]
                {
                    roadMaterial, unpavedRoadMaterial ?? roadMaterial, cobblesRoadMaterial ?? roadMaterial, snowRoadMaterial ?? roadMaterial,
                }, pts, i => (int)SurfaceAt(pts[i].Distance));
            BuildVerges(pts, half);
        }

        /// <summary>
        /// Berm aan beide kanten: een randje grind tegen het asfalt, dan de bodem van de plek zelf. De buitenkant duikt
        /// onder het terrein, zodat er geen kier naast de weg zit.
        /// </summary>
        void BuildVerges(IReadOnlyList<RoutePoint> pts, float half)
        {
            var blend = GroundLayers.For(this, new TerrainSettings(), seed: 42);
            float gravelFrom = climb != null && climb.GravelVergeAboveTreeLine ? climb.TreeLine : float.MaxValue;
            var gravel = new Color(0f, 0f, 1f, 0f);
            // (afstand uit het midden, hoogteverschil), en hoeveel grind er ligt.
            var steps = new[]
            {
                (offset: half - 0.05f, drop: -0.01f, gravel: 0.5f), (offset: half + 0.3f, drop: -0.04f, gravel: 0.32f),
                (offset: half + 0.9f, drop: -0.1f, gravel: 0.06f), (offset: half + vergeWidth, drop: -0.2f, gravel: 0f),
                (offset: half + vergeWidth + 3f, drop: -0.75f, gravel: 0f),
            };
            Color Layers(Vector3 position, float stones)
            {
                bool bare = RealElevation(position.y) > gravelFrom;
                return Color.Lerp(GroundLayers.Weights(blend, position, 1f), gravel, bare ? Mathf.Max(stones, 0.8f) : stones);
            }
            foreach (float side in new[] { -1f, 1f })
            {
                var sink = new MeshSink();
                for (int i = 0; i < pts.Count; i++)
                {
                    var center = new Vector3(pts[i].X, pts[i].Elevation, pts[i].Z);
                    var outward = RightAt(pts, i) * side;
                    foreach (var step in steps)
                    {
                        var position = center + outward * step.offset + Vector3.up * step.drop;
                        sink.Vertex(position, Vector3.up, Layers(position, step.gravel));
                    }
                }
                for (int i = 0; i < pts.Count - 1; i++)
                for (int k = 0; k < steps.Length - 1; k++)
                {
                    int a = i * steps.Length + k, b = a + steps.Length;
                    if (side > 0f) sink.Quad(a, b, b + 1, a + 1);
                    else sink.Quad(a, a + 1, b + 1, b);
                }
                var mesh = _generated.Track(sink.ToMesh(side < 0f ? "Berm links" : "Berm rechts"));
                _generated.NewRenderer(mesh.name, transform, mesh, vergeMaterial);
            }
        }

        /// <summary>
        /// Maakt een strook langs de route. Het profiel bestaat uit paren punten (links, rechts); elk paar wordt een
        /// eigen band. UV's in meters: x vanaf het midden, y de afstand langs de route (voor de belijning).
        /// <paramref name="submeshOf"/> kiest per routesegment het materiaal.
        /// </summary>
        void AddStrip(string name, Vector2[] profile, Material[] materials, IReadOnlyList<RoutePoint> pts,
            System.Func<int, int> submeshOf)
        {
            var vertices = new List<Vector3>(pts.Count * profile.Length);
            var uvs = new List<Vector2>(pts.Count * profile.Length);
            var triangles = new List<int>[materials.Length];
            for (int m = 0; m < materials.Length; m++) triangles[m] = new List<int>();

            for (int i = 0; i < pts.Count; i++)
            {
                Vector3 center = new Vector3(pts[i].X, pts[i].Elevation, pts[i].Z);
                Vector3 right = RightAt(pts, i);
                foreach (var p in profile)
                {
                    vertices.Add(center + right * p.x + Vector3.up * p.y);
                    uvs.Add(new Vector2(p.x, pts[i].Distance));
                }
            }

            int stride = profile.Length;
            for (int i = 0; i < pts.Count - 1; i++)
            {
                for (int band = 0; band < stride; band += 2)
                {
                    int a = i * stride + band, b = a + 1, c = a + stride, d = b + stride;
                    triangles[submeshOf(i)].AddRange(new[] { a, c, b, b, c, d });
                }
            }

            var mesh = _generated.Track(new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 });
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = materials.Length;
            for (int m = 0; m < materials.Length; m++) mesh.SetTriangles(triangles[m], m);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            _generated.NewRenderer(name, transform, mesh, materials);
        }

        /// <summary>Rechtervector op punt i, uit de richting tussen buurpunten (vloeiend in bochten).</summary>
        static Vector3 RightAt(IReadOnlyList<RoutePoint> pts, int i)
        {
            var prev = pts[Mathf.Max(0, i - 1)];
            var next = pts[Mathf.Min(pts.Count - 1, i + 1)];
            var forward = new Vector3(next.X - prev.X, 0f, next.Z - prev.Z).normalized;
            return new Vector3(forward.z, 0f, -forward.x);
        }
    }
}
