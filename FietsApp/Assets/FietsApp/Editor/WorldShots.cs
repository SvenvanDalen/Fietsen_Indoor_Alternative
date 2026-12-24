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
            var route = Object.FindAnyObjectByType<RouteView>().Route;
            fractions ??= DefaultFractions;
            using var shot = new Shot(folder, width, height);
            for (int i = 0; i < fractions.Length; i++)
            {
                var (position, forward) = At(route, fractions[i]);
                shot.PlaceRider(position, forward);
                shot.Take($"{prefix}{i}.png", position - forward * 7f + Vector3.up * 2.6f,
                    Quaternion.LookRotation(forward + Vector3.down * 0.08f));
            }
        }

        /// <summary>De renner van dichtbij: schuin achter, opzij en schuin voor, op <paramref name="fraction"/> van de route.</summary>
        public static void CaptureRider(string folder, string prefix, float fraction = 0.15f, int width = 1600, int height = 900)
        {
            var route = Object.FindAnyObjectByType<RouteView>().Route;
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
        }

        /// <summary>Plek op de weg en de rijrichting, met de helling mee.</summary>
        static (Vector3 position, Vector3 forward) At(FietsApp.World.Route route, float fraction)
        {
            var sample = route.Sample(route.Length * fraction);
            return (new Vector3(sample.X, sample.Elevation, sample.Z), new Vector3(sample.HeadingX, sample.GradePercent / 100f, sample.HeadingZ).normalized);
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
                if (_rider != null && !Application.isPlaying) _rider.Build(new AvatarSettings());
            }

            public void PlaceRider(Vector3 position, Vector3 forward)
            {
                if (_rider == null) return;
                _rider.transform.SetPositionAndRotation(position, Quaternion.LookRotation(forward));
                _rider.ShowCrank(1.1f);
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
