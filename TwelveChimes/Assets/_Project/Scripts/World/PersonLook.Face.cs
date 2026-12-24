using System.Collections.Generic;
using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>
    /// The face: skull with nose and cheeks, eyeballs with iris and lids, lips and brows. Everything is measured in head
    /// sizes (1 = the head's radius), with the head's middle at 0 and the face toward +z.
    /// </summary>
    public partial class PersonLook
    {
        [Header("Face")]
        [Tooltip("The skin of the face, with rosy cheeks and laugh lines painted on. Empty = the plain skin.")]
        [SerializeField] private Material faceSkin;
        [Tooltip("The coloured ring in the eye. Empty = as dark as the pupil.")]
        [SerializeField] private Material iris;

        // The face has two materials more than the body.
        private int Iris => materials.Length;
        private int FaceSkin => materials.Length + 1;

        private Material[] FaceMaterials()
        {
            var all = new List<Material>(materials) { iris != null ? iris : materials[Dark], faceSkin != null ? faceSkin : materials[Skin] };
            return all.ToArray();
        }

        private const float ChinY = -1.18f, CrownY = 1.08f, EyeX = 0.32f, EyeY = 0.045f, EyeZ = 0.72f, EyeR = 0.15f;

        /// <summary>A point of the face for the painted skin: u goes round the head (0.5 = the nose), v from chin to crown.</summary>
        public static Vector3 FacePoint(float u, float v)
        {
            // Closer together in front, where the nose needs them.
            float turn = (u - 0.5f) * Mathf.PI * 2f, a = Mathf.PI / 2f + turn - 0.62f * Mathf.Sin(turn);
            return Skull(Mathf.Cos(a), Mathf.Sin(a), Mathf.Lerp(ChinY, CrownY, v), 0f, 1f);
        }

        private static float Round(float y) => Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow(Mathf.Abs(Mathf.InverseLerp(ChinY, CrownY, y) * 2f - 1f), 2.6f)));

        // The skull in this direction (cos = to the side, sin = to the front) at this height.
        private static Vector3 Skull(float cos, float sin, float y, float smile, float nose)
        {
            float round = Round(y), jaw = Mathf.Clamp01(-y * 1.05f), wide = 0.86f - 0.24f * jaw * jaw, front = sin > 0f ? 0.93f - 0.1f * jaw : 1.02f - 0.4f * jaw;
            var p = new Vector3(cos * wide * round, y, sin * front * round + 0.16f * jaw);
            if (sin <= 0f) return p;
            float x = Mathf.Abs(p.x);
            p.z += 0.05f * Mathf.Exp(-Mathf.Pow((y + 0.95f) * 5f, 2f) - x * x * 16f); // chin
            float ex = x - 0.33f, ey = y - 0.06f, cx = x - 0.42f, cy = y + 0.34f - 0.06f * smile;
            p.z -= 0.09f * Mathf.Exp(-(ex * ex * 22f + ey * ey * 36f)); // eye sockets
            p.z += (0.045f + 0.045f * smile) * Mathf.Exp(-(cx * cx * 16f + cy * cy * 18f)); // cheeks
            // The nose: a slope from between the eyes to the tip, and a wing on each side of it.
            float slope = Mathf.Pow(Mathf.InverseLerp(0.22f, -0.17f, y), 1.35f), under = FigureLab.Step(-0.35f, -0.19f, y), broad = Mathf.Lerp(0.062f, 0.125f, slope);
            float wx = x - 0.108f - 0.012f * smile, wy = y + 0.235f;
            p.z += nose * (0.012f * FigureLab.Step(0.3f, 0.14f, y) + 0.165f * slope) * under * Mathf.Exp(-x * x / (broad * broad)) + nose * 0.07f * Mathf.Exp(-(wx * wx * 380f + wy * wy * 300f));
            // The groove between nose and mouth, and the hollow under the lower lip.
            p.z -= 0.014f * Mathf.Exp(-(x * x * 900f + (y + 0.41f) * (y + 0.41f) * 260f)) + 0.03f * Mathf.Exp(-(x * x * 14f + (y + 0.7f) * (y + 0.7f) * 160f));
            return p;
        }

        // How far in front the skin is at this place of the face.
        private float SkinZ(float x, float y, float smile = 0f)
        {
            float jaw = Mathf.Clamp01(-y * 1.05f), cos = Mathf.Clamp(x / Mathf.Max(0.05f, (0.86f - 0.24f * jaw * jaw) * Round(y)), -1f, 1f);
            return Skull(cos, Mathf.Sqrt(1f - cos * cos), y, smile, Nose).z;
        }

        private float Nose => kind switch { Kind.Laylo or Kind.Boy => 0.62f, Kind.Mom or Kind.Zulfiya20 or Kind.Zulfiya40 => 0.82f, Kind.Aunt or Kind.Grandma => 0.95f, _ => 1.08f };

        // A tube along a soft curve through these points: hair, brows, a moustache.
        private static MeshLab Curve(MeshLab m, Vector3[] path, float[] radii, int sides, bool caps = true)
        {
            const int steps = 4;
            int parts = path.Length - 1, n = parts * steps + 1;
            var points = new Vector3[n];
            var thick = new float[n];
            for (int i = 0; i < n; i++)
            {
                int k = Mathf.Min(i / steps, parts - 1);
                float f = i / (float)steps - k;
                Vector3 b = path[k], c = path[k + 1], a = k > 0 ? path[k - 1] : 2f * b - c, d = k + 2 <= parts ? path[k + 2] : 2f * c - b;
                points[i] = b + 0.5f * f * (c - a + f * (2f * a - 5f * b + 4f * c - d + f * (3f * (b - c) + d - a)));
                thick[i] = Mathf.Lerp(radii[k], radii[k + 1], Mathf.SmoothStep(0f, 1f, f));
            }
            return m.Tube(points, thick, sides, caps);
        }

        private void DrawEyes(MeshLab m, float r, float shut, float smile, float sad)
        {
            bool man = InTrousers && kind != Kind.Boy, child = kind is Kind.Laylo or Kind.Boy, old = kind == Kind.Grandma;
            float openUp = child ? 47f : old ? 32f : man ? 36f : 41f, openDown = child ? 32f : old ? 25f : 27f;
            foreach (int s in new[] { -1, 1 })
            {
                var eye = new Vector3(s * EyeX, EyeY, EyeZ);
                // Seen from the eyeball's middle: degrees to the side and up, and how far out (1 = on its surface).
                Vector3 On(float side, float up, float far)
                {
                    side *= Mathf.Deg2Rad; up *= Mathf.Deg2Rad;
                    return (eye + new Vector3(Mathf.Cos(up) * Mathf.Sin(side), Mathf.Sin(up), Mathf.Cos(up) * Mathf.Cos(side)) * EyeR * far) * r;
                }
                Quaternion gaze = Quaternion.Euler(0f, -s * 2f, 0f);
                void Ring(int material, float from, float to, int rows) => m.Part(material).Sheet(28, rows, (u, v) =>
                {
                    float a = u * Mathf.PI * 2f, out_ = Mathf.Lerp(from, to, v) * Mathf.Deg2Rad;
                    return (eye + gaze * new Vector3(Mathf.Sin(out_) * Mathf.Cos(a), Mathf.Sin(out_) * Mathf.Sin(a), Mathf.Cos(out_)) * EyeR) * r;
                }, Vector2.one);
                Ring(Dark, 0f, 17f, 3);
                Ring(Iris, 17f, child ? 40f : 37f, 3);
                Ring(White, child ? 40f : 37f, 105f, 7);
                m.Part(White).Ball(On(9f, 13f, 1f), Vector3.one * 0.0145f * r, 8);

                // The opening is an almond: this is how far its upper and lower edge are from the middle line.
                float Open(float side) => Mathf.Pow(Mathf.Max(0f, Mathf.Cos(side * 90f / 78f * Mathf.Deg2Rad)), 0.7f);
                float Tilt(float side) => s * Mathf.Sin(side * Mathf.Deg2Rad) * (man ? 1f : 4f) - Mathf.Abs(sad) * 3f * s * Mathf.Sin(side * Mathf.Deg2Rad);
                float up = Mathf.Lerp(openUp - 3f * smile, -openDown * 0.7f, shut), low = Mathf.Lerp(openDown - 11f * smile, openDown * 0.7f, shut);
                const float Reach = 77f;
                m.Part(Skin).Sheet(30, 9, (u, v) =>
                {
                    float side = Mathf.Lerp(Reach, -Reach, u), edge = Tilt(side) + up * Open(side);
                    return v <= 0.111f ? On(side, edge, Mathf.Lerp(0.98f, 1.075f, v / 0.111f)) : On(side, Mathf.Lerp(edge, 86f, (v - 0.111f) / 0.889f), 1.085f);
                }, Vector2.zero);
                m.Sheet(30, 9, (u, v) =>
                {
                    float side = Mathf.Lerp(Reach, -Reach, u), edge = Tilt(side) - low * Open(side);
                    return v >= 0.889f ? On(side, edge, Mathf.Lerp(1.04f, 0.98f, (v - 0.889f) / 0.111f)) : On(side, Mathf.Lerp(-84f, edge, v / 0.889f), Mathf.Lerp(0.98f, 1.045f, v));
                }, Vector2.zero);
                // Lashes: a dark line on the edge of the upper lid, a little longer at the temple.
                const int n = 17;
                var lash = new Vector3[n];
                var thick = new float[n];
                for (int i = 0; i < n; i++)
                {
                    float t = i / (n - 1f), side = s * Mathf.Lerp(-70f, 78f, t);
                    lash[i] = On(side, Tilt(side) + up * Open(side) + 1f, 1.09f + (man ? 0f : 0.06f * t * t));
                    thick[i] = (man || old ? 0.007f : 0.0125f) * Mathf.Sin(Mathf.PI * Mathf.Lerp(0.12f, 0.92f, t)) * r;
                }
                m.Part(Dark).Tube(lash, thick, 6);

                float brow = man ? 0.043f : old ? 0.026f : 0.028f, inner = old ? 0.335f : man ? 0.31f : 0.325f; // low in the middle looks angry from above
                Vector3 Brow(float x, float y) => new Vector3(s * x, y, SkinZ(x, y) + 0.004f) * r;
                Curve(m.Part(Hair), new[] { Brow(0.13f, inner + 0.07f * sad + 0.01f * smile), Brow(0.24f, 0.345f + 0.035f * sad + 0.025f * smile), Brow(0.39f, 0.36f + 0.03f * smile - 0.01f * sad), Brow(0.56f, 0.27f + 0.01f * smile - 0.035f * sad) },
                    new[] { brow * 0.45f * r, brow * r, brow * 0.85f * r, brow * 0.12f * r }, 8);
            }
        }

        private void DrawMouth(MeshLab m, float r, float talk, float smile, float sad)
        {
            float full = InTrousers ? 0.72f : kind == Kind.Grandma ? 0.7f : kind == Kind.Laylo ? 0.86f : 1f;
            float corner = (kind == Kind.Laylo ? 0.21f : 0.24f) + 0.075f * smile - 0.03f * talk, cornerY = -0.52f + 0.085f * smile - 0.045f * sad;
            // The line between the lips; t goes from one corner (-1) to the other (1).
            float Line(float t) => Mathf.Lerp(-0.54f - 0.012f * smile + 0.012f * sad, cornerY, t * t);
            float Lens(float t, float power) => Mathf.Pow(Mathf.Max(0f, 1f - t * t), power);
            float Drop(float t) => 0.15f * talk * Lens(t, 0.6f);
            Vector3 At(float t, float y, float proud) => new Vector3(corner * t, y, SkinZ(corner * t, y, smile) + proud);
            // Soft over the lip, tucked in at the line, flat at the corners.
            float Swell(float across, float t) => full * 0.052f * Mathf.Sin(Mathf.PI * Mathf.Lerp(0.17f, 1f, across)) * Mathf.Lerp(0.25f, 1f, Lens(t, 0.7f)) - 0.004f;

            m.Part(Lips).Sheet(28, 8, (u, v) =>
            {
                float t = 1f - 2f * u, bottom = Line(t) + 0.012f * talk * Lens(t, 1f), high = full * 0.062f * Lens(t, 0.65f) * (1f - 0.2f * Mathf.Exp(-t * t * 45f));
                return At(t, bottom + high * v, Swell(v, t)) * r;
            }, Vector2.one);
            m.Sheet(28, 8, (u, v) =>
            {
                float t = 1f - 2f * u, high = full * 0.082f * Lens(t, 0.6f);
                Vector3 p = At(t, Line(t) - high * (1f - v), Swell(1f - v, t) * 1.1f);
                p.y -= Drop(t);
                p.z -= 0.03f * talk * Lens(t, 1f);
                return p * r;
            }, Vector2.one);
            // An open mouth is dark, with the upper teeth in it. Closed, both have no height at all.
            m.Part(Dark).Sheet(20, 6, (u, v) =>
            {
                float t = 0.97f * (1f - 2f * u);
                Vector3 p = At(t, Line(t), 0.012f);
                p.y -= Drop(t) * (1f - v) - 0.012f * talk * Lens(t, 1f) * v;
                return p * r;
            }, Vector2.one);
            m.Part(White).Sheet(16, 3, (u, v) =>
            {
                float t = 0.74f * (1f - 2f * u);
                Vector3 p = At(t, Line(t), 0.02f);
                p.y -= 0.05f * talk * Lens(t, 0.5f) * (1f - v) - 0.012f * talk * v;
                return p * r;
            }, Vector2.one);
        }

        private static void DrawEar(MeshLab m, float r, int s)
        {
            m.Part(Skin).At(new Vector3(s * 0.86f, -0.08f, -0.04f) * r, Quaternion.Euler(0f, s * 24f, 0f));
            m.Ball(Vector3.zero, new Vector3(0.05f, 0.225f, 0.135f) * r, 16);
            Vector3 Rim(float turn, float wide) => new Vector3(s * 0.035f, Mathf.Sin(turn * Mathf.Deg2Rad) * 0.235f * wide, Mathf.Cos(turn * Mathf.Deg2Rad) * -0.14f * wide) * r;
            Curve(m, new[] { Rim(150f, 0.7f), Rim(110f, 1f), Rim(60f, 1f), Rim(10f, 1f), Rim(-40f, 0.95f), Rim(-85f, 0.95f) }, new[] { 0.02f * r, 0.034f * r, 0.036f * r, 0.032f * r, 0.03f * r, 0.045f * r }, 8);
            m.Place = Matrix4x4.identity;
        }
    }
}
