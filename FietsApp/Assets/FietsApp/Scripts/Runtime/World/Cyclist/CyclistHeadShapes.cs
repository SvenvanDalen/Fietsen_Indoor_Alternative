using System.Collections.Generic;
using UnityEngine;

namespace FietsApp
{
    /// <summary>
    /// Beeldhouwt hoofd met nek, helm en bril. Het hoofd is een eigen vorm met een fijner net dan het lichaam, zodat neus,
    /// lippen en kaaklijn scherp blijven, en draait om de nek; de onderkant van de nek steekt in de kraag van het shirt.
    /// </summary>
    static class CyclistHeadShapes
    {
        public static MeshData Head(CyclistGeometry g, int slots)
        {
            var sdf = new Sdf();
            Vector3 H(float x, float y, float z) => g.HeadCenter + new Vector3(x, y, z);
            sdf.Paint((int)CyclistSlot.Skin);

            // Nek met de schuine halsspieren en het strottenhoofd.
            var neckTop = H(0f, -0.045f, -0.036f);
            var chest = g.NeckBase - g.Back * 0.045f;
            sdf.Cone(g.NeckBase, neckTop, 0.05f, 0.041f, 0f);
            for (int side = -1; side <= 1; side += 2)
                sdf.Cone(H(0.05f * side, -0.045f, -0.02f), chest + Vector3.right * (0.014f * side), 0.0105f, 0.0115f, 0.022f);
            sdf.Sphere(Vector3.Lerp(H(0f, -0.085f, 0.02f), chest, 0.42f), 0.012f, 0.02f);

            // Schedel, voorhoofd en gezicht: van voren een smal ovaal, van opzij een recht profiel met een stevige kaak.
            sdf.Ellipsoid(H(0f, 0.022f, -0.014f), Quaternion.identity, new Vector3(0.074f, 0.082f, 0.094f), 0.02f);
            sdf.Ellipsoid(H(0f, -0.02f, 0.034f), Quaternion.Euler(6f, 0f, 0f), new Vector3(0.0555f, 0.068f, 0.057f), 0.03f);
            sdf.Ellipsoid(H(0f, 0.022f, 0.07f), Quaternion.identity, new Vector3(0.046f, 0.011f, 0.018f), 0.02f);            // wenkbrauwboog
            sdf.Ellipsoid(H(0f, -0.055f, 0.066f), Quaternion.identity, new Vector3(0.03f, 0.026f, 0.024f), 0.025f);         // rond de tanden
            sdf.Ellipsoid(H(0f, -0.09f, 0.074f), Quaternion.identity, new Vector3(0.017f, 0.0135f, 0.0145f), 0.022f);       // kin
            for (int side = -1; side <= 1; side += 2)
            {
                sdf.Ellipsoid(H(0.045f * side, -0.012f, 0.064f), Quaternion.Euler(0f, 35f * side, -12f * side), new Vector3(0.02f, 0.01f, 0.013f), 0.018f); // jukbeen
                // Kaaklijn: van onder het oor naar de kaakhoek en dan naar de kin.
                var angle = H(0.045f * side, -0.055f, 0.006f);
                sdf.Cone(H(0.052f * side, -0.03f, -0.004f), angle, 0.008f, 0.0085f, 0.028f);
                sdf.Cone(angle, H(0.01f * side, -0.087f, 0.068f), 0.0085f, 0.0085f, 0.03f);
                sdf.Ellipsoid(H(0.036f * side, -0.046f, 0.05f), Quaternion.Euler(0f, 30f * side, 0f), new Vector3(0.014f, 0.022f, 0.022f), 0.028f); // wang
                Ear(sdf, H, side);
            }

            // Neus: rechte rug, punt, vleugels en neusgaten.
            sdf.Cone(H(0f, 0.012f, 0.084f), H(0f, -0.022f, 0.107f), 0.0065f, 0.0085f, 0.012f);
            sdf.Sphere(H(0f, -0.0255f, 0.1085f), 0.0088f, 0.006f);
            for (int side = -1; side <= 1; side += 2)
            {
                sdf.Ellipsoid(H(0.0115f * side, -0.029f, 0.097f), Quaternion.identity, new Vector3(0.0062f, 0.0062f, 0.0095f), 0.005f);
                sdf.Ellipsoid(H(0.0058f * side, -0.0355f, 0.1015f), Quaternion.identity, new Vector3(0.0028f, 0.003f, 0.004f), 0.002f, subtract: true);
            }

            // Lippen, iets van elkaar: hij ademt door zijn mond.
            sdf.Ellipsoid(H(0f, -0.0515f, 0.0895f), Quaternion.identity, new Vector3(0.021f, 0.0048f, 0.0065f), 0.006f);
            sdf.Ellipsoid(H(0f, -0.0625f, 0.0885f), Quaternion.identity, new Vector3(0.018f, 0.0055f, 0.0068f), 0.007f);
            sdf.Ellipsoid(H(0f, -0.057f, 0.0955f), Quaternion.identity, new Vector3(0.019f, 0.0017f, 0.009f), 0.002f, subtract: true);
            sdf.Ellipsoid(H(0f, -0.0745f, 0.0935f), Quaternion.identity, new Vector3(0.014f, 0.0045f, 0.006f), 0.008f, subtract: true); // kuiltje boven de kin

            // Kort haar, onder de helm uit te zien bij slapen en nek.
            sdf.Paint((int)CyclistSlot.Hair);
            sdf.Ellipsoid(H(0f, 0.02f, -0.025f), Quaternion.identity, new Vector3(0.0775f, 0.086f, 0.0885f), 0f);
            sdf.Ellipsoid(H(0f, 0.04f, -0.014f), Quaternion.identity, new Vector3(0.0765f, 0.074f, 0.092f), 0f);
            return SurfaceNets.Build(sdf, 0.0027f, slots);
        }

