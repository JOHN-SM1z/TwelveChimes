using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace TwelveChimes.EditorTools
{
    // Phase 10: the app's icon, taken from the game's own Momiq and star. Art/UI/AppIcon.png; a painted one can replace it.
    public static partial class Stage1GreyboxBuilder
    {
        private const string IconPath = UiArtDir + "/AppIcon.png";
        private const int IconSize = 1024, IconFine = 2;
        private const float IconMargin = 0.055f, IconRound = 0.21f; // shares of its size; the corners are see-through

        [MenuItem("Tools/Twelve Chimes/Draw the App Icon")]
        private static void DrawIconFromMenu()
        {
            string why = WhyNoPhotos();
            EditorUtility.DisplayDialog("App icon", why ?? DrawIcon(), "OK");
        }

        public static string DrawIcon()
        {
            // Far away from the room, so nothing else gets into the picture.
            Vector3 place = new Vector3(4000f, 0f, 0f), face = place + new Vector3(0f, 8.1f, 0f);
            Color[] figure;
            using (var s = new PhotoStage())
            {
                s.Lamps(0f, 0f, new Color(0.3f, 0.27f, 0.33f));
                s.Momiq(place, Quaternion.Euler(0f, 4f, 0f), 10f);
                Transform star = s.Star(face + new Vector3(0f, 0.55f, -2.6f), Quaternion.identity, 1.62f);
                star.GetComponent<MeshRenderer>().sharedMaterials = new[] { s.Dye("RM_StarGlass", new Color(1f, 0.72f, 0.2f), new Color(1f, 0.55f, 0.1f) * 0.85f), s.Dye("RM_Brass", new Color(1f, 0.8f, 0.4f), new Color(0.6f, 0.36f, 0.1f)) };
                s.Shine(face + new Vector3(9f, 9f, 17f), face, 1500f, 4300f, 60f, 60f);   // from the front
                s.Shine(face + new Vector3(-13f, 5f, 7f), face, 420f, 6800f, 60f, 60f, false);
                s.Shine(face + new Vector3(4f, 7f, -11f), face, 2600f, 2700f, 60f, 70f, false); // the star's light on his shoulders
                s.Shine(face + new Vector3(-6f, 6f, -10f), face, 2000f, 2700f, 60f, 70f, false);
                figure = IconPicture(face + new Vector3(0f, -0.4f, 27f), face + new Vector3(0f, 0.05f, 0f), 14.5f);
            }

            var icon = new Texture2D(IconSize, IconSize, TextureFormat.RGBA32, false);
            var pixels = new Color[IconSize * IconSize];
            Color night = new Color(0.05f, 0.075f, 0.17f), dusk = new Color(0.36f, 0.09f, 0.1f), gold = new Color(1f, 0.66f, 0.25f);
            for (int y = 0; y < IconSize; y++)
            for (int x = 0; x < IconSize; x++)
            {
                float u = (x + 0.5f) / IconSize, v = (y + 0.5f) / IconSize;
                Color back = Color.Lerp(dusk, night, Mathf.SmoothStep(0f, 1f, v * 0.95f));
                float glow = Mathf.Exp(-6f * ((u - 0.5f) * (u - 0.5f) + (v - 0.57f) * (v - 0.57f)));
                back += gold * (0.5f * glow * glow);
                Color f = figure[y * IconSize + x];
                Color c = Color.Lerp(back, f, f.a);
                // The rounded card.
                float half = 0.5f - IconMargin, qx = Mathf.Max(Mathf.Abs(u - 0.5f) - half + IconRound, 0f), qy = Mathf.Max(Mathf.Abs(v - 0.5f) - half + IconRound, 0f);
                float outside = Mathf.Sqrt(qx * qx + qy * qy) - IconRound;
                c = Color.Lerp(c, gold * 0.85f, 0.75f * Mathf.Clamp01(1f - Mathf.Abs(outside + 0.008f) * 130f)); // a thin golden line
                c.a = Mathf.Clamp01(0.5f - outside * IconSize);
                if (c.a <= 0f) c = Color.clear;
                pixels[y * IconSize + x] = c;
            }
            icon.SetPixels(pixels);
            File.WriteAllBytes(IconPath, icon.EncodeToPNG());
            Object.DestroyImmediate(icon);
            AssetDatabase.ImportAsset(IconPath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(IconPath);
            importer.textureType = TextureImporterType.Default;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed; // icons are made smaller from this one
            importer.maxTextureSize = IconSize;
            importer.SaveAndReimport();
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath) }, IconKind.Any);
            AssetDatabase.SaveAssets();
            return "The icon is ready: " + IconPath;
        }

        // The figure alone, see-through around it, in screen colours.
        private static Color[] IconPicture(Vector3 eye, Vector3 at, float fieldOfView)
        {
            const int size = IconSize * IconFine;
            var go = new GameObject("PhotoCamera") { hideFlags = HideFlags.HideAndDontSave };
            var film = new RenderTexture(size, size, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { antiAliasing = 4 };
            var read = new Texture2D(size, size, TextureFormat.RGBAHalf, false, true);
            RenderTexture before = RenderTexture.active;
            try
            {
                var cam = go.AddComponent<Camera>();
                cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(at - eye));
                cam.fieldOfView = fieldOfView;
                cam.nearClipPlane = 1f;
                cam.farClipPlane = 100f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.clear;
                cam.allowHDR = cam.allowMSAA = true;
                cam.targetTexture = film;
                cam.GetUniversalAdditionalCameraData().renderPostProcessing = false;
                cam.Render();
                RenderTexture.active = film;
                read.ReadPixels(new Rect(0, 0, size, size), 0, 0);
                read.Apply();
                Color[] fine = read.GetPixels(), picture = new Color[IconSize * IconSize];
                for (int y = 0; y < IconSize; y++)
                for (int x = 0; x < IconSize; x++)
                {
                    Color sum = Color.clear;
                    float cover = 0f;
                    for (int j = 0; j < IconFine; j++)
                    for (int i = 0; i < IconFine; i++)
                    {
                        Color c = fine[(y * IconFine + j) * size + x * IconFine + i];
                        float a = Mathf.Clamp01(c.a);
                        sum += c; // around the edge the colour is already mixed with nothing
                        cover += a;
                    }
                    if (cover <= 0f) continue;
                    picture[y * IconSize + x] = new Color(Screenlike(sum.r / cover), Screenlike(sum.g / cover), Screenlike(sum.b / cover), cover / (IconFine * IconFine));
                }
                return picture;
            }
            finally
            {
                RenderTexture.active = before;
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(film);
                Object.DestroyImmediate(read);
            }
        }

        private static float Screenlike(float x) => Mathf.Pow(Mathf.Clamp01(x * (2.51f * x + 0.03f) / (x * (2.43f * x + 0.59f) + 0.14f)), 1f / 2.2f);
    }
}
