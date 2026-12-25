using UnityEngine;

namespace FietsApp
{
    /// <summary>
    /// Wanneer de renner uit het zadel gaat: op steile stukken om de zoveel tijd, vaker en langer naarmate het steiler
    /// is, en nooit terwijl hij niet of heel licht trapt. Verloopt zacht tussen zitten (0) en staan (1).
    /// </summary>
    public sealed class StandingRhythm
    {
        const float Cycle = 50f;                       // s: zitten en staan samen
        const float FromGrade = 6f, FullGrade = 14f;   // %: begint te staan; staat het meest
        const float LeastShare = 0.15f, MostShare = 0.55f;
        const float LowestCadence = 25f, HighestCadence = 95f;
        const float ChangeTime = 1.1f;                 // s om op te staan of te gaan zitten

        float _phase, _linear;

        /// <summary>0 = zit, 1 = staat op de pedalen.</summary>
        public float Amount => Mathf.SmoothStep(0f, 1f, _linear);

        public void Update(float deltaTime, float gradePercent, float cadenceRpm)
        {
            bool stands = false;
            if (gradePercent < FromGrade) _phase = 0f;
            else if (cadenceRpm >= LowestCadence && cadenceRpm <= HighestCadence)
            {
                _phase = Mathf.Repeat(_phase + deltaTime / Cycle, 1f);
                float share = Mathf.Lerp(LeastShare, MostShare, Mathf.InverseLerp(FromGrade, FullGrade, gradePercent));
                stands = _phase > 1f - share; // de cyclus begint zittend
            }
            _linear = Mathf.MoveTowards(_linear, stands ? 1f : 0f, deltaTime / ChangeTime);
        }

        /// <summary>Zet de houding vast, voor een stilstaand beeld.</summary>
        public void Set(float amount) => _linear = Mathf.Clamp01(amount);
    }
}
