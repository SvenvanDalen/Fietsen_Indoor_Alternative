using FietsApp.Climbs;
using FietsApp.World;
using UnityEngine;

namespace FietsApp
{
    /// <summary>
    /// De bodemlagen van de gekozen klim, voor alles wat de shader FietsApp/Terrein gebruikt: terrein, horizon en berm.
    /// Zo lopen ze zonder kleurverschil in elkaar over.
    /// </summary>
    static class GroundLayers
    {
        /// <summary>Zet zones en toeval van de klim in <paramref name="settings"/> en geeft de menging die erbij hoort.</summary>
        public static TerrainBlend For(RouteView route, TerrainSettings settings, int seed)
        {
            settings.Seed = seed;
            // Boomgrens en bos komen van de klim; de oefenklim heeft overal gras.
            var climb = route.Climb;
            // In de doorlopende wereld ligt alles in hoogte verschoven; de boomgrens schuift mee (besluit "Doorlopende wereld").
            float offset = route.ElevationOffset;
            settings.TreeLine = climb != null ? climb.TreeLine + offset : float.MaxValue;
            settings.ForestFrom = climb != null ? climb.ForestFrom + offset : float.MaxValue;
            // Groene toppen hebben boven de boomgrens gras; de rest kale grond (de witte kalksteen van de Ventoux).
            return new TerrainBlend(new Biome(settings), climb != null && climb.AboveTreeLine != Ground.Bare);
        }

        /// <summary>De bodemmenging als vertexkleur: r gras, g rots, b kale grond, a bosbodem.</summary>
        public static Color Weights(TerrainBlend blend, Vector3 position, float normalY)
        {
            var mix = blend.At(position.x, position.z, position.y, normalY);
            return new Color(mix.Grass, mix.Rock, mix.Bare, mix.Forest);
        }
    }
}
