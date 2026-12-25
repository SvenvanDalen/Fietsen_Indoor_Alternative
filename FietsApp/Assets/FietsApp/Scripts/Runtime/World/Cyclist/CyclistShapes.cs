using System.Collections.Generic;
using FietsApp.Training;
using Unity.Mathematics;
using UnityEngine;

namespace FietsApp
{
    /// <summary>De vloeiende onderdelen van één renner op één soort fiets, klaar om meshes van te maken.</summary>
    public sealed class CyclistShapeData
    {
        public MeshData Body, Head, Helmet, Glasses, Shoe, Frame;
    }

    /// <summary>
    /// Beeldhouwt de renner en zijn frame als afstandsvelden (story 7.3): romp, ledematen en hoofd lopen vloeiend in
    /// elkaar over, de framebuizen krijgen afgeronde lassen. Het lichaam staat in de ruststand (rechterpedaal voor) en
    /// krijgt huidgewichten voor elf botten: romp, en per kant dij, scheen, bovenarm, onderarm en hand. Het hoofd met helm
    /// en bril is een eigen vorm (<see cref="CyclistHeadShapes"/>). Kleur hangt niet van de vorm af, dus de vormen worden per fietssoort één keer gemaakt en daarna hergebruikt.
    /// </summary>
    public static class CyclistShapes
    {
        public const int BoneTorso = 0, BoneThighRight = 1, BoneShinRight = 2, BoneThighLeft = 3, BoneShinLeft = 4,
            BoneUpperArmRight = 5, BoneForearmRight = 6, BoneHandRight = 7, BoneUpperArmLeft = 8, BoneForearmLeft = 9, BoneHandLeft = 10, BoneCount = 11;

        static readonly Dictionary<BikeKind, CyclistShapeData> Cache = new Dictionary<BikeKind, CyclistShapeData>();

        /// <summary>De vormen voor deze fiets; de eerste keer worden ze gemaakt (een fractie van een seconde).</summary>
        public static CyclistShapeData For(BikeKind kind)
        {
            if (!Cache.TryGetValue(kind, out var data)) Cache[kind] = data = Make(new CyclistGeometry(kind));
            return data;
        }

        /// <summary>Bouwt alle vormen voor één fiets (in Burst-jobs over alle processorkernen).</summary>
        public static CyclistShapeData Make(CyclistGeometry g)
        {
            int slots = (int)CyclistSlot.Count;
            var data = new CyclistShapeData
            {
                Body = Body(g, slots), Frame = Frame(g, slots), Head = CyclistHeadShapes.Head(g, slots),
                Helmet = CyclistHeadShapes.Helmet(g, slots), Glasses = CyclistHeadShapes.Glasses(g, slots), Shoe = Shoe(slots),
            };
            foreach (var part in new[] { data.Body, data.Head, data.Helmet, data.Glasses, data.Shoe, data.Frame }) SeamSmoother.Smooth(part);
            return data;
        }

        // ---- Lichaam ----