        static void Ear(Sdf sdf, System.Func<float, float, float, Vector3> head, int side)
        {
            sdf.Ellipsoid(head(0.0765f * side, -0.004f, -0.008f), Quaternion.Euler(-10f, 18f * side, 0f), new Vector3(0.0085f, 0.029f, 0.0175f), 0.006f);
            sdf.Ellipsoid(head(0.0845f * side, 0f, -0.006f), Quaternion.Euler(-10f, 18f * side, 0f), new Vector3(0.0055f, 0.0195f, 0.0105f), 0.003f, subtract: true);
            sdf.Sphere(head(0.0735f * side, -0.03f, -0.001f), 0.007f, 0.006f); // oorlel
        }

        // ---- Helm ----

        /// <summary>Midden, kanteling en stralen van de helmschaal.</summary>
        static (Vector3 center, Quaternion tilt, Vector3 radii) Shell(CyclistGeometry g) =>
            (g.HeadCenter + new Vector3(0f, 0.027f, -0.012f), Quaternion.Euler(-12f, 0f, 0f), new Vector3(0.096f, 0.1f, 0.137f));

        public static MeshData Helmet(CyclistGeometry g, int slots)
        {
            var sdf = new Sdf();
            var (center, tilt, radii) = Shell(g);
            Vector3 S(float x, float y, float z) => center + tilt * new Vector3(x, y, z);
            // De onderrand is zwart: daar houdt de gekleurde schaal op en begint het schuim.
            sdf.PaintAlong(S(0f, -0.04f, 0f), S(0f, 0.06f, 0f), new[] { 0.3f }, new[] { (int)CyclistSlot.Black, (int)CyclistSlot.Helmet });
            sdf.Ellipsoid(center, tilt, radii, 0f);
            sdf.Ellipsoid(S(0f, -0.008f, -0.088f), tilt, new Vector3(0.07f, 0.062f, 0.078f), 0.035f); // achterkant
            foreach (float x in new[] { -0.027f, 0.027f })
                sdf.Chain(Arc(center, tilt, radii, x, 0.085f, -0.085f, 0.965f), Constant(0.0115f, 9), 0.022f); // ribben tussen de sleuven

            sdf.Paint((int)CyclistSlot.Black);
            sdf.Ellipsoid(g.HeadCenter + new Vector3(0f, 0.008f, 0.002f), Quaternion.identity, new Vector3(0.081f, 0.1f, 0.1f), 0.006f, subtract: true);
            sdf.Box(S(0f, -0.138f, 0f), tilt, new Vector3(0.3f, 0.11f, 0.3f), 0.004f, 0.01f, subtract: true);

            // Luchtsleuven: spits toelopend van voor naar achter, in het midden breed, met bruggen ertussen.
            Vent(0f, 0.12f, 0.03f, 0.011f);
            Vent(0f, 0.008f, -0.06f, 0.0105f);
            for (int side = -1; side <= 1; side += 2)
            {
                Vent(0.05f * side, 0.1f, 0.022f, 0.0115f);
                Vent(0.052f * side, 0f, -0.07f, 0.0115f);
                Vent(0.079f * side, 0.055f, -0.005f, 0.0085f);
                Vent(0.08f * side, -0.025f, -0.07f, 0.008f);
                Vent(0.024f * side, -0.095f, -0.122f, 0.0085f);
            }
            void Vent(float x, float from, float to, float width)
            {
                var path = Arc(center, tilt, radii, x, from, to, 0.95f);
                for (int i = 0; i < path.Count - 1; i++)
                {
                    float Width(int k) => width * (0.45f + 0.55f * Mathf.Sin(Mathf.PI * k / (path.Count - 1f)));
                    sdf.Cone(path[i], path[i + 1], Width(i), Width(i + 1), 0.003f, subtract: true);
                }
            }

            Straps(sdf, g);
            return SurfaceNets.Build(sdf, 0.0033f, slots);
        }

