using System;
using System.IO;
using FietsApp.Training;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FietsApp.Editor
{
    /// <summary>
    /// Vaste opnames van de wereld vanuit de achtervolgcamera, om grafische wijzigingen voor en na te vergelijken.
    /// Werkt in de bewerkmodus: de wereld wordt daar ook opgebouwd. De renner staat erbij als hij in de scène zit.
    /// </summary>
    public static class WorldShots
    {
        /// <summary>Plekken op de route als deel van de lengte: dal, halverwege, boven de boomgrens, onderaan.</summary>
        public static readonly float[] DefaultFractions = { 0.15f, 0.55f, 0.75f, 0.9f };

        /// <summary>Schrijft <c>{prefix}{i}.png</c> in <paramref name="folder"/>, één per plek.</summary>
        public static void Capture(string folder, string prefix, float[] fractions = null, int width = 1600, int height = 900)
        {
            var route = Object.FindAnyObjectByType<RouteView>();
            fractions ??= DefaultFractions;
            using var shot = new Shot(folder, width, height);
            for (int i = 0; i < fractions.Length; i++)
            {
                var (position, forward) = At(route, fractions[i]);
                shot.PlaceRider(position, forward);
                shot.Take($"{prefix}{i}.png", position - forward * 4.8f + Vector3.up * 1.9f,
                    Quaternion.LookRotation(forward + Vector3.down * 0.08f));
            }
        }

        /// <summary>De renner van dichtbij: schuin achter, opzij en schuin voor; dan het hoofd en de rug, en staand op de pedalen. Op <paramref name="fraction"/> van de route.</summary>
        public static void CaptureRider(string folder, string prefix, float fraction = 0.15f, int width = 1600, int height = 900)
        {
            var route = Object.FindAnyObjectByType<RouteView>();
            using var shot = new Shot(folder, width, height);
            var (position, forward) = At(route, fraction);
            shot.PlaceRider(position, forward);
            var target = position + Vector3.up * 0.85f;
            var angles = new[] { 150f, 90f, 35f };
            for (int i = 0; i < angles.Length; i++)
            {
                var eye = target + Quaternion.Euler(0f, angles[i], 0f) * forward * 2.4f + Vector3.up * 0.35f;
                shot.Take($"{prefix}{i}.png", eye, Quaternion.LookRotation(target - eye));
            }

            void Detail(string name, float angle, float height, float distance, float up)
            {
                var focus = position + Vector3.up * height;
                var eye = focus + Quaternion.Euler(0f, angle, 0f) * forward * distance + Vector3.up * up;
                shot.Take($"{prefix}{name}.png", eye, Quaternion.LookRotation(focus - eye));
            }
            Detail("hoofd", 40f, 1.4f, 0.9f, 0.05f);
            Detail("gezicht", 20f, 1.45f, 0.6f, 0f);
            Detail("helm", 150f, 1.5f, 0.7f, 0.3f);
            Detail("rug", 160f, 1.15f, 1.3f, 0.6f);
            Detail("fiets", 95f, 0.42f, 1.3f, 0.15f);
            shot.StandUp();
            Detail("staand_opzij", 90f, 0.9f, 2.4f, 0.2f);
            Detail("staand_achter", 165f, 0.9f, 2.4f, 0.5f);
            Detail("staand_voor", 20f, 0.9f, 2.4f, 0.2f);
            // Van zitten naar staan in twaalf beelden, een twaalfde slag per beeld, op snelheid.
            for (int i = 0; i < 12; i++)
            {
                shot.Move(i / 8f, 1.1f + i * Mathf.PI / 6f, 7f);
                Detail($"beweging_{i:00}", 125f, 0.9f, 2.3f, 0.3f);
            }
            shot.Move(0f, 1.1f, 0f);
            foreach (BikeKind kind in Enum.GetValues(typeof(BikeKind)))
            {
                shot.Ride(new AvatarSettings { bike = (int)kind });
                shot.PlaceRider(position, forward);
                Detail($"fiets_{kind}", 80f, 0.75f, 2f, 0.2f);
            }
        }

        /// <summary>Plek op de weg en de rijrichting, met de helling mee.</summary>
        static (Vector3 position, Vector3 forward) At(RouteView view, float fraction)
        {
            float distance = view.Route.Length * fraction;
            var sample = view.Route.Sample(distance);
            var line = view.Line.At(distance, RouteView.Lane);
            return (new Vector3(line.X, sample.Elevation, line.Z), new Vector3(line.HeadingX, sample.GradePercent / 100f, line.HeadingZ).normalized);
        }

        /// <summary>Leent de hoofdcamera en de renner voor een paar opnames en zet alles daarna terug.</summary>
        sealed class Shot : IDisposable
        {
            readonly Camera _camera = Camera.main;
            readonly CyclistModel _rider = Object.FindAnyObjectByType<CyclistModel>();
            readonly RenderTexture _target;
            readonly Texture2D _image;
            readonly string _folder;
            readonly Vector3 _oldPosition;
            readonly Quaternion _oldRotation;

            public Shot(string folder, int width, int height)
            {
                _folder = folder;
                Directory.CreateDirectory(folder);
                _camera.transform.GetPositionAndRotation(out _oldPosition, out _oldRotation);
                _target = new RenderTexture(width, height, 24);
                _image = new Texture2D(width, height, TextureFormat.RGB24, false);
                if (!Application.isPlaying) Ride(new AvatarSettings());
            }

            /// <summary>Bouwt de renner in dit uiterlijk.</summary>
            public void Ride(AvatarSettings avatar)
            {
                if (_rider == null) return;
                _rider.Build(avatar);
                // Anders wordt de huid maar één keer per frame vervormd, ook als de houding tussen twee opnames verandert.
                foreach (var skin in _rider.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.forceMatrixRecalculationPerRender = true;
            }

            public void PlaceRider(Vector3 position, Vector3 forward)
            {
                if (_rider == null) return;
                _rider.transform.SetPositionAndRotation(position, Quaternion.LookRotation(forward));
                _rider.ShowStanding(0f);
                _rider.ShowCrank(1.1f);
            }

            public void Move(float standing, float crank, float speed)
            {
                if (_rider == null) return;
                _rider.SpeedMs = speed;
                _rider.ShowStanding(standing);
                _rider.ShowCrank(crank);
            }

            public void StandUp()
            {
                if (_rider != null) _rider.ShowStanding(1f);
            }

            public void Take(string file, Vector3 position, Quaternion rotation)
            {
                _camera.transform.SetPositionAndRotation(position, rotation);
                _camera.targetTexture = _target;
                // De eerste render na een verplaatsing gebruikt nog de oude cameraplek voor het wegsnijden; daarom twee keer.
                _camera.Render();
                _camera.Render();
                RenderTexture.active = _target;
                _image.ReadPixels(new Rect(0, 0, _target.width, _target.height), 0, 0);
                _image.Apply();
                File.WriteAllBytes(Path.Combine(_folder, file), _image.EncodeToPNG());
            }

            public void Dispose()
            {
                _camera.targetTexture = null;
                RenderTexture.active = null;
                _camera.transform.SetPositionAndRotation(_oldPosition, _oldRotation);
                Object.DestroyImmediate(_target);
                Object.DestroyImmediate(_image);
            }
        }
    }
}