        static MeshData Body(CyclistGeometry g, int slots)
        {
            var sdf = new Sdf();
            Vector3 torsoDir = g.SpineUp, back = g.Back, spineStart = g.SpineStart;
            float spineLength = g.SpineLength;
            var torsoRotation = Quaternion.LookRotation(back, torsoDir); // y langs de romp, z naar de rug
            // Punt in de romp: f langs de wervelkolom, x opzij, z naar de rug.
            Vector3 T(float f, float x, float z) => g.Spine(f) + Vector3.right * x + back * z;

            sdf.Bone = BoneTorso;
            // Bekken en billen in de koersbroek.
            sdf.Paint((int)CyclistSlot.Shorts);
            sdf.Ellipsoid(g.Pelvis + new Vector3(0f, 0.025f, 0.05f), torsoRotation, new Vector3(0.105f, 0.086f, 0.08f), 0f);
            for (int side = -1; side <= 1; side += 2)
                sdf.Ellipsoid(g.Pelvis + new Vector3(0.05f * side, 0f, -0.002f), torsoRotation, new Vector3(0.049f, 0.066f, 0.05f), 0.035f);

            // Romp als een reeks ovale doorsneden van heup tot taille (breedte, diepte, verschuiving naar de rug), met
            // daarboven borstkas, schoudergordel en spieren; langs de rug: broek, shirt, band, shirt.
            sdf.PaintAlong(spineStart, spineStart + torsoDir * spineLength, new[] { 0.1f, 0.5f, 0.6f },
                new[] { (int)CyclistSlot.Shorts, (int)CyclistSlot.Jersey, (int)CyclistSlot.Accent, (int)CyclistSlot.Jersey });
            var sections = new[]
            {
                new Vector4(0.10f, 0.12f, 0.088f, 0f), new Vector4(0.24f, 0.122f, 0.084f, 0f), new Vector4(0.38f, 0.115f, 0.08f, -0.004f),
                new Vector4(0.52f, 0.121f, 0.087f, -0.008f),
            };
            for (int i = 0; i < sections.Length - 1; i++)
            {
                Vector4 a = sections[i], b = sections[i + 1];
                sdf.FlatCone(T(a.x, 0f, a.w), T(b.x, 0f, b.w), a.y, b.y, back, a.z / a.y, b.z / b.y, i == 0 ? 0.05f : 0.03f);
            }
            sdf.Ellipsoid(T(0.68f, 0f, -0.012f), torsoRotation, new Vector3(0.135f, 0.18f, 0.098f), 0.05f);   // borstkas
            sdf.Ellipsoid(T(0.88f, 0f, 0.0f), torsoRotation, new Vector3(0.146f, 0.08f, 0.088f), 0.05f);  // schoudergordel
            for (int side = -1; side <= 1; side += 2)
            {
                sdf.Ellipsoid(T(0.78f, 0.064f * side, -0.08f), torsoRotation, new Vector3(0.058f, 0.05f, 0.032f), 0.045f); // borstspier
                sdf.Ellipsoid(T(0.8f, 0.066f * side, 0.066f), torsoRotation, new Vector3(0.054f, 0.066f, 0.03f), 0.045f);     // schouderblad
                sdf.Ellipsoid(T(0.55f, 0.095f * side, 0.022f), torsoRotation, new Vector3(0.036f, 0.13f, 0.054f), 0.05f);      // brede rugspier
            }

            // Drie rugzakken met wat erin zit: een gelletje, een regenjasje en een reep.
            foreach (var (x, thick) in new[] { (-0.066f, 0.013f), (0f, 0.019f), (0.066f, 0.015f) })
                sdf.Ellipsoid(T(0.235f, x, 0.076f - 0.32f * Mathf.Abs(x)), torsoRotation * Quaternion.Euler(0f, x * 420f, 0f), new Vector3(0.03f, 0.052f, thick), 0.012f);

            // Monnikskapspieren van de nek naar de schouders, dan de deltaspieren.
            var neckBase = g.NeckBase;
            for (int side = -1; side <= 1; side += 2)
            {
                var (shoulder, elbow, _) = g.Arm(side > 0);
                sdf.FlatCone(T(0.95f, 0f, 0.03f), shoulder + Vector3.up * 0.016f + back * 0.008f, 0.046f, 0.032f, back, 0.6f, 0.8f, 0.06f);
                var upper = (elbow - shoulder).normalized;
                sdf.Bone = side > 0 ? BoneUpperArmRight : BoneUpperArmLeft;
                sdf.Ellipsoid(shoulder + Vector3.right * (0.01f * side) + upper * 0.025f, Quaternion.LookRotation(upper, back), new Vector3(0.04f, 0.04f, 0.064f), 0.045f);
                sdf.Bone = BoneTorso;
            }

            // De kraag, waar de nek uit steekt.
            var neckDir = (g.HeadCenter + new Vector3(0f, -0.045f, -0.036f) - neckBase).normalized;
            sdf.Paint((int)CyclistSlot.Jersey);
            sdf.Cone(neckBase - neckDir * 0.01f, neckBase + neckDir * 0.012f, 0.058f, 0.0535f, 0.025f);

            // Armen: biceps en triceps, elleboog, onderarm, en een hand in een handschoen zonder vingers om de remgreep.
            for (int side = -1; side <= 1; side += 2)
            {
                var (shoulder, elbow, hand) = g.Arm(side > 0);
                var upper = (elbow - shoulder).normalized;
                var wrist = hand - (hand - elbow).normalized * 0.055f;
                var lower = (wrist - elbow).normalized;
                var inside = Vector3.ProjectOnPlane(lower, upper).normalized; // kant van de biceps
                // Eén kleurlijn voor de hele arm: mouw, boord, huid en vanaf de pols de handschoen.
                var reach = hand - shoulder;
                float elbowAt = Vector3.Dot(elbow - shoulder, reach) / reach.sqrMagnitude;
                int boneUpper = side > 0 ? BoneUpperArmRight : BoneUpperArmLeft, boneFore = side > 0 ? BoneForearmRight : BoneForearmLeft;
                sdf.Bone = boneUpper;
                sdf.PaintAlong(shoulder, hand, new[] { 0.62f * elbowAt, 0.7f * elbowAt, 1f - 0.062f / reach.magnitude },
                    new[] { (int)CyclistSlot.Jersey, (int)CyclistSlot.Accent, (int)CyclistSlot.Skin, (int)CyclistSlot.Black });
                sdf.Cone(shoulder, elbow, 0.039f, 0.03f, 0.04f);
                sdf.Ellipsoid(Vector3.Lerp(shoulder, elbow, 0.55f) + inside * 0.014f, Quaternion.LookRotation(upper, inside), new Vector3(0.029f, 0.026f, 0.08f), 0.035f); // biceps
                sdf.Ellipsoid(Vector3.Lerp(shoulder, elbow, 0.42f) - inside * 0.016f, Quaternion.LookRotation(upper, inside), new Vector3(0.031f, 0.028f, 0.095f), 0.035f); // triceps
                sdf.Sphere(elbow - inside * 0.008f, 0.0285f, 0.03f);
                sdf.Bone = boneFore;
                sdf.FlatCone(elbow, wrist, 0.034f, 0.025f, Vector3.up, 1f, 0.72f, 0.03f);
                sdf.Ellipsoid(Vector3.Lerp(elbow, wrist, 0.28f) + inside * 0.006f, Quaternion.LookRotation(lower, inside), new Vector3(0.032f, 0.029f, 0.085f), 0.035f); // onderarmspier

                sdf.Bone = side > 0 ? BoneHandRight : BoneHandLeft;
                // Hand: de handpalm op de remgreep, vingers naar voren eroverheen gekruld, de duim aan de binnenkant.
                var q = Quaternion.Euler(-18f, 0f, 0f);
                Vector3 Hand(float x, float y, float z) => hand + q * new Vector3(x * side, y, z);
                sdf.FlatCone(wrist, Hand(0f, 0.004f, 0.012f), 0.026f, 0.034f, q * Vector3.up, 0.72f, 0.6f, 0.02f);
                sdf.Ellipsoid(Hand(0f, 0f, 0.012f), q, new Vector3(0.041f, 0.02f, 0.042f), 0.02f);
                var fingers = new[] { new Vector2(-0.025f, 0.075f), new Vector2(-0.008f, 0.08f), new Vector2(0.009f, 0.076f), new Vector2(0.025f, 0.062f) };
                foreach (var f in fingers)
                {
                    float k = f.y / 0.08f;
                    var path = new List<Vector3> { Hand(f.x, -0.002f, 0.04f), Hand(f.x, -0.012f * k, 0.04f + 0.024f * k), Hand(f.x, -0.036f * k, 0.04f + 0.036f * k), Hand(f.x * 0.95f, -0.056f * k, 0.04f + 0.028f * k) };
                    sdf.PaintAlong(path[0], path[3], new[] { 0.3f }, new[] { (int)CyclistSlot.Black, (int)CyclistSlot.Skin });
                    sdf.Chain(Smooth(path, 3), Smooth(new[] { 0.0085f, 0.008f, 0.0075f, 0.0068f }, 3), 0.01f);
                }
                var thumb = new List<Vector3> { Hand(-0.03f, -0.006f, -0.004f), Hand(-0.04f, -0.018f, 0.028f), Hand(-0.036f, -0.03f, 0.054f) };
                sdf.PaintAlong(thumb[0], thumb[2], new[] { 0.55f }, new[] { (int)CyclistSlot.Black, (int)CyclistSlot.Skin });
                sdf.Chain(Smooth(thumb, 3), Smooth(new[] { 0.013f, 0.0105f, 0.0092f }, 3), 0.015f);
            }

            // Benen in de ruststand, elk met een eigen dij- en scheenbot: dijspieren met de druppel boven de knie,
            // hamstrings, knieschijf, kuit met twee koppen en de achillespees.
            for (int side = 0; side < 2; side++)
            {
                bool right = side == 0;
                var inner = right ? Vector3.left : Vector3.right;
                var (hip, knee, ankle, _) = g.Leg(CyclistGeometry.RestCrank, right);
                var thighDir = (knee - hip).normalized;
                var shinDir = (ankle - knee).normalized;
                var under = Vector3.ProjectOnPlane(ankle - knee, thighDir).normalized; // hamstringkant
                var front = -under;
                var calfSide = Vector3.ProjectOnPlane(hip - knee, shinDir).normalized;
                var kneeFront = (front - calfSide).normalized;

                sdf.Bone = right ? BoneThighRight : BoneThighLeft;
                sdf.PaintAlong(hip, knee, new[] { 0.66f }, new[] { (int)CyclistSlot.Shorts, (int)CyclistSlot.Skin });
                sdf.Cone(hip, knee, 0.066f, 0.043f, 0.055f);
                var thighRotation = Quaternion.LookRotation(thighDir, front);
                sdf.Ellipsoid(Vector3.Lerp(hip, knee, 0.45f) + front * 0.022f - inner * 0.006f, thighRotation, new Vector3(0.057f, 0.048f, 0.19f), 0.05f); // dijspieren
                sdf.Ellipsoid(Vector3.Lerp(hip, knee, 0.8f) + front * 0.014f + inner * 0.03f, thighRotation, new Vector3(0.029f, 0.031f, 0.058f), 0.02f);   // druppel
                sdf.Ellipsoid(Vector3.Lerp(hip, knee, 0.62f) + front * 0.014f - inner * 0.031f, thighRotation, new Vector3(0.026f, 0.034f, 0.12f), 0.022f);  // buitenste dijspier
                sdf.Ellipsoid(Vector3.Lerp(hip, knee, 0.45f) + under * 0.02f, thighRotation, new Vector3(0.05f, 0.043f, 0.18f), 0.05f);               // hamstrings
                sdf.Sphere(knee + kneeFront * 0.004f, 0.045f, 0.03f);
                sdf.Ellipsoid(knee + kneeFront * 0.036f, Quaternion.LookRotation(kneeFront, thighDir - shinDir), new Vector3(0.022f, 0.026f, 0.012f), 0.02f); // knieschijf

                sdf.Bone = right ? BoneShinRight : BoneShinLeft;
                sdf.PaintAlong(knee, ankle, new[] { 0.62f, 0.66f, 0.68f, 0.72f },
                    new[] { (int)CyclistSlot.Skin, (int)CyclistSlot.Sock, (int)CyclistSlot.Accent, (int)CyclistSlot.Sock, (int)CyclistSlot.Sock });
                sdf.Cone(knee, ankle, 0.038f, 0.027f, 0.035f);
                var calfRotation = Quaternion.LookRotation(shinDir, calfSide);
                for (int head2 = -1; head2 <= 1; head2 += 2)
                    sdf.Ellipsoid(Vector3.Lerp(knee, ankle, 0.3f) + calfSide * 0.026f + Vector3.right * (0.014f * head2), calfRotation,
                        new Vector3(0.0275f, 0.036f, head2 == (right ? -1 : 1) ? 0.105f : 0.088f), 0.02f); // kuit, de binnenste kop loopt lager door
                sdf.Ellipsoid(Vector3.Lerp(knee, ankle, 0.33f) - calfSide * 0.012f + inner * -0.014f, calfRotation, new Vector3(0.018f, 0.022f, 0.12f), 0.018f); // scheenbeenspier
                sdf.Cone(Vector3.Lerp(knee, ankle, 0.5f) + calfSide * 0.02f, ankle + calfSide * 0.022f, 0.026f, 0.012f, 0.03f); // achillespees
            }

            return SurfaceNets.Build(sdf, 0.0045f, slots, BoneCount, 0.025f);
        }

