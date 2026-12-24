using System;
using System.Globalization;
using System.Linq;
using FietsApp.Training;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FietsApp.Editor
{
    /// <summary>
    /// Maakt de opnames van <see cref="WorldShots"/> vanaf de opdrachtregel, met de renner erbij. Zonder
    /// <c>-nographics</c>, want er wordt echt getekend:
    /// <c>Unity.exe -batchmode -quit -projectPath FietsApp -executeMethod FietsApp.Editor.WorldShotsBatch.Run
    /// -shots map [-shots-climb id,id] [-shots-at 0.15,0.5] [-shots-prefix na]</c>
    /// </summary>
    public static class WorldShotsBatch
    {
        const string Scene = "Assets/Scenes/SampleScene.unity";

        public static void Run()
        {
            EditorSceneManager.OpenScene(Scene);
            string folder = Argument("-shots") ?? throw new ArgumentException("-shots <map> ontbreekt");
            string prefix = Argument("-shots-prefix") ?? "";
            var fractions = Argument("-shots-at")?.Split(',').Select(f => float.Parse(f, CultureInfo.InvariantCulture)).ToArray();
            var route = Object.FindAnyObjectByType<RouteView>();

            foreach (string id in (Argument("-shots-climb") ?? "MontVentoux_Bedoin").Split(','))
            {
                route.SetClimb(ClimbLibrary.Find(id) ?? throw new ArgumentException($"Onbekende klim {id}"));
                WorldShots.Capture(folder, $"{prefix}{id}_", fractions);
            }
            WorldShots.CaptureRider(folder, $"{prefix}renner_");
            Debug.Log($"[Opnames] klaar in {folder}");
        }

        static string Argument(string name)
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }
    }
}
