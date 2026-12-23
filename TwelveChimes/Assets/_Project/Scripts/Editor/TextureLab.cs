using System.IO;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace TwelveChimes.EditorTools
{
    /// <summary>
    /// Paints textures from numbers and saves them as Art/Textures/name.png. A texture that is already there stays as it is
    /// (so a hand-painted one can replace it); delete the file to have it painted again. All of them repeat without a seam.
    /// </summary>
    public static class TextureLab
    {
        private const string Dir = "Assets/_Project/Art/Textures";

        public static Texture2D Paint(string name, int width, int height, System.Func<float, float, Color> at) => Make(name, width, height, false, at);

        /// <summary>A bump texture from heights (0-1). <paramref name="depth"/>: how strong.</summary>
        public static Texture2D Bumps(string name, int width, int height, float depth, System.Func<float, float, float> heightAt)
        {
            string path = $"{Dir}/{name}.png";
            if (File.Exists(path)) return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            var h = new float[width * height];
            Parallel.For(0, height, y => { for (int x = 0; x < width; x++) h[y * width + x] = heightAt((x + 0.5f) / width, (y + 0.5f) / height); });
            return Make(name, width, height, true, (u, v) =>
            {
                int x = Mathf.Min((int)(u * width), width - 1), y = Mathf.Min((int)(v * height), height - 1);
                float dx = h[y * width + (x + 1) % width] - h[y * width + (x + width - 1) % width], dy = h[(y + 1) % height * width + x] - h[(y + height - 1) % height * width + x];
                Vector3 n = new Vector3(-dx * depth, -dy * depth, 1f).normalized;
                return new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f);
            });
        }

        private static Texture2D Make(string name, int width, int height, bool bumps, System.Func<float, float, Color> at)
        {
            string path = $"{Dir}/{name}.png";
            if (!File.Exists(path))
            {
                Directory.CreateDirectory(Dir);
                var pixels = new Color[width * height];
                Parallel.For(0, height, y => { for (int x = 0; x < width; x++) pixels[y * width + x] = at((x + 0.5f) / width, (y + 0.5f) / height); });
                bool seeThrough = false;
                foreach (Color c in pixels) if (c.a < 0.999f) { seeThrough = true; break; }
                var tex = new Texture2D(width, height, seeThrough ? TextureFormat.RGBA32 : TextureFormat.RGB24, false);
                tex.SetPixels(pixels);
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType = bumps ? TextureImporterType.NormalMap : TextureImporterType.Default;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.anisoLevel = 8;
                importer.maxTextureSize = 2048;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ---------------- Noise that repeats ----------------

        private static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1274126177);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFFFF) / 16777215f;
            }
        }

        private static int Wrap(int a, int n) => ((a % n) + n) % n;

        /// <summary>Soft random hills, 0-1. u and v from 0 to 1 cover <paramref name="px"/> by <paramref name="py"/> hills.</summary>
        public static float Hills(float u, float v, int px, int py, int seed)
        {
            float x = u * px, y = v * py;
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float fx = x - xi, fy = y - yi;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float a = Hash(Wrap(xi, px), Wrap(yi, py), seed), b = Hash(Wrap(xi + 1, px), Wrap(yi, py), seed);
            float c = Hash(Wrap(xi, px), Wrap(yi + 1, py), seed), d = Hash(Wrap(xi + 1, px), Wrap(yi + 1, py), seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        /// <summary>Hills with ever smaller hills on them.</summary>
        public static float Rough(float u, float v, int px, int py, int seed, int octaves = 4)
        {
            float sum = 0f, weight = 0.5f, total = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += weight * Hills(u, v, px << i, py << i, seed + i * 17);
                total += weight;
                weight *= 0.5f;
            }
            return sum / total;
        }

        /// <summary>Cells like cracked mud: distance to the nearest edge (0 on the crack), and a number for each cell.</summary>
        public static float Cells(float u, float v, int px, int py, int seed, out float id)
        {
            float x = u * px, y = v * py, first = 9f, second = 9f;
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            id = 0f;
            for (int j = -1; j <= 1; j++)
            for (int i = -1; i <= 1; i++)
            {
                int cx = Wrap(xi + i, px), cy = Wrap(yi + j, py);
                float dx = xi + i + 0.1f + 0.8f * Hash(cx, cy, seed) - x, dy = yi + j + 0.1f + 0.8f * Hash(cx, cy, seed + 5) - y;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                if (d < first) { second = first; first = d; id = Hash(cx, cy, seed + 9); }
                else if (d < second) second = d;
            }
            return second - first;
        }

        public static float Random(int x, int y, int seed) => Hash(x, y, seed);
        public static float Step(float from, float to, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, x));
    }
}
