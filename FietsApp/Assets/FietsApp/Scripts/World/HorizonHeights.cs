using System;

namespace FietsApp.World
{
    /// <summary>
    /// Hoogte van het land buiten het gedetailleerde terrein, tot aan de horizon. Aan de rand van het terrein precies
    /// gelijk aan dat terrein, en vandaar vloeiend over in de echte bergen (uit het klimpakket) of, waar die
    /// niet bekend zijn, in verzonnen bergketens die passen bij hoe hoog de route zelf klimt.
    /// </summary>
    public sealed class HorizonHeights : IHeightSource
    {
        /// <summary>Over zoveel meter vanaf de rand gaat het terrein over in de bergen.</summary>
        public const float Blend = 1500f;

        const float RangeSize = 7000f; // m; afstand tussen verzonnen bergkammen

        readonly HeightGrid _grid;
        readonly IHeightSource _real;
        readonly IHeightCoverage _coverage;
        readonly Noise _noise;
        readonly float _base, _relief;

        /// <param name="real">Echte hoogtes, of null voor alleen verzonnen bergen.</param>
        public HorizonHeights(HeightGrid grid, Route route, IHeightSource real, int seed)
        {
            _grid = grid;
            _real = real;
            _coverage = real as IHeightCoverage;
            _noise = new Noise(seed + 303);
            float lowest = float.MaxValue, highest = float.MinValue;
            foreach (var p in route.Points)
            {
                lowest = Math.Min(lowest, p.Elevation);
                highest = Math.Max(highest, p.Elevation);
            }
            _base = lowest;
            _relief = Math.Clamp((highest - lowest) * 1.3f, 40f, 1800f);
        }

        /// <summary>Afstand tot het gedetailleerde terrein; 0 erbinnen.</summary>
        public float DistanceOutside(float x, float z)
        {
            float dx = Math.Max(Math.Max(_grid.MinX - x, x - _grid.MaxX), 0f);
            float dz = Math.Max(Math.Max(_grid.MinZ - z, z - _grid.MaxZ), 0f);
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        public float HeightAt(float x, float z)
        {
            float outside = DistanceOutside(x, z), t = outside / Blend;
            if (t <= 0f) return _grid.HeightAt(x, z);
            float edge = EdgeHeight(x, z, outside * 0.7f);
            t = t >= 1f ? 1f : t * t * (3f - 2f * t);
            float real = _real == null ? 0f : _coverage?.Coverage(x, z) ?? 1f;
            float far = real > 0f ? _real.HeightAt(x, z) : 0f;
            if (real < 1f)
            {
                float invented = Invented(x, z);
                far = invented + (far - invented) * real;
            }
            return edge + (far - edge) * t;
        }

        /// <summary>
        /// Hoogte van de dichtstbijzijnde rand, gemiddeld over een steeds breder stuk; anders trekt elke bult op de rand
        /// een lange richel naar buiten.
        /// </summary>
        float EdgeHeight(float x, float z, float spread)
        {
            const int reach = 3;
            float sum = 0f;
            for (int i = -reach; i <= reach; i++)
            for (int j = -reach; j <= reach; j++)
                sum += _grid.HeightAt(x + i * spread / reach, z + j * spread / reach);
            return sum / ((2 * reach + 1) * (2 * reach + 1));
        }

        /// <summary>Bergkammen: scherpe ruggen waar de ruis door nul gaat, met kleinere ruggen erop.</summary>
        float Invented(float x, float z)
        {
            float ridge = 1f - Math.Abs(_noise.Fbm(x / RangeSize, z / RangeSize, octaves: 5));
            float massif = 0.6f + 0.4f * _noise.Sample(x / 23000f + 9f, z / 23000f);
            return _base + _relief * massif * ridge * ridge;
        }
    }
}
