using System.IO;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace TwelveChimes.EditorTools
{
    /// <summary>
    /// A camera and a darkroom: takes one picture of the scene as it stands and prints it the way photographs looked in its
    /// time, on paper with a border. Used for the memories (Stage1GreyboxBuilder.Photos.cs). A picture that is already there
    /// stays as it is, so a painted one can replace it.
    /// </summary>
    public static class PhotoLab
    {
        public enum Film
        {
            BlackWhite, // warm grey paper with a wavy edge, grain, scratches
            Faded,      // colour film whose blue is long gone
            Print,      // flash and an orange date in the corner
            Phone,      // sharp and clean
        }

        public const string Dir = "Assets/_Project/Art/Photographs";
        /// <summary>The whole print, and how much of each side is paper.</summary>
        public const int Width = 960, Height = 660, Border = 30;
        // The album page the prints lie on. It shows outside the wavy edge, so the card has to use the same colour.
        public static readonly Color Page = new Color(0.16f, 0.13f, 0.115f);

        private const int ImageWidth = Width - 2 * Border, ImageHeight = Height - 2 * Border, Fine = 2; // taken twice as fine as it is printed
        private const int JpgQuality = 88;
        private const float MiddleGrey = 0.085f; // what the light meter aims for

        public static string PathOf(int year) => $"{Dir}/Memory{year}.jpg";

        /// <param name="brighter">In stops: 1 = twice as bright as the automatic exposure.</param>
        public static void Take(Vector3 eye, Vector3 at, float fieldOfView, float tilt, Film film, float brighter, string date, int seed, string path)
        {
            Color[] light = Expose(eye, at, fieldOfView, tilt);
            Color[] print = Develop(light, film, brighter, date, seed);
            Directory.CreateDirectory(Dir);
            var paper = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            paper.SetPixels(print);
            File.WriteAllBytes(path, paper.EncodeToJPG(JpgQuality));
            Object.DestroyImmediate(paper);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = true; // the album shows it small
            importer.ignoreMipmapLimit = true; // sharp on the quality level Low, too
            importer.maxTextureSize = 1024;
            importer.SaveAndReimport();
        }

        // ---------------- The camera ----------------

        private static Color[] Expose(Vector3 eye, Vector3 at, float fieldOfView, float tilt)
        {
            const int w = ImageWidth * Fine, h = ImageHeight * Fine;
            var go = new GameObject("PhotoCamera") { hideFlags = HideFlags.HideAndDontSave };
            var film = new RenderTexture(w, h, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { antiAliasing = 4 };
            RenderTexture before = RenderTexture.active;
            var read = new Texture2D(w, h, TextureFormat.RGBAHalf, false, true);
            try
            {
                var cam = go.AddComponent<Camera>();
                cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(at - eye) * Quaternion.Euler(0f, 0f, tilt));
                cam.fieldOfView = fieldOfView;
                cam.nearClipPlane = 3f;
                cam.farClipPlane = 900f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.black;
                cam.allowHDR = cam.allowMSAA = true;
                cam.targetTexture = film;
                cam.GetUniversalAdditionalCameraData().renderPostProcessing = false; // the darkroom does that
                cam.Render();
                RenderTexture.active = film;
                read.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                read.Apply();
                Color[] fine = read.GetPixels(), light = new Color[ImageWidth * ImageHeight];
                Parallel.For(0, ImageHeight, y =>
                {
                    for (int x = 0; x < ImageWidth; x++)
                    {
                        Color sum = Color.clear;
                        for (int j = 0; j < Fine; j++) for (int i = 0; i < Fine; i++) sum += fine[(y * Fine + j) * w + x * Fine + i];
                        light[y * ImageWidth + x] = sum / (Fine * Fine);
                    }
                });
                return light;
            }
            finally
            {
                RenderTexture.active = before;
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(film);
                Object.DestroyImmediate(read);
            }
        }

        // ---------------- The darkroom ----------------

        private static Color[] Develop(Color[] light, Film film, float brighter, string date, int seed)
        {
            const int w = ImageWidth, h = ImageHeight;
            // As a light meter does it: the middle counts more, and dark corners don't count for ever.
            double sum = 0, count = 0;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w - 0.5f, v = (y + 0.5f) / h - 0.5f, weight = Mathf.Exp(-(u * u + v * v) * 5f);
                sum += Mathf.Log(Mathf.Clamp(Grey(light[y * w + x]), 0.004f, 4f)) * weight;
                count += weight;
            }
            float exposure = MiddleGrey / Mathf.Exp((float)(sum / count)) * Mathf.Pow(2f, brighter);

            // Bright spots bleed into the film around them.
            float bleed = film == Film.Phone ? 0.1f : film == Film.Print ? 0.16f : 0.3f;
            Color[] glow = Glow(light, exposure);
            bool old = film == Film.BlackWhite || film == Film.Faded;
            float soft = film == Film.BlackWhite ? 0.75f : film == Film.Faded ? 0.6f : film == Film.Print ? 0.25f : 0f;
            float grain = film == Film.BlackWhite ? 0.075f : film == Film.Faded ? 0.045f : film == Film.Print ? 0.03f : 0.012f;
            float dark = film == Film.BlackWhite ? 0.62f : film == Film.Faded ? 0.5f : film == Film.Print ? 0.38f : 0.12f;

            var picture = new Color[w * h];
            Parallel.For(0, h, y =>
            {
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w - 0.5f, v = (y + 0.5f) / h - 0.5f, far = u * u * 1.6f + v * v;
                    // Old lenses are only sharp in the middle.
                    Color c = Blurred(light, x, y, w, h, soft * (0.5f + far * 4f));
                    c = (c + Between(glow, (x + 0.5f) / 8f - 0.5f, (y + 0.5f) / 8f - 0.5f) * bleed) * exposure * (1f - dark * Mathf.SmoothStep(0f, 1f, far * 2.1f));
                    float noise = (Noise(x, y, seed) * 0.5f + Noise(x / 2, y / 2, seed + 7) * 0.5f) * grain;
                    picture[y * w + x] = Emulsion(film, c, noise);
                }
            });
            if (old) Wear(picture, w, h, film, seed);
            if (!string.IsNullOrEmpty(date)) Stamp(picture, w, h, date);
            return OnPaper(picture, film, seed);
        }

        private static Color Emulsion(Film film, Color c, float noise)
        {
            if (film == Film.BlackWhite)
            {
                // Old film hardly sees red: lips and carpets turn dark.
                float g = Curve(c.r * 0.2f + c.g * 0.58f + c.b * 0.22f);
                g = Mathf.Clamp01(Mathf.Lerp(g, Mathf.SmoothStep(0f, 1f, g), 0.45f) + noise * (1.2f - g * 0.7f));
                return Color.Lerp(new Color(0.085f, 0.07f, 0.058f), new Color(0.925f, 0.885f, 0.8f), g);
            }
            Color s = new Color(Curve(c.r), Curve(c.g), Curve(c.b));
            float grey = s.r * 0.3f + s.g * 0.59f + s.b * 0.11f;
            if (film == Film.Faded)
            {
                s = Color.Lerp(new Color(grey, grey, grey), s, 0.72f);
                // The blue dye goes first: shadows turn brown, whites cream, everything a little orange.
                s = new Color(Mathf.Lerp(0.17f, 0.985f, Mathf.Pow(s.r, 0.88f)), Mathf.Lerp(0.105f, 0.91f, s.g), Mathf.Lerp(0.1f, 0.72f, Mathf.Pow(s.b, 1.08f)));
            }
            else if (film == Film.Print)
            {
                s = Color.LerpUnclamped(new Color(grey, grey, grey), s, 1.08f);
                s = new Color(Mathf.Lerp(0.03f, 1f, s.r), Mathf.Lerp(0.025f, 0.985f, s.g), Mathf.Lerp(0.035f, 0.94f, s.b));
            }
            else s = Color.LerpUnclamped(new Color(grey, grey, grey), s, 1.12f);
            float n = noise * (1.15f - grey * 0.8f);
            return new Color(Mathf.Clamp01(s.r + n), Mathf.Clamp01(s.g + n * 0.95f), Mathf.Clamp01(s.b + n * 1.1f));
        }

        // Light on film: soft at both ends, never quite black or white. From light to what the eye sees on paper.
        private static float Curve(float x)
        {
            x = Mathf.Max(0f, x);
            return Mathf.Pow(Mathf.Clamp01(x * (2.51f * x + 0.03f) / (x * (2.43f * x + 0.59f) + 0.14f)), 1f / 2.2f);
        }

        private static float Grey(Color c) => c.r * 0.25f + c.g * 0.6f + c.b * 0.15f;

        private static Color Blurred(Color[] from, int x, int y, int w, int h, float amount)
        {
            Color c = from[y * w + x];
            if (amount <= 0.01f) return c;
            int l = Mathf.Max(0, x - 1), r = Mathf.Min(w - 1, x + 1), d = Mathf.Max(0, y - 1), t = Mathf.Min(h - 1, y + 1);
            Color near = (from[y * w + l] + from[y * w + r] + from[d * w + x] + from[t * w + x]) * 0.17f + (from[d * w + l] + from[d * w + r] + from[t * w + l] + from[t * w + r]) * 0.08f;
            return Color.LerpUnclamped(c, near, Mathf.Min(1f, amount));
        }

        // A point between four of the small picture's.
        private static Color Between(Color[] small, float x, float y)
        {
            const int w = ImageWidth / 8 + 1, h = ImageHeight / 8 + 1;
            x = Mathf.Clamp(x, 0f, w - 1.001f);
            y = Mathf.Clamp(y, 0f, h - 1.001f);
            int i = (int)x, j = (int)y;
            return Color.Lerp(Color.Lerp(small[j * w + i], small[j * w + i + 1], x - i), Color.Lerp(small[(j + 1) * w + i], small[(j + 1) * w + i + 1], x - i), y - j);
        }

        // What is too bright for the film, eight times smaller and spread out.
        private static Color[] Glow(Color[] light, float exposure)
        {
            const int w = ImageWidth / 8 + 1, h = ImageHeight / 8 + 1;
            var small = new Color[w * h];
            for (int y = 0; y < ImageHeight; y++)
            for (int x = 0; x < ImageWidth; x++)
            {
                Color c = light[y * ImageWidth + x];
                float over = Mathf.Clamp(Grey(c) * exposure - 1.1f, 0f, 12f);
                if (over > 0f) small[(y / 8) * w + x / 8] += c * (over / Mathf.Max(0.001f, Grey(c) * exposure) / 64f);
            }
            for (int pass = 0; pass < 3; pass++)
            {
                var next = new Color[w * h];
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    Color sum = Color.clear;
                    for (int j = -2; j <= 2; j++) for (int i = -2; i <= 2; i++) sum += small[Mathf.Clamp(y + j, 0, h - 1) * w + Mathf.Clamp(x + i, 0, w - 1)];
                    next[y * w + x] = sum / 25f;
                }
                small = next;
            }
            return small;
        }

        // Fifty years in an album: hairs and scratches, specks of dust, light from the edges.
        private static void Wear(Color[] picture, int w, int h, Film film, int seed)
        {
            var random = new System.Random(seed * 31 + 5);
            float R(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
            void Mark(float px, float py, float radius, float strength, bool light)
            {
                for (int y = Mathf.Max(0, (int)(py - radius - 1f)); y <= Mathf.Min(h - 1, (int)(py + radius + 1f)); y++)
                for (int x = Mathf.Max(0, (int)(px - radius - 1f)); x <= Mathf.Min(w - 1, (int)(px + radius + 1f)); x++)
                {
                    float d = Mathf.Sqrt((x - px) * (x - px) + (y - py) * (y - py)), a = Mathf.Clamp01(radius + 0.6f - d) * strength;
                    picture[y * w + x] = Color.Lerp(picture[y * w + x], light ? new Color(0.93f, 0.9f, 0.82f) : new Color(0.12f, 0.1f, 0.08f), a);
                }
            }
            int scratches = film == Film.BlackWhite ? 7 : 3;
            for (int i = 0; i < scratches; i++)
            {
                float x = R(0f, w), y = R(0f, h), a = R(-0.35f, 0.35f) + Mathf.PI / 2f, bend = R(-0.012f, 0.012f), length = R(40f, 260f), strength = R(0.12f, 0.4f);
                for (float t = 0f; t < length; t += 0.7f) { x += Mathf.Cos(a) * 0.7f; y += Mathf.Sin(a) * 0.7f; a += bend * 0.1f; Mark(x, y, 0.35f, strength * Mathf.Sin(t / length * Mathf.PI), true); }
            }
            for (int i = 0; i < (film == Film.BlackWhite ? 130 : 45); i++) Mark(R(0f, w), R(0f, h), R(0.3f, 1.3f), R(0.2f, 0.75f), random.NextDouble() < 0.8);
            for (int i = 0; i < 2; i++) // a hair on the negative
            {
                float x = R(0.1f, 0.9f) * w, y = R(0.1f, 0.9f) * h, a = R(0f, 6.28f), bend = R(0.02f, 0.05f) * (i == 0 ? 1f : -1f);
                for (float t = 0f; t < 70f; t += 0.7f) { x += Mathf.Cos(a) * 0.7f; y += Mathf.Sin(a) * 0.7f; a += bend * R(0.2f, 1f); Mark(x, y, 0.4f, 0.4f, true); }
            }
        }

        // The orange date small cameras burned into the corner: numbers of seven strokes. An apostrophe is written as '.
        private static void Stamp(Color[] picture, int w, int h, string date)
        {
            const float tall = 21f, wide = 11f, thick = 2.1f, step = 16f;
            string[] strokes = { "abcdef", "bc", "abged", "abgcd", "fgbc", "afgcd", "afgedc", "abc", "abcdefg", "abcdfg" };
            void Line(float x0, float y0, float x1, float y1)
            {
                for (int y = (int)Mathf.Min(y0, y1) - 7; y <= Mathf.Max(y0, y1) + 7; y++)
                for (int x = (int)Mathf.Min(x0, x1) - 7; x <= Mathf.Max(x0, x1) + 7; x++)
                {
                    if (x < 0 || y < 0 || x >= w || y >= h) continue;
                    Vector2 a = new Vector2(x0, y0), b = new Vector2(x1, y1), p = new Vector2(x, y);
                    float t = a == b ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, b - a) / (b - a).sqrMagnitude), d = Vector2.Distance(p, Vector2.Lerp(a, b, t));
                    Color c = picture[y * w + x];
                    c = Color.Lerp(c, new Color(1f, 0.45f, 0.1f), Mathf.Exp(-d * d / 14f) * 0.35f);
                    picture[y * w + x] = Color.Lerp(c, new Color(1f, 0.62f, 0.2f), Mathf.Clamp01(thick * 0.5f + 0.5f - d) * 0.92f);
                }
            }
            float left = w - 34f - date.Length * step, foot = 30f;
            foreach (char letter in date)
            {
                if (letter == '\'') Line(left + wide, foot + tall, left + wide - 1f, foot + tall - 5f);
                else if (char.IsDigit(letter))
                    foreach (char stroke in strokes[letter - '0'])
                    {
                        float x0 = left, x1 = left + wide, low = foot, mid = foot + tall / 2f, top = foot + tall, g = 1.6f;
                        switch (stroke)
                        {
                            case 'a': Line(x0 + g, top, x1 - g, top); break;
                            case 'b': Line(x1, top - g, x1, mid + g); break;
                            case 'c': Line(x1, mid - g, x1, low + g); break;
                            case 'd': Line(x0 + g, low, x1 - g, low); break;
                            case 'e': Line(x0, mid - g, x0, low + g); break;
                            case 'f': Line(x0, top - g, x0, mid + g); break;
                            default: Line(x0 + g, mid, x1 - g, mid); break;
                        }
                    }
                left += step;
            }
        }

        private static Color[] OnPaper(Color[] picture, Film film, int seed)
        {
            Color paper = film == Film.BlackWhite ? new Color(0.9f, 0.86f, 0.765f) : film == Film.Faded ? new Color(0.93f, 0.885f, 0.79f) : film == Film.Print ? new Color(0.95f, 0.94f, 0.91f) : new Color(0.965f, 0.965f, 0.96f);
            var print = new Color[Width * Height];
            Parallel.For(0, Height, y =>
            {
                for (int x = 0; x < Width; x++)
                {
                    float px = x + 0.5f, py = y + 0.5f, across = Mathf.Min(px, Width - px), up = Mathf.Min(py, Height - py), edge = Mathf.Min(across, up) - 4f;
                    // Round corners, and for the oldest ones scissors that cut waves.
                    if (across < 14f && up < 14f) edge = Mathf.Min(edge, 10f - Vector2.Distance(new Vector2(across, up), new Vector2(14f, 14f)));
                    if (film == Film.BlackWhite) edge -= 2.6f * Mathf.Abs(Mathf.Sin((across < up ? py : px) * Mathf.PI / 13f));
                    Color c;
                    int ix = x - Border, iy = y - Border;
                    if (ix >= 0 && iy >= 0 && ix < ImageWidth && iy < ImageHeight) c = picture[iy * ImageWidth + ix];
                    else
                    {
                        float stain = TextureLab.Rough(px / Width, py / Height, 5, 4, seed + 11, 3), fibre = Noise(x, y, seed + 3) * 0.018f;
                        c = paper * ((film == Film.Phone ? 1f : Mathf.Lerp(1.02f, 0.88f, stain)) + fibre);
                        if (film == Film.BlackWhite || film == Film.Faded) c *= Mathf.Lerp(0.9f, 1f, Mathf.Clamp01(edge / 9f)); // touched by many fingers
                    }
                    // Outside lies the album page, a little darker where the print's shadow falls.
                    Color page = Page * Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(-edge / 5f));
                    c = Color.Lerp(page, c, Mathf.Clamp01(edge + 0.5f));
                    c.a = 1f;
                    print[y * Width + x] = c;
                }
            });
            return print;
        }

        private static float Noise(int x, int y, int seed) => (TextureLab.Random(x, y, seed) + TextureLab.Random(x + 911, y + 37, seed + 1) + TextureLab.Random(x + 73, y + 523, seed + 2)) / 1.5f - 1f;
    }
}
