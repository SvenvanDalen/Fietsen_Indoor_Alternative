using FietsApp.Training;
using NUnit.Framework;
using UnityEngine;

namespace FietsApp.Tests
{
    /// <summary>Zitten en staan van de renner (story 7.3).</summary>
    public class RiderPostureTests
    {
        /// <summary>Een heel eind fietsen op vaste helling en cadans; geeft de fractie van de tijd die hij staat.</summary>
        static float ShareStanding(float grade, float cadence)
        {
            var rhythm = new StandingRhythm();
            int standing = 0;
            for (int i = 0; i < 6000; i++) // tien minuten
            {
                rhythm.Update(0.1f, grade, cadence);
                if (rhythm.Amount > 0.5f) standing++;
            }
            return standing / 6000f;
        }

        [Test]
        public void Rider_StandsMoreOnSteeperRoads()
        {
            Assert.AreEqual(0f, ShareStanding(3f, 80f), "vlak: blijft zitten");
            Assert.AreEqual(0f, ShareStanding(12f, 0f), "freewheelen: blijft zitten");
            float medium = ShareStanding(8f, 75f), steep = ShareStanding(14f, 65f);
            Assert.That(medium, Is.InRange(0.15f, 0.35f));
            Assert.That(steep, Is.InRange(0.45f, 0.6f));
        }

        /// <summary>In elke stand blijven de voeten op de pedalen en de handen op het stuur: nergens is een been of arm te kort.</summary>
        [Test]
        public void Limbs_ReachWhileStandingUp()
        {
            foreach (BikeKind kind in System.Enum.GetValues(typeof(BikeKind)))
            {
                var g = new CyclistGeometry(kind);
                for (float standing = 0f; standing <= 1f; standing += 0.125f)
                    for (int degree = 0; degree < 360; degree += 5)
                    {
                        float angle = degree * Mathf.Deg2Rad;
                        var posture = g.Posture(angle, standing, 0.6f);
                        foreach (bool right in new[] { true, false })
                        {
                            Vector3 Side(Vector3 v) => right ? v : CyclistGeometry.Mirror(v);
                            var (hip, _, ankle, _) = g.Leg(angle, right, posture.OnTorso(Side(g.HipRight)));
                            var (shoulder, _, hand) = g.Arm(right, posture.OnTorso(Side(g.ShoulderRight)));
                            string where = $"{kind}, staand {standing}, {degree}°";
                            Assert.Less(Vector3.Distance(hip, ankle), (g.Thigh + g.Shin) * 0.995f, $"been, {where}");
                            Assert.Less(Vector3.Distance(shoulder, hand), (g.UpperArm + g.Forearm) * 0.995f, $"arm, {where}");
                        }
                    }
            }
        }

        [Test]
        public void Standing_BringsTheRiderOverThePedals()
        {
            var g = new CyclistGeometry(BikeKind.Allround);
            var sits = g.Posture(0f, 0f, 0f);
            var stands = g.Posture(0f, 1f, 0f);
            Assert.Less(Mathf.Abs(stands.OnTorso(g.Pelvis).z - g.BottomBracket.z), 0.12f, "bekken boven de trapas");
            Assert.Greater(stands.OnTorso(g.ShoulderCenter).y, sits.OnTorso(g.ShoulderCenter).y + 0.05f, "schouders hoger");
            Assert.AreEqual(0f, g.Posture(1f, 0f, 0f).BikeRoll, 1e-4f, "zittend blijft de fiets recht");
            Assert.Greater(g.Posture(Mathf.PI / 2f, 1f, 0f).BikeRoll, 3f, "duwt rechts, dan helt de fiets naar links");
        }
    }
}