        // ---- Schoen (in de ruimte van de voet: z vooruit, de enkel in de oorsprong) ----

        static MeshData Shoe(int slots)
        {
            var sdf = new Sdf();
            Quaternion level = Quaternion.identity;
            sdf.Paint((int)CyclistSlot.Shoe);
            sdf.Ellipsoid(new Vector3(0f, -0.016f, 0.045f), level, new Vector3(0.04f, 0.038f, 0.105f), 0f);                       // wreef
            sdf.Ellipsoid(new Vector3(-0.002f, -0.028f, 0.115f), Quaternion.Euler(8f, 0f, 0f), new Vector3(0.043f, 0.024f, 0.06f), 0.03f);  // bal van de voet
            sdf.Ellipsoid(new Vector3(0f, -0.031f, 0.148f), Quaternion.Euler(5f, 0f, 0f), new Vector3(0.036f, 0.0195f, 0.036f), 0.02f);      // neus
            sdf.Ellipsoid(new Vector3(0f, -0.014f, -0.032f), level, new Vector3(0.034f, 0.042f, 0.036f), 0.03f);                   // hiel
            sdf.FlatCone(new Vector3(0f, 0.002f, -0.012f), new Vector3(0f, 0.022f, -0.014f), 0.044f, 0.041f, Vector3.right, 0.84f, 0.012f); // rand om de enkel
            sdf.FlatCone(new Vector3(0f, 0.012f, 0.03f), new Vector3(0f, -0.004f, 0.105f), 0.02f, 0.014f, Vector3.up, 0.4f, 0.008f);        // tong
            sdf.Paint((int)CyclistSlot.Black);
            sdf.Ellipsoid(new Vector3(0f, 0.04f, -0.014f), level, new Vector3(0.031f, 0.022f, 0.036f), 0.003f, subtract: true);    // opening
            sdf.FlatCone(new Vector3(0f, -0.052f, -0.035f), new Vector3(0f, -0.052f, 0.06f), 0.034f, 0.036f, Vector3.up, 0.2f, 0.004f);     // carbonzool
            sdf.FlatCone(new Vector3(0f, -0.052f, 0.06f), new Vector3(0f, -0.049f, 0.145f), 0.036f, 0.034f, Vector3.up, 0.2f, 0.004f);
            sdf.Box(new Vector3(0f, -0.062f, 0.115f), level, new Vector3(0.03f, 0.005f, 0.035f), 0.004f, 0.003f);                  // schoenplaatje
            foreach (float z in new[] { 0.03f, 0.078f })
            {
                var dial = new Vector3(0.026f, 0.017f - (z - 0.03f) * 0.32f, z);
                var axis = new Vector3(0.6f, 0.8f, 0.1f).normalized;
                sdf.FlatCone(dial - axis * 0.004f, dial + axis * 0.0045f, 0.0105f, 0.0095f, Vector3.right, 1f, 0.001f);              // draaisluiting
                for (int lace = -1; lace <= 1; lace += 2)
                    sdf.Chain(Smooth(new List<Vector3> { dial, new Vector3(0f, dial.y + 0.0085f, z + 0.012f * lace), new Vector3(-0.028f, dial.y - 0.004f, z + 0.006f * lace) }, 4),
                        Smooth(new[] { 0.0018f, 0.0018f, 0.0018f }, 4), 0f);                                                      // veter
            }
            return SurfaceNets.Build(sdf, 0.0035f, slots);
        }

