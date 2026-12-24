using System;
using System.Collections.Generic;

namespace FietsApp.World
{
    public enum ScatterKind { Tree, Rock, Bush }

    /// <summary>Welk soort boom ergens staat: naaldbomen vooral hoog in het bos, loofbomen in het dal.</summary>
    public enum TreeSpecies { Fir, SlenderFir, Broadleaf, TallBroadleaf }

    public readonly struct ScatterItem
    {
        public readonly ScatterKind Kind;
        public readonly float X, Y, Z, Scale, RotationDegrees;
        public readonly float RoadDistance; // benaderd; voor eenvoudiger modellen ver van de weg
        public readonly TreeSpecies Species; // alleen voor bomen

        public ScatterItem(ScatterKind kind, float x, float y, float z, float scale, float rotationDegrees, float roadDistance = 0f,
            TreeSpecies species = TreeSpecies.Fir)
        {
            Species = species;
            Kind = kind;
            RoadDistance = roadDistance;
            X = x;
            Y = y;
            Z = z;
            Scale = scale;
            RotationDegrees = rotationDegrees;
        }
    }

    /// <summary>
    /// Verspreidt bomen en rotsen over het terrein (story 3.2). Per vak van een raster hoogstens één
    /// exemplaar op een verschoven plek; alles volgt uit een hash van vak en seed, dus elke keer gelijk.
    /// Bomen op niet te steile grond dicht bij de weg: een dicht bos met open plekken in de boszone, losse groepjes
    /// daaronder. Struiken langs de bosrand, rotsen vooral op steile stukken.
    /// </summary>
    public static class Scatter
    {
        const float TreeMaxSlope = 0.8f, RockMinSlope = 0.35f;
        const float KeepOffRoad = 1.5f; // extra ruimte zodat een boomkruin niet boven de berm hangt
        const float GroveScale = 130f;  // m; grootte van boomgroepen en open plekken

        public static List<ScatterItem> Place(Route route, HeightGrid grid, TerrainSettings s)
        {
            var items = new List<ScatterItem>();
            var index = new RouteIndex(route);
            var biome = new Biome(s);
            PlaceKind(items, ScatterKind.Tree, s.TreeSpacing, grid, s, index, biome);
            PlaceKind(items, ScatterKind.Bush, s.BushSpacing, grid, s, index, biome);
            PlaceKind(items, ScatterKind.Rock, s.RockSpacing, grid, s, index, biome);
            return items;
        }

        static void PlaceKind(List<ScatterItem> items, ScatterKind kind, float spacing,
            HeightGrid grid, TerrainSettings s, RouteIndex index, Biome biome)
        {
            var groves = new Noise(s.Seed + 202);
            float band = kind == ScatterKind.Tree ? s.TreeBand : kind == ScatterKind.Bush ? s.BushBand : s.RockBand;
            int nx = (int)((grid.MaxX - grid.MinX) / spacing), nz = (int)((grid.MaxZ - grid.MinZ) / spacing);
            for (int iz = 0; iz < nz; iz++)
            for (int ix = 0; ix < nx; ix++)
            {
                uint h = Hash(ix, iz, s.Seed * 31 + (int)kind);
                float x = grid.MinX + (ix + Unit(h, 0)) * spacing;
                float z = grid.MinZ + (iz + Unit(h, 1)) * spacing;

                // Eerst de goedkope, benaderde afstand; exact controleren alleen vlak bij de weg.
                float distance = grid.RoadDistanceAt(x, z);
                if (distance > band) continue;
                float keepOff = s.ClearWidth + KeepOffRoad;
                if (distance < keepOff + 2f * grid.CellSize && index.Nearest(x, z, keepOff).Distance <= keepOff) continue;

                float slope = grid.SlopeAt(x, z);
                float y = grid.HeightAt(x, z);
                bool bare = biome.IsAboveTreeLine(x, z, y);
                var species = TreeSpecies.Fir;
                float chance;
                if (kind == ScatterKind.Rock)
                {
                    // Boven de boomgrens ligt overal los gesteente.
                    chance = slope > RockMinSlope ? 0.7f : bare ? 0.45f : 0.08f;
                }
                else
                {
                    if (bare || slope > TreeMaxSlope) continue;
                    bool forest = biome.IsForest(x, z, y);
                    float grove = groves.Fbm(x / GroveScale, z / GroveScale, octaves: 3);
                    if (kind == ScatterKind.Tree)
                    {
                        // In het bos alleen hier en daar een open plek; in het dal alleen groepjes.
                        chance = forest ? 0.12f + 0.83f * SmoothStep(-0.4f, -0.15f, grove) : 0.03f + 0.75f * SmoothStep(0.08f, 0.3f, grove);
                        species = SpeciesAt(s, forest, y, Unit(h, 5), Unit(h, 6));
                    }
                    // Struiken groeien aan de rand van een groep bomen, niet eronder.
                    else chance = 0.04f + 0.4f * SmoothStep(0.25f, 0.05f, Math.Abs(grove - (forest ? -0.3f : 0.12f)));
                }
                if (Unit(h, 2) > chance) continue;

                items.Add(new ScatterItem(kind, x, y, z, 0.7f + Unit(h, 3) * 0.6f, Unit(h, 4) * 360f, distance, species));
            }
        }

        /// <summary>Loofbos onderaan de boszone gaat naar boven toe over in naaldbos.</summary>
        static TreeSpecies SpeciesAt(TerrainSettings s, bool forest, float elevation, float pick, float variant)
        {
            float conifers = !forest ? 0.15f : 0.35f + 0.65f * SmoothStep(s.ForestFrom, s.ForestFrom + 450f, elevation);
            if (pick < conifers) return variant < 0.5f ? TreeSpecies.Fir : TreeSpecies.SlenderFir;
            return variant < 0.6f ? TreeSpecies.Broadleaf : TreeSpecies.TallBroadleaf;
        }

        static float SmoothStep(float from, float to, float value)
        {
            float t = Math.Clamp((value - from) / (to - from), 0f, 1f);
            return t * t * (3f - 2f * t);
        }

        /// <summary>Getal in [0, 1) uit de hash; kanaal kiest een ander deel van de bits.</summary>
        static float Unit(uint hash, int channel) => (Mix(hash + (uint)channel * 0x9E3779B9u) & 0xFFFFFF) / 16777216f;

        static uint Hash(int x, int z, int seed) => Mix((uint)x * 73856093u ^ (uint)z * 19349663u ^ (uint)seed * 83492791u);

        static uint Mix(uint h)
        {
            h ^= h >> 16;
            h *= 0x7feb352d;
            h ^= h >> 15;
            h *= 0x846ca68b;
            h ^= h >> 16;
            return h;
        }
    }
}
