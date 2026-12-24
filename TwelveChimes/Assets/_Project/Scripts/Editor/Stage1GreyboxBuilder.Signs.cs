using TwelveChimes.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace TwelveChimes.EditorTools
{
    // Phase 10: what every sign, line and menu has in common: the letters, the colours and the drawn shapes. Change them here.
    public static partial class Stage1GreyboxBuilder
    {
        private static readonly Color Cream = new Color(0.98f, 0.95f, 0.88f), Gold = new Color(1f, 0.82f, 0.46f), Faded = new Color(0.86f, 0.8f, 0.7f, 0.85f);
        private static readonly Color Night = new Color(0.045f, 0.03f, 0.055f);

        // Lora: serifs like in an old book, and it knows English, Russian and Uzbek letters. Free for games (Art/Fonts/Lora-OFL.txt).
        private enum Letters { Regular, Bold, Italic }

        private static Font Letter(Letters kind = Letters.Regular)
        {
            string path = $"{Root}/Art/Fonts/Lora-{kind}.ttf";
            var font = AssetDatabase.LoadAssetAtPath<Font>(path);
            if (font == null) throw new System.IO.FileNotFoundException("The letters are missing: " + path);
            return font;
        }

        // A soft shadow instead of a hard outline.
        private static void Shade(Graphic words, float strength = 0.7f)
        {
            var shadow = words.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, strength);
            shadow.effectDistance = new Vector2(1.5f, -2f);
        }

        private static Image Picture(string name, Transform parent, Vector2 size, Sprite sprite, Color color)
        {
            var image = UiNode(name, parent, size).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            if (sprite != null && sprite.border != Vector4.zero) image.type = Image.Type.Sliced;
            return image;
        }

        // The soft dark plate behind a text (UI/TextPlate). Stands just before it, so it is drawn under it.
        private static void PutPlate(Text words, float strength = 0.66f)
        {
            Image plate = Picture(words.name + "Plate", words.transform.parent, Vector2.zero, PlateSprite(), new Color(Night.r, Night.g, Night.b, strength));
            plate.transform.SetSiblingIndex(words.transform.GetSiblingIndex());
            SetRef(plate.gameObject.AddComponent<TextPlate>(), "text", words);
        }

        // ---------------- Drawn shapes ----------------

        private static Sprite PlateSprite() => Drawn("UI_Plate", 128, 128, (x, y) =>
        {
            const float half = 64f, round = 46f, soft = 26f;
            Vector2 q = new Vector2(Mathf.Max(Mathf.Abs(x) - (half - round), 0f), Mathf.Max(Mathf.Abs(y) - (half - round), 0f));
            return Mathf.SmoothStep(0f, 1f, (round - q.magnitude) / soft);
        }, 60);

        // The lit row of a menu: strong at the left, gone at the right.
        private static Sprite BandSprite() => Drawn("UI_Band", 256, 64, (x, y) =>
            Mathf.SmoothStep(0f, 1f, (x + 128f) / 10f) * Mathf.Pow(Mathf.Clamp01(0.5f - x / 256f), 0.8f) * Mathf.SmoothStep(0f, 1f, (32f - Mathf.Abs(y)) / 7f));

        // Darkness from the left, behind the menu's words.
        private static Sprite SideSprite() => Drawn("UI_Side", 256, 8, (x, y) => 1f - Mathf.SmoothStep(0f, 1f, (x + 128f - 70f) / 186f));

        // A thin line that fades to both sides, with a small star in the middle.
        private static Sprite DividerSprite() => Drawn("UI_Divider", 640, 40, (x, y) =>
        {
            float line = Edge(1.1f - Mathf.Abs(y)) * Mathf.Clamp01((Mathf.Abs(x) - 26f) / 6f) * Mathf.Clamp01((318f - Mathf.Abs(x)) / 240f);
            return Mathf.Max(line, StarAlpha(x * 4f, y * 4f));
        });

        private static Sprite ClockSprite() => Drawn("UI_Clock", 256, 256, (x, y) =>
        {
            float r = Mathf.Sqrt(x * x + y * y), a = Mathf.Min(Edge(122f - r), Edge(r - 111f));
            for (int i = 0; i < 12; i++)
            {
                float turn = i * Mathf.PI / 6f, along = x * Mathf.Sin(turn) + y * Mathf.Cos(turn), across = x * Mathf.Cos(turn) - y * Mathf.Sin(turn);
                bool quarter = i % 3 == 0;
                a = Mathf.Max(a, Mathf.Min(Edge((quarter ? 5.5f : 3.5f) - Mathf.Abs(across)), Mathf.Min(Edge(100f - along), Edge(along - (quarter ? 78f : 86f)))));
            }
            return a;
        });

        // A hand of a clock, pointing up from the middle of the picture.
        private static Sprite HandSprite() => Drawn("UI_Hand", 32, 256, (x, y) => Mathf.Min(Edge(Mathf.Lerp(8f, 4f, y / 120f) - Mathf.Abs(x)), Mathf.Min(Edge(120f - y), Edge(y + 18f))));

        // Four paper corners that hold a photograph in an album.
        private static Sprite CornersSprite() => Drawn("UI_Corners", 460, 392, (x, y) =>
        {
            float side = 230f - Mathf.Abs(x), end = 196f - Mathf.Abs(y);
            return Mathf.Min(Edge((46f - side - end) * 0.7f), Edge(Mathf.Min(side, end) - 1f));
        });

        // Open: lid, iris with a pupil and a glint, upper lashes. 256 x 128.
        private static float BigEyeOpen(float x, float y)
        {
            float Lid(float at) => 50f * Mathf.Pow(Mathf.Max(0f, 1f - at * at / (112f * 112f)), 0.85f);
            float h = Lid(x), r = Mathf.Sqrt(x * x + (y - 1f) * (y - 1f)), inside = Edge(h - Mathf.Abs(y));
            float outline = Mathf.Min(inside, Edge(Mathf.Abs(y) - (h - (y > 0f ? 10f : 7f))));
            float iris = Mathf.Min(Edge(35f - r), 1f - Mathf.Min(Edge(28f - r), Edge(r - 17f)) * 0.55f);
            float glint = Edge(7f - Mathf.Sqrt((x + 11f) * (x + 11f) + (y - 13f) * (y - 13f)));
            float shape = Mathf.Max(outline, Mathf.Min(inside, Mathf.Min(iris, 1f - glint)));
            if (y > h - 2f)
                foreach (float at in new[] { -78f, -42f, 0f, 42f, 78f })
                {
                    float up = y - Lid(at);
                    if (up > -4f && up < 15f) shape = Mathf.Max(shape, Edge(3.6f - up * 0.1f - Mathf.Abs(x - at - up * at / 90f)));
                }
            return shape;
        }

        private static float BigEyeClosed(float x, float y)
        {
            float Lid(float at) => 8f - 34f * Mathf.Pow(Mathf.Max(0f, 1f - at * at / (112f * 112f)), 0.85f);
            float shape = Mathf.Abs(x) > 112f ? 0f : Edge(5.5f - Mathf.Abs(y - Lid(x)));
            foreach (float at in new[] { -84f, -46f, 0f, 46f, 84f })
            {
                float down = Lid(at) - y;
                if (down > 0f && down < 24f) shape = Mathf.Max(shape, Edge(4.2f - down * 0.07f - Mathf.Abs(x - at - down * at / 95f)));
            }
            return shape;
        }

        // Like MakeSprite, but drawn once: to draw it again, delete the .png in Art/UI and rebuild. "border" = the edge that doesn't stretch.
        private static Sprite Drawn(string name, int width, int height, System.Func<float, float, float> alpha, int border = 0)
        {
            string path = $"{UiArtDir}/{name}.png";
            var there = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (there != null) return there;
            MakeSprite(name, width, height, alpha);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.spriteBorder = Vector4.one * border;
            importer.mipmapEnabled = true; // they are shown smaller than they are drawn
            importer.ignoreMipmapLimit = true; // sharp on the quality level Low, too
            importer.wrapMode = TextureWrapMode.Clamp;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}