        // ---- Frame, vork, stuur en zadel ----

        static MeshData Frame(CyclistGeometry g, int slots)
        {
            var kind = g.Kind;
            bool aero = kind == BikeKind.Aero, classic = kind == BikeKind.Classic;
            float s = kind == BikeKind.Climbing ? 0.88f : classic ? 0.75f : kind == BikeKind.Gravel ? 1.08f : 1f;
            float weld = classic ? 0.006f : 0.016f; // klassieker: kleine moffen, carbon: brede overgangen
            var seatDir = (g.SeatTop - g.BottomBracket).normalized;
            var headUp = (g.HeadTop - g.HeadBottom).normalized;
            var sdf = new Sdf();
            sdf.Paint((int)CyclistSlot.Frame);

            void Main(Vector3 a, Vector3 b, float r, float depth = 2.3f)
            {
                if (aero) sdf.FlatCone(a, b, r * depth, r * depth, Vector3.right, 0.6f / depth, weld);
                else sdf.Cone(a, b, r * s, r * s, weld);
            }

            Main(g.HeadBottom - headUp * 0.015f, g.HeadTop + headUp * 0.01f, 0.024f, 1.5f);
            Main(g.SeatTop + seatDir * 0.005f, g.HeadTop - headUp * 0.035f, 0.016f, 1.6f);
            var downTop = g.HeadBottom + headUp * 0.025f; // onderbuis met strepen in de accentkleur, zoals het merk op een echte fiets
            sdf.PaintAlong(g.BottomBracket, downTop, new[] { 0.64f, 0.7f, 0.725f, 0.74f },
                new[] { (int)CyclistSlot.Frame, (int)CyclistSlot.Bottle, (int)CyclistSlot.Frame, (int)CyclistSlot.Bottle, (int)CyclistSlot.Frame });
            Main(g.BottomBracket, downTop, 0.022f);
            sdf.Paint((int)CyclistSlot.Frame);
            Main(g.BottomBracket, g.SeatTop + seatDir * 0.02f, 0.017f);
            sdf.Cone(g.BottomBracket + Vector3.left * 0.042f, g.BottomBracket + Vector3.right * 0.042f, 0.024f * s, 0.024f * s, weld);
            if (classic)
                foreach (var lug in new[] { g.SeatTop, g.HeadTop - headUp * 0.035f, g.HeadBottom + headUp * 0.025f })
                    sdf.Sphere(lug, 0.0175f, 0.008f);

            var stayTop = aero ? g.SeatTop - seatDir * 0.13f : g.SeatTop - seatDir * 0.015f;
            for (int side = -1; side <= 1; side += 2)
            {
                var axle = g.RearAxle + Vector3.right * (0.064f * side);
                var bb = g.BottomBracket + Vector3.right * (0.03f * side);
                var mid = Vector3.Lerp(bb, axle, 0.45f) + Vector3.right * (0.03f * side);
                sdf.Chain(new[] { bb, mid, axle }, new[] { 0.0125f * s, 0.011f * s, 0.008f * s }, weld);
                var top = stayTop + Vector3.right * (0.02f * side);
                var bend = Vector3.Lerp(top, axle, 0.6f) + Vector3.right * (0.03f * side);
                sdf.Chain(new[] { top, bend, axle }, new[] { 0.0095f * s, 0.0085f * s, 0.007f * s }, weld);
                sdf.Ellipsoid(axle, Quaternion.identity, new Vector3(0.006f, 0.017f, 0.02f), 0.01f); // uitval
            }

            // Voorvork, bij de klassieker verchroomd.
            sdf.Paint(classic ? (int)CyclistSlot.Metal : (int)CyclistSlot.Frame);
            var crown = g.HeadBottom - headUp * 0.022f;
            sdf.Ellipsoid(crown, Quaternion.identity, new Vector3(0.055f, 0.02f, 0.03f), weld);
            for (int side = -1; side <= 1; side += 2)
            {
                var top = crown + Vector3.right * (0.042f * side);
                var tip = g.FrontAxle + Vector3.right * (0.052f * side);
                var mid = Vector3.Lerp(top, tip, 0.55f) + new Vector3(0.006f * side, 0f, -0.012f);
                if (aero)
                {
                    sdf.FlatCone(top, mid, 0.024f, 0.02f, Vector3.right, 0.45f, 0.012f);
                    sdf.FlatCone(mid, tip, 0.02f, 0.012f, Vector3.right, 0.5f, 0.004f);
                }
                else sdf.Chain(new[] { top, mid, tip }, new[] { 0.016f * s, 0.012f * s, 0.008f * s }, 0.012f);
                sdf.Ellipsoid(tip, Quaternion.identity, new Vector3(0.005f, 0.014f, 0.016f), 0.008f);
            }

            // Stuurpen, stuur, remgrepen.
            sdf.Paint(classic ? (int)CyclistSlot.Metal : (int)CyclistSlot.Black);
            sdf.Cone(g.HeadTop, g.HeadTop + headUp * (classic ? 0.07f : 0.03f), classic ? 0.012f : 0.018f, classic ? 0.012f : 0.017f, 0.006f);
            if (classic) sdf.Cone(g.HeadTop + headUp * 0.065f, g.StemEnd, 0.011f, 0.011f, 0.008f);
            else sdf.FlatCone(g.HeadTop + headUp * 0.02f, g.StemEnd + Vector3.forward * 0.01f, 0.02f, 0.019f, Vector3.right, 0.85f, 0.008f);
            sdf.Paint((int)CyclistSlot.Black);
            sdf.Ellipsoid(g.StemEnd, Quaternion.identity, new Vector3(0.024f, 0.022f, 0.022f), 0.006f);
            float w = g.BarHalfWidth, flare = kind == BikeKind.Gravel ? 0.035f : 0.008f;
            var c = g.StemEnd;
            var right = new[]
            {
                c + new Vector3(0.0f, 0f, 0.002f), c + new Vector3(w * 0.6f, 0f, 0.004f), c + new Vector3(w * 0.9f, 0.001f, 0.012f), c + new Vector3(w, 0.004f, 0.045f),
                c + new Vector3(w, 0.004f, 0.085f), c + new Vector3(w + flare * 0.3f, -0.04f, 0.128f), c + new Vector3(w + flare * 0.7f, -0.105f, 0.12f),
                c + new Vector3(w + flare, -0.135f, 0.075f), c + new Vector3(w + flare, -0.135f, 0.005f),
            };
            for (int side = -1; side <= 1; side += 2)
            {
                var bar = new List<Vector3>();
                foreach (var p in right) bar.Add(side > 0 ? p : CyclistGeometry.Mirror(p));
                var radii = new float[bar.Count];
                for (int i = 0; i < radii.Length; i++) radii[i] = i < 2 ? 0.0155f - i * 0.002f : 0.0125f;
                sdf.Chain(Smooth(bar, 4), Smooth(radii, 4), 0.004f);

                var hood = side > 0 ? g.HoodRight : CyclistGeometry.Mirror(g.HoodRight);
                sdf.Ellipsoid(hood + new Vector3(0f, 0.002f, 0.002f), Quaternion.Euler(-25f, 0f, 0f), new Vector3(0.016f, 0.021f, 0.042f), 0.012f);
                sdf.Ellipsoid(hood + new Vector3(0f, 0.016f, 0.036f), Quaternion.Euler(-40f, 0f, 0f), new Vector3(0.012f, 0.012f, 0.016f), 0.01f); // knop
                sdf.Paint((int)CyclistSlot.Metal);
                sdf.Chain(Smooth(new List<Vector3> { hood + new Vector3(0f, 0.004f, 0.045f), hood + new Vector3(0f, -0.04f, 0.07f), hood + new Vector3(0.004f * side, -0.1f, 0.065f), hood + new Vector3(0.008f * side, -0.13f, 0.045f) }, 3),
                    Smooth(new[] { 0.0095f, 0.009f, 0.0082f, 0.0068f }, 3), 0.004f);
                sdf.Paint((int)CyclistSlot.Black);
            }

            // Zadelpen en zadel: breed achter, smalle neus, licht hol in het midden.
            var postTop = g.SaddleTop - Vector3.up * 0.022f;
            if (aero) sdf.FlatCone(g.SeatTop, postTop, 0.022f, 0.022f, Vector3.right, 0.5f, 0.006f);
            else
            {
                sdf.Paint(classic ? (int)CyclistSlot.Metal : (int)CyclistSlot.Black);
                sdf.Cone(g.SeatTop, postTop, 0.0135f, 0.0135f, 0.006f);
                sdf.Paint((int)CyclistSlot.Black);
            }
            var saddle = g.SaddleTop + new Vector3(0f, -0.012f, 0f);
            sdf.FlatCone(saddle + new Vector3(0f, 0.004f, -0.115f), saddle + new Vector3(0f, -0.002f, -0.03f), 0.066f, 0.058f, Vector3.up, 0.24f, 0f);
            sdf.FlatCone(saddle + new Vector3(0f, -0.002f, -0.03f), saddle + new Vector3(0f, -0.003f, 0.06f), 0.058f, 0.026f, Vector3.up, 0.38f, 0.025f);
            sdf.FlatCone(saddle + new Vector3(0f, -0.003f, 0.06f), saddle + new Vector3(0f, -0.006f, 0.125f), 0.026f, 0.018f, Vector3.up, 0.4f, 0.02f);

            // Twee bidons (los van het frame) met dop en knijprand; de houders maakt CyclistDrivetrain.
            foreach (var (foot, along, _) in g.Bottles())
            {
                const float r = CyclistGeometry.BottleRadius;
                sdf.Paint((int)CyclistSlot.Bottle);
                sdf.Cone(foot + along * 0.012f, foot + along * 0.085f, r - 0.003f, r - 0.002f, 0f);
                sdf.Cone(foot + along * 0.085f, foot + along * 0.1f, r - 0.005f, r - 0.005f, 0.004f); // greep
                sdf.Cone(foot + along * 0.1f, foot + along * 0.135f, r - 0.002f, r - 0.004f, 0.004f);
                sdf.Paint((int)CyclistSlot.Black);
                sdf.Cone(foot + along * 0.145f, foot + along * 0.152f, 0.032f, 0.027f, 0.002f);
                sdf.Cone(foot + along * 0.172f, foot + along * 0.19f, 0.0125f, 0.0105f, 0.004f);
            }

            // Fietscomputer op een houder voor het stuur.
            sdf.Paint((int)CyclistSlot.Black);
            sdf.Cone(g.StemEnd, g.StemEnd + new Vector3(0f, 0.012f, 0.055f), 0.007f, 0.006f, 0.004f);
            sdf.Box(g.StemEnd + new Vector3(0f, 0.022f, 0.072f), Quaternion.Euler(-8f, 0f, 0f), new Vector3(0.026f, 0.0085f, 0.041f), 0.006f, 0.002f);
            sdf.Paint((int)CyclistSlot.Lens);
            sdf.Box(g.StemEnd + new Vector3(0f, 0.0285f, 0.074f), Quaternion.Euler(-8f, 0f, 0f), new Vector3(0.021f, 0.004f, 0.031f), 0.002f, 0f);

            // Remmen.
            sdf.Paint((int)CyclistSlot.Black);
            if (classic || kind == BikeKind.Climbing)
            {
                sdf.Paint((int)CyclistSlot.Metal);
                sdf.Ellipsoid(crown + new Vector3(0f, -0.012f, 0.035f), Quaternion.identity, new Vector3(0.05f, 0.02f, 0.014f), 0.006f);
                sdf.Ellipsoid(Vector3.Lerp(stayTop, g.RearAxle, 0.35f) + Vector3.forward * 0.006f, Quaternion.identity, new Vector3(0.05f, 0.02f, 0.014f), 0.006f);
            }
            else
            {
                sdf.Ellipsoid(g.FrontAxle + new Vector3(-0.06f, 0.06f, -0.06f), Quaternion.identity, new Vector3(0.012f, 0.03f, 0.04f), 0.008f);
                sdf.Ellipsoid(g.RearAxle + new Vector3(-0.07f, 0.06f, 0.05f), Quaternion.identity, new Vector3(0.012f, 0.03f, 0.04f), 0.008f);
            }

            return SurfaceNets.Build(sdf, 0.0035f, slots);
        }

        /// <summary>Catmull-Rom tussenpunten, zodat een keten van kegels een vloeiende bocht wordt.</summary>
        static List<Vector3> Smooth(IList<Vector3> controls, int steps)
        {
            var points = new List<Vector3>();
            for (int i = 0; i < controls.Count - 1; i++)
            {
                Vector3 p0 = controls[Mathf.Max(i - 1, 0)], p1 = controls[i], p2 = controls[i + 1], p3 = controls[Mathf.Min(i + 2, controls.Count - 1)];
                for (int k = 0; k < steps; k++)
                {
                    float t = k / (float)steps;
                    points.Add(0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * (t * t) + (3f * p1 - p0 - 3f * p2 + p3) * (t * t * t)));
                }
            }
            points.Add(controls[controls.Count - 1]);
            return points;
        }

        static List<float> Smooth(IList<float> radii, int steps)
        {
            var result = new List<float>();
            for (int i = 0; i < radii.Count - 1; i++)
                for (int k = 0; k < steps; k++) result.Add(Mathf.Lerp(radii[i], radii[i + 1], k / (float)steps));
            result.Add(radii[radii.Count - 1]);
            return result;
        }
    }
}
