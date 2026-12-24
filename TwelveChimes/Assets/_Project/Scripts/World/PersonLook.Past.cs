using System;
using UnityEngine;
using Ring = TwelveChimes.World.FigureLab.Ring;

namespace TwelveChimes.World
{
    /// <summary>
    /// The family as they once were: Zulfiya at twenty and as a young mother, her husband, and Rustam as a boy. They only
    /// appear in the old photographs of the memories (Editor/MemoryPhotos.cs), never in the evening itself.
    /// </summary>
    public partial class PersonLook
    {
        private bool InCoat => kind is Kind.Dad or Kind.Traveller;
        private bool InTrousers => InCoat || kind is Kind.DadAtHome or Kind.Husband or Kind.Boy;

        private Sizes PastSizes() => kind switch
        {
            Kind.Zulfiya20 => new Sizes { all = 1f, head = 7.2f, wide = 0.94f, belly = 0.95f, hem = 31f, stepLength = 34f },
            Kind.Zulfiya40 => new Sizes { all = 1f, head = 7.3f, wide = 1.03f, belly = 1.05f, hem = 24f, stepLength = 34f },
            Kind.Husband => new Sizes { all = 1.09f, head = 7.6f, wide = 1.08f, belly = 1.02f, hem = 43f, stepLength = 40f },
            Kind.Traveller => new Sizes { all = 1.09f, head = 7.6f, wide = 1.18f, belly = 1.1f, hem = 26f, stepLength = 40f },
            _ => new Sizes { all = headHeight / 90f, head = 7f, wide = 0.95f, belly = 0.96f, hem = 43f, stepLength = 40f }, // a boy of any height
        };

        private static void PastHairPlait(MeshLab m, float r, int side, int pieces)
        {
            for (int i = 0; i < pieces; i++)
            {
                float down = i / (pieces - 1f);
                // From behind the ear over the shoulder, then down on the chest.
                var p = new Vector3(side * Mathf.Lerp(0.8f, 0.62f, down), -0.45f - i * 0.2f, Mathf.Lerp(-0.05f, 1.2f, Mathf.Sqrt(Mathf.Min(1f, down * 1.6f)))) * r;
                m.Part(Hair).At(p, Quaternion.Euler(0f, 0f, (i % 2 == 0 ? 1f : -1f) * 24f)).Ball(Vector3.zero, new Vector3(0.19f, 0.15f, 0.14f) * r * (1f - i * 0.022f), 10);
            }
            m.Place = Matrix4x4.identity;
        }

        private void PastHair(MeshLab m, float r, Action<int, float, float, float, Func<Vector3, float>> cover, Func<Vector3, float> strands)
        {
            switch (kind)
            {
                case Kind.Zulfiya20:
                    // Parted in the middle, two long plaits, as girls wore them.
                    cover(Hair, 0.075f, 0.6f, 0.2f, p => strands(p) - 0.03f * Mathf.Exp(-p.x * p.x * 260f) * Mathf.Clamp01(p.y));
                    foreach (int s in new[] { -1, 1 })
                    {
                        PastHairPlait(m, r, s, 13);
                        Curve(m.Part(Hair), new[] { new Vector3(s * 0.05f, 0.86f, 0.55f) * r, new Vector3(s * 0.4f, 0.7f, 0.72f) * r, new Vector3(s * 0.78f, 0.25f, 0.5f) * r, new Vector3(s * 0.9f, -0.2f, 0.18f) * r }, new[] { 0.05f * r, 0.11f * r, 0.1f * r, 0.06f * r }, 10);
                        m.Part(Metal).Ball(new Vector3(s * 0.9f, -0.4f, 0.02f) * r, new Vector3(0.05f, 0.09f, 0.05f) * r, 10);
                    }
                    break;
                case Kind.Zulfiya40:
                    // A kerchief tied at the back; the hair shows at the forehead.
                    cover(Hair, 0.04f, 0.52f, 0.14f, strands);
                    cover(Second, 0.1f, 0.66f, 0.06f, p => p.y < -0.2f && p.z > -0.35f ? -0.16f : 0.012f * Mathf.Sin(p.y * 11f + p.x * 6f));
                    m.Part(Second).Ball(new Vector3(0f, -0.5f, -0.98f) * r, new Vector3(0.2f, 0.17f, 0.15f) * r, 12);
                    foreach (int s in new[] { -1, 1 })
                    {
                        m.Sheet(6, 8, (u, v) => new Vector3(s * (0.05f + v * 0.3f) + (u - 0.5f) * 0.3f * (0.4f + v), -0.52f - v * 0.7f, -1.02f - 0.1f * Mathf.Sin(v * 3f)) * r, Vector2.one, true);
                        m.Part(Metal).Ball(new Vector3(s * 0.9f, -0.4f, 0.02f) * r, new Vector3(0.05f, 0.09f, 0.05f) * r, 10);
                        m.Part(Second);
                    }
                    break;
                default:
                    // A boy: cut short round the ears, a fringe, and one tuft that never lies down.
                    cover(Hair, 0.06f, 0.52f, 0.16f, p => p.y < -0.3f ? -0.12f : strands(p));
                    for (int i = -4; i <= 4; i++)
                        Curve(m.Part(Hair), new[] { new Vector3(i * 0.07f, 0.88f, 0.5f) * r, new Vector3(i * 0.125f + 0.05f, 0.68f, 0.84f - i * i * 0.008f) * r, new Vector3(i * 0.14f + 0.1f, 0.47f, 0.9f - i * i * 0.012f) * r }, new[] { 0.06f * r, 0.085f * r, 0.025f * r }, 8);
                    for (int i = -1; i <= 1; i++) Curve(m, new[] { new Vector3(i * 0.06f, 1.05f, -0.3f) * r, new Vector3(i * 0.12f, 1.28f, -0.36f) * r, new Vector3(i * 0.2f, 1.36f, -0.52f) * r }, new[] { 0.06f * r, 0.045f * r, 0.012f * r }, 6);
                    break;
            }
        }