        /// <summary>Boog over de helm van voor naar achter op afstand <paramref name="x"/> van het midden, op een deel van de hoogte.</summary>
        static List<Vector3> Arc(Vector3 center, Quaternion tilt, Vector3 radii, float x, float from, float to, float height)
        {
            var path = new List<Vector3>();
            for (int i = 0; i <= 8; i++)
            {
                float z = Mathf.Lerp(from, to, i / 8f);
                float h = 1f - (x / radii.x) * (x / radii.x) - (z / radii.z) * (z / radii.z);
                path.Add(center + tilt * new Vector3(x, radii.y * Mathf.Sqrt(Mathf.Max(0.02f, h)) * height, z));
            }
            return path;
        }

        static float[] Constant(float value, int count)
        {
            var values = new float[count];
            for (int i = 0; i < count; i++) values[i] = value;
            return values;
        }

        /// <summary>Kinriem: voor en achter het oor langs, onder het oor samen, en onder de kin door.</summary>
        static void Straps(Sdf sdf, CyclistGeometry g)
        {
            Vector3 H(float x, float y, float z) => g.HeadCenter + new Vector3(x, y, z);
            var radii = new[] { 0.003f, 0.003f, 0.003f };
            for (int side = -1; side <= 1; side += 2)
            {
                var join = H(0.064f * side, -0.05f, 0.01f);
                sdf.Chain(new[] { H(0.077f * side, 0.03f, 0.036f), H(0.072f * side, -0.01f, 0.024f), join }, radii, 0.002f);
                sdf.Chain(new[] { H(0.08f * side, 0.03f, -0.05f), H(0.072f * side, -0.025f, -0.026f), join }, radii, 0.002f);
                sdf.Chain(new[] { join, H(0.05f * side, -0.094f, 0.024f), H(0.018f * side, -0.116f, 0.046f), H(0f, -0.117f, 0.05f) }, Constant(0.0034f, 4), 0.003f);
            }
            sdf.Box(H(0.012f, -0.118f, 0.049f), Quaternion.identity, new Vector3(0.012f, 0.0045f, 0.008f), 0.003f, 0.003f); // gesp
        }

        // ---- Bril ----

        public static MeshData Glasses(CyclistGeometry g, int slots)
        {
            // Eén gebogen glas als dunne schaal om het gezicht: een ellipsoïde min een iets kleinere, met boven en onder
            // een strook eraf en een uitsparing voor de neus. Opzij lopen de randen door als zwarte pootjes naar de oren.
            var sdf = new Sdf();
            Vector3 H(float x, float y, float z) => g.HeadCenter + new Vector3(x, y, z);
            void Cut(Vector3 center, float pitch, Vector3 half) => sdf.Box(center, Quaternion.Euler(pitch, 0f, 0f), half, 0.002f, 0.003f, subtract: true);
            sdf.PaintAlong(H(0f, 0f, -0.06f), H(0f, 0f, 0.106f), new[] { 0.52f }, new[] { (int)CyclistSlot.Black, (int)CyclistSlot.Lens });
            sdf.Ellipsoid(H(0f, 0.01f, 0f), Quaternion.identity, new Vector3(0.09f, 0.08f, 0.109f), 0f);
            sdf.Ellipsoid(H(0f, 0.01f, 0f), Quaternion.identity, new Vector3(0.085f, 0.075f, 0.104f), 0f, subtract: true);
            Cut(H(0f, 0.08f, 0f), -4f, new Vector3(0.12f, 0.05f, 0.13f));      // boven
            Cut(H(0f, -0.056f, 0f), 6f, new Vector3(0.12f, 0.05f, 0.13f));       // onder
            Cut(H(0f, 0.01f, -0.06f), 0f, new Vector3(0.079f, 0.06f, 0.075f));   // achter
            Cut(H(0f, 0.01f, -0.13f), 0f, new Vector3(0.12f, 0.06f, 0.075f));    // achter de oren
            Cut(H(0f, 0.068f, -0.06f), 0f, new Vector3(0.12f, 0.05f, 0.072f));   // pootjes smal
            Cut(H(0f, -0.044f, -0.06f), 0f, new Vector3(0.12f, 0.05f, 0.072f));
            sdf.Ellipsoid(H(0f, -0.018f, 0.104f), Quaternion.identity, new Vector3(0.015f, 0.021f, 0.03f), 0.004f, subtract: true); // neus
            return SurfaceNets.Build(sdf, 0.0022f, slots);
        }
    }
}
