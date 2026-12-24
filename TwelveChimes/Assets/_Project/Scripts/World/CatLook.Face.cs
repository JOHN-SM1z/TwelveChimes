using System.Collections.Generic;
using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>Mosh's head: players look into this face from very near, so its eyes, lids, nose and mouth are drawn finely.</summary>
    public partial class CatLook
    {
        // One eye, in head sizes: its middle, its half axes, and how far it looks outward (degrees).
        private static readonly Vector3 EyeAt = new Vector3(0.4f, 0.12f, 0.72f), EyeRadii = new Vector3(0.235f, 0.235f, 0.225f);
        private const float LookOut = 13f, EyeOuter = 74f, EyeInner = 55f, EyeUp = 50f, EyeDown = 41f, IrisTo = 60f, LidEnd = 88f;

        /// <summary>A point seen from the middle of an eye: degrees to the side and up, and how far out (1 = on the eyeball).</summary>
        private static Vector3 OnEye(int s, float side, float up, float far)
        {
            side *= Mathf.Deg2Rad; up *= Mathf.Deg2Rad;
            var way = new Vector3(Mathf.Cos(up) * Mathf.Sin(side), Mathf.Sin(up), Mathf.Cos(up) * Mathf.Cos(side));
            return (new Vector3(s * EyeAt.x, EyeAt.y, EyeAt.z) + Vector3.Scale(Quaternion.Euler(0f, s * LookOut, 0f) * way, EyeRadii) * far) * HeadSize;
        }

        // How far the opening reaches on this side: less toward the nose, where the skull begins.
        private static float EyeWide(int s, float side) => s * side < 0f ? EyeInner : EyeOuter;

        // The opening is an almond whose outer corner sits higher: its upper (+1) or lower (-1) edge at this many degrees to the side.
        private static float EyeEdge(int s, float side, float which)
        {
            float t = Mathf.Clamp(side / EyeWide(s, side), -1f, 1f);
            return s * t * 11f + (which > 0f ? EyeUp : -EyeDown) * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(t * Mathf.PI / 2f)), 0.62f);
        }

        // The upper lid lies a little over the lower one, but in the corners and beyond them both meet.
        private static float LidAt(int s, float side, float which) =>
            (1.078f + 0.007f * which * Mathf.Cos(Mathf.Clamp(side / EyeWide(s, side), -1f, 1f) * Mathf.PI / 2f)) * IntoFur(s, side);

        // Beyond the corners everything round the eye sinks into the skull, so that no edge of it can be seen.
        private static float IntoFur(int s, float side) => 1f - 0.35f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(EyeWide(s, side), LidEnd, Mathf.Abs(side)));

        private void GrowHead()
        {
            const float r = HeadSize;
            var m = new MeshLab { UvSize = 14f };
            for (int i = 0; i <= Dark; i++) m.Part(i);
            // A round skull, wide in the cheeks and flat on top.
            m.Part(Fur).Sheet(48, 32, (u, v) =>
            {
                float a = u * Mathf.PI * 2f - Mathf.PI / 2f, y = Mathf.Lerp(-1f, 1f, v), round = Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow(Mathf.Abs(y), 2.4f)));
                float cheek = 1f + 0.12f * Mathf.Exp(-Mathf.Pow((y + 0.35f) * 2.6f, 2f)) * Mathf.Abs(Mathf.Cos(a)), brow = -0.07f * Mathf.Exp(-Mathf.Pow((y - 0.05f) * 4f, 2f)) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Sin(a) * 2f));
                return new Vector3(Mathf.Cos(a) * round * cheek * 1.03f, y * 0.88f, Mathf.Sin(a) * round * 0.95f + brow) * r;
            }, new Vector2(1f, 0.5f));
            foreach (int s in new[] { -1, 1 })
            {
                // Ears: a flattened cone, pink inside.
                var ear = Matrix4x4.TRS(new Vector3(s * 0.56f, 0.6f, 0.02f) * r, Quaternion.Euler(-6f, s * 26f, -s * 20f), new Vector3(1f, 1f, 0.42f));
                m.Place = ear;
                m.Part(Fur).Lathe(new[] { new Vector2(2f, -0.6f), new Vector2(1.7f, 0.7f), new Vector2(1.15f, 2.2f), new Vector2(0.5f, 3.4f), new Vector2(0.02f, 3.9f) }, 24);
                m.Place = ear * Matrix4x4.Translate(new Vector3(0f, -0.1f, 1.1f));
                m.Part(Pink).Lathe(new[] { new Vector2(1.35f, 0f), new Vector2(1.15f, 0.9f), new Vector2(0.72f, 2.1f), new Vector2(0.02f, 3.1f) }, 20);
                m.Place = Matrix4x4.identity;
                GrowEye(m, s);
                // The muzzle, with a few dark dots where the whiskers grow.
                Vector3 puff = new Vector3(s * 0.16f, -0.36f, 0.83f), size = new Vector3(0.25f, 0.2f, 0.25f);
                m.Part(White).Ball(puff * r, size * r, 28);
                for (int w = 0; w < 4; w++)
                {
                    float up = (w - 1.4f) * 0.09f;
                    Vector3 way = new Vector3(s * 0.5f, 0.1f + up * 1.6f, 0.8f).normalized, root = puff + Vector3.Scale(way, size);
                    m.Part(Dark).Ball(root * r, Vector3.one * 0.013f * r, 8);
                    Vector3 middle = new Vector3(s * 0.85f, -0.3f + up * 1.6f, 1.02f), tip = new Vector3(s * 1.55f, -0.42f + up * 3.2f, 0.8f);
                    Curve(m.Part(White), root * r, middle * r, tip * r, 0.011f * r, 0.002f * r, 6);
                }
            }
            m.Part(White).Ball(new Vector3(0f, -0.58f, 0.7f) * r, new Vector3(0.24f, 0.17f, 0.2f) * r, 24);
            GrowNose(m);
            face = Thing("CatFace", m);

            // Shut: the lids are drawn over the eyes, with a curved line where they meet.
            var shut = new MeshLab { UvSize = 14f };
            for (int i = 0; i <= Dark; i++) shut.Part(i);
            foreach (int s in new[] { -1, 1 })
            {
                int which = s;
                shut.Part(Fur).Sheet(28, 20, (u, v) => { float side = Mathf.Lerp(LidEnd, -LidEnd, u); return OnEye(which, side, Mathf.Lerp(-86f, 86f, v), 1.16f * IntoFur(which, side)); }, new Vector2(0.15f, 0.12f));
                var line = new Vector3[17];
                var thick = new float[line.Length];
                for (int i = 0; i < line.Length; i++)
                {
                    float t = i / (line.Length - 1f), side = t * 2f - 1f, tilt = s * side * 11f;
                    side *= EyeWide(s, side);
                    line[i] = OnEye(s, side, tilt - 20f * Mathf.Sin(t * Mathf.PI), 1.165f);
                    thick[i] = Mathf.Lerp(0.007f, 0.02f, Mathf.Sin(t * Mathf.PI)) * r;
                }
                shut.Part(Dark).Tube(line, thick, 8);
            }
            lids = Thing("CatLids", shut);
            lids.SetParent(face, false);
        }

        private static void GrowEye(MeshLab m, int s)
        {
            const float r = HeadSize;
            // The slit is painted into the iris. The picture runs round the eye (across) and from its middle to its edge (up).
            void Round(int material, float from, float to, int rows) => m.Part(material).Sheet(48, rows, (u, v) =>
            {
                float a = u * Mathf.PI * 2f, out_ = Mathf.Lerp(from, to, v) * Mathf.Deg2Rad;
                Vector3 way = new Vector3(Mathf.Sin(out_) * Mathf.Cos(a), Mathf.Sin(out_) * Mathf.Sin(a), Mathf.Cos(out_));
                float side = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, far = Mathf.Min(1f, 1.05f * IntoFur(s, side)); // stays under the lids
                return (new Vector3(s * EyeAt.x, EyeAt.y, EyeAt.z) + Vector3.Scale(Quaternion.Euler(0f, s * LookOut, 0f) * way, EyeRadii) * far) * r;
            }, Vector2.one);
            int first = m.Normals.Count;
            Round(Eyes, 0f, IrisTo, 14);
            // Where the circle closes, both ends must reflect the light alike.
            for (int row = first; row < m.Normals.Count; row += 49) m.Normals[row] = m.Normals[row + 48] = (m.Normals[row] + m.Normals[row + 48]).normalized;
            Round(Dark, IrisTo, 100f, 5);
            m.Part(White).Ball(OnEye(s, 13f, 17f, 1f), Vector3.one * 0.014f * r, 12);
            // Lids of fur round the opening (closer steps toward the corners, where it bends most), and the dark rim every cat has.
            m.Part(Fur).Sheet(56, 8, (u, v) => { float side = LidEnd * Mathf.Sin((0.5f - u) * Mathf.PI); return OnEye(s, side, Mathf.Lerp(EyeEdge(s, side, 1f), 88f, v), LidAt(s, side, 1f)); }, new Vector2(0.15f, 0.08f));
            m.Part(Fur).Sheet(56, 8, (u, v) => { float side = LidEnd * Mathf.Sin((0.5f - u) * Mathf.PI); return OnEye(s, side, Mathf.Lerp(-88f, EyeEdge(s, side, -1f), v), LidAt(s, side, -1f)); }, new Vector2(0.15f, 0.08f));
            const int Steps = 72; // once round, and one piece further, so that it closes
            var rim = new Vector3[Steps + 2];
            var thick = new float[rim.Length];
            for (int i = 0; i < rim.Length; i++)
            {
                float turn = i * Mathf.PI * 2f / Steps, side = -Mathf.Cos(turn);
                side *= EyeWide(s, side);
                rim[i] = OnEye(s, side, EyeEdge(s, side, Mathf.Sin(turn) >= 0f ? 1f : -1f), 1.055f);
                thick[i] = 0.019f * r;
            }
            m.Part(Dark).Tube(rim, thick, 8, false);
        }

        private static void GrowNose(MeshLab m)
        {
            const float r = HeadSize;
            // Wide above, narrow below, with two nostrils; from there a line runs down into the two arcs of the mouth.
            Vector3 at = new Vector3(0f, -0.2f, 1.02f);
            m.Part(Pink).Sheet(32, 20, (u, v) =>
            {
                float a = u * Mathf.PI * 2f, b = Mathf.Lerp(-90f, 90f, v) * Mathf.Deg2Rad, y = Mathf.Sin(b), wide = Mathf.Lerp(0.5f, 1.12f, Mathf.SmoothStep(0f, 1f, (y + 1f) / 1.7f));
                return (at + new Vector3(Mathf.Cos(b) * Mathf.Cos(a) * 0.105f * wide, y * 0.075f, Mathf.Cos(b) * Mathf.Sin(a) * 0.075f)) * r;
            }, Vector2.one);
            foreach (int s in new[] { -1, 1 })
            {
                m.Part(Dark).Ball((at + new Vector3(s * 0.05f, -0.022f, 0.052f)) * r, new Vector3(0.02f, 0.011f, 0.014f) * r, 12);
                Curve(m.Part(Dark), new Vector3(0f, -0.4f, 1.02f) * r, new Vector3(s * 0.07f, -0.5f, 0.99f) * r, new Vector3(s * 0.2f, -0.475f, 1.035f) * r, 0.013f * r, 0.005f * r, 6);
            }
            Curve(m.Part(Dark), new Vector3(0f, -0.255f, 1.06f) * r, new Vector3(0f, -0.33f, 1.02f) * r, new Vector3(0f, -0.41f, 1.015f) * r, 0.01f * r, 0.013f * r, 6);
        }

        // A tube bent through three points, thinner or thicker toward its end.
        private static void Curve(MeshLab part, Vector3 from, Vector3 over, Vector3 to, float thickFrom, float thickTo, int sides)
        {
            const int Pieces = 12;
            Vector3 pull = over * 2f - (from + to) * 0.5f; // so that the curve really passes through "over"
            var path = new List<Vector3>();
            var radii = new List<float>();
            for (int i = 0; i <= Pieces; i++)
            {
                float t = i / (float)Pieces;
                path.Add(Vector3.Lerp(Vector3.Lerp(from, pull, t), Vector3.Lerp(pull, to, t), t));
                radii.Add(Mathf.Lerp(thickFrom, thickTo, t));
            }
            part.Tube(path, radii, sides);
        }
    }
}