        // The hat he wore in the north: a high crown of thick fur, the front turned up, the ear flaps tied on top, and snow on it.
        // Its fur is the ninth material (nobody who wears it has jewellery).
        public static void FurHat(MeshLab m, float r, Func<float, float, float> random)
        {
            float Fur(float a, float b) => 0.03f * Mathf.Sin(a * 31f + b * 13f) * Mathf.Sin(b * 27f - a * 9f);
            Vector3 Around(float turn, float wide, float y, float back) => new Vector3(Mathf.Sin(turn) * wide, y, Mathf.Cos(turn) * wide * 1.02f - back) * r;
            m.Part(Metal);
            // Crown: from the band up to a rounded top.
            m.Sheet(56, 16, (u, v) =>
            {
                float turn = u * Mathf.PI * 2f, rise = Mathf.Sin(v * Mathf.PI * 0.5f), wide = v < 0.55f ? Mathf.Lerp(1.09f, 1.17f, v / 0.55f) : Mathf.Lerp(1.17f, 0.02f, Mathf.Pow((v - 0.55f) / 0.45f, 2.2f));
                return Around(turn, wide * (1f + Fur(turn, v * 4f)), 0.3f + rise * 1.02f, 0.06f);
            }, new Vector2(11f, 5f), true);
            // The front, turned up and standing off a little, and the flaps along both sides.
            m.Sheet(34, 10, (u, v) =>
            {
                float turn = Mathf.Lerp(-0.92f, 0.92f, u), round = 1f - Mathf.Pow(Mathf.Abs(u - 0.5f) * 2f, 6f) * 0.25f, thick = Mathf.Sin(v * Mathf.PI) * 0.12f;
                return Around(turn, (1.15f + thick + v * 0.05f) * (1f + Fur(turn * 2f, v * 5f)), 0.36f + v * 0.62f * round, 0f);
            }, new Vector2(5f, 2f), true);
            foreach (int s in new[] { -1, 1 })
            {
                m.At(new Vector3(s * 1.1f, 0.66f, -0.12f) * r, Quaternion.Euler(0f, 0f, s * 5f)).Ball(Vector3.zero, new Vector3(0.17f, 0.5f, 0.56f) * r, 18);
                m.At(new Vector3(s * 0.3f, 1.33f, -0.08f) * r, Quaternion.Euler(0f, 0f, s * -14f)).Ball(Vector3.zero, new Vector3(0.34f, 0.07f, 0.34f) * r, 14);
            }
            m.Place = Matrix4x4.identity;
            for (int i = 0; i < 110; i++)
            {
                float a = random(0f, Mathf.PI * 2f), up = random(0f, 1f), wide = Mathf.Lerp(1.2f, 0.25f, up * up);
                m.Part(White).Ball(Around(a, wide, Mathf.Lerp(0.95f, 1.36f, Mathf.Sqrt(up)), 0.06f), Vector3.one * random(0.016f, 0.05f) * r, 7);
            }
        }

        // Whoever comes in from the winter has it on his shoulders. Laylo's father too: "just like this", as Grandma says.
        private void SnowOnTheShoulders(FigureLab f, Func<Vector3, BoneWeight> torso)
        {
            float k = size.all, w = size.wide;
            var random = new System.Random(21);
            float R(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
            f.Shape.Part(White);
            for (int i = 0; i < 70; i++)
            {
                float side = i % 2 == 0 ? -1f : 1f, along = R(0f, 1f), flake = R(0.18f, 0.62f) * k;
                // Along the slope from the neck to the outer edge of the shoulder.
                var p = new Vector3(side * Mathf.Lerp(5.2f, 11.6f, along) * k * w, shoulderY + Mathf.Lerp(3f, 0.6f, along) * k, R(-3.2f, 3f) * k);
                p.y -= p.z * p.z * 0.05f / k;
                f.Shape.Ball(p, new Vector3(flake * 1.4f, flake * 0.7f, flake * 1.4f), 7);
            }
            f.Hang(torso);
        }
    }
}
