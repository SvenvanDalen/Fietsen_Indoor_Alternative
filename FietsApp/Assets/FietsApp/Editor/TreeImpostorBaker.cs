using System.IO;
using FietsApp.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace FietsApp.Editor
{
    /// <summary>
    /// Maakt de plaatjes van verre bomen (shader FietsApp/BoomVer) uit dezelfde modellen die dichtbij staan. Opnieuw
    /// draaien na een wijziging in TreeMeshes of de atlas: menu FietsApp, of
    /// <c>-executeMethod FietsApp.Editor.TreeImpostorBaker.Bake</c>.
    /// </summary>
    public static class TreeImpostorBaker
    {
        const string Output = "Assets/FietsApp/Textures/Bomen/Bomen_Ver.png";
        const string TreeMaterial = "Assets/FietsApp/Materials/Boom.mat";
        const int Cell = 512, Species = 4, Oversample = 4;

        [MenuItem("FietsApp/Plaatjes van verre bomen maken")]
        public static void Bake()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(TreeMaterial);
            var large = new RenderTexture(Cell * Species * Oversample, Cell * Oversample, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var small = new RenderTexture(Cell * Species, Cell, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var half = new RenderTexture(Cell * Species * 2, Cell * 2, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var image = new Texture2D(Cell * Species, Cell, TextureFormat.RGBA32, false);
            var commands = new CommandBuffer();
            commands.SetRenderTarget(large);
            commands.ClearRenderTarget(true, true, Color.clear);
            for (int i = 0; i < Species; i++)
            {
                var mesh = TreeMeshes.Tree((TreeSpecies)i);
                float height = TreeMeshes.Heights[i], side = height * 1.04f; // zelfde uitsnede als in de shader
                var projection = Matrix4x4.Ortho(-side / 2f, side / 2f, -0.02f * height, side - 0.02f * height, 0.1f, 100f);
                var view = Matrix4x4.Scale(new Vector3(1f, 1f, -1f)) * Matrix4x4.Translate(new Vector3(0f, 0f, 50f));
                commands.SetViewport(new Rect(i * Cell * Oversample, 0, Cell * Oversample, Cell * Oversample));
                commands.SetViewProjectionMatrices(view, projection);
                commands.DrawMesh(mesh, Matrix4x4.identity, material, 0, material.FindPass("Plaatje"));
            }
            Graphics.ExecuteCommandBuffer(commands);
            Graphics.Blit(large, half); // in twee stappen, zodat elke pixel meetelt
            Graphics.Blit(half, small);
            RenderTexture.active = small;
            image.ReadPixels(new Rect(0, 0, small.width, small.height), 0, 0);
            RenderTexture.active = null;
            Unpremultiply(image);
            File.WriteAllBytes(Output, image.EncodeToPNG());
            foreach (var o in new Object[] { large, small, half, image }) Object.DestroyImmediate(o);
            AssetDatabase.ImportAsset(Output);
            Debug.Log($"Plaatjes van verre bomen: {Output}");
        }

        /// <summary>Het verkleinen mengt de rand met zwart; deel dat er weer uit, anders krijgen de bomen een donkere zoom.</summary>
        static void Unpremultiply(Texture2D image)
        {
            var pixels = image.GetPixels();
            for (int i = 0; i < pixels.Length; i++)
            {
                float a = pixels[i].a;
                if (a <= 0f) continue;
                var c = pixels[i].linear; // de middeling gebeurde in lineaire kleur
                pixels[i] = new Color(c.r / a, c.g / a, c.b / a, 1f).gamma;
                pixels[i].a = a;
            }
            image.SetPixels(pixels);
        }
    }
}
