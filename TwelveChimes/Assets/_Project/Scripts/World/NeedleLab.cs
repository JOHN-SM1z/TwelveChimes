using System.Collections.Generic;
using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>
    /// Grows fir twigs: a bent wooden stem with needles all round it. Momiq is 3 cm tall, so a needle is about as long as
    /// his arm and every single one is a shape of its own. The same seed always grows the same twig.
    /// </summary>
    public static class NeedleLab
    {
        public static readonly Color Dark = new Color(0.03f, 0.115f, 0.06f), Fresh = new Color(0.085f, 0.26f, 0.1f), Dry = new Color(0.27f, 0.2f, 0.08f);

        /// <summary>One needle: a thin bent blade, seen from both sides.</summary>
        public static void Needle(MeshLab lab, Vector3 root, Vector3 direction, Vector3 outward, float length, float width, Color color, float loose)
        {
            Vector3 side = Vector3.Cross(direction, outward).normalized * width / 2f, bend = outward * (length * -0.06f);
            Vector3 normal = Vector3.Slerp(outward, Vector3.up, 0.25f);
            color.a = loose;
            lab.Tint = color * 0.55f + new Color(0f, 0f, 0f, loose * 0.45f);
            int a = lab.Add(root, normal, Vector2.zero);
            lab.Tint = color;
            int b = lab.Add(root + direction * length * 0.45f - side - bend, normal, Vector2.zero);
            int c = lab.Add(root + direction * length * 0.45f + side - bend, normal, Vector2.zero);
            lab.Tint = Color.Lerp(color, new Color(0.26f, 0.42f, 0.2f, loose), 0.3f);
            int d = lab.Add(root + direction * length, normal, Vector2.zero);
            lab.Triangle(a, b, c);
            lab.Triangle(b, d, c);
        }

        /// <summary>
        /// Needles along a line of points. <paramref name="free"/> keeps the top clear (0 = needles all round,
        /// 1 = none within about 45 degrees of straight up), so Momiq can be seen walking there.
        /// </summary>
        public static void Needles(MeshLab lab, System.Random random, IList<Vector3> path, IList<float> radii, float perUnit, float length, float width, float free,
            float looseFrom, float looseTo, System.Func<Vector3, bool> skip = null)
        {
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            for (int i = 0; i < path.Count - 1; i++)
            {
                Vector3 a = path[i], b = path[i + 1], along = (b - a).normalized;
                Vector3 across = Vector3.Cross(Vector3.up, along).normalized, up = Vector3.Cross(along, across);
                int count = Mathf.RoundToInt(perUnit * Vector3.Distance(a, b) + R(-0.5f, 0.5f));
                for (int n = 0; n < count; n++)
                {
                    float t = R(0f, 1f), angle = R(-180f, 180f); // from straight up
                    float high = Mathf.Clamp01(1f - Mathf.Abs(angle) / 48f) * free;
                    if (high > 0f && R(0f, 1f) < 0.35f + high) continue;
                    Vector3 outward = Quaternion.AngleAxis(angle, along) * up;
                    float lean = R(38f, 62f) - high * 30f, size = length * R(0.75f, 1.1f) * (1f - 0.4f * high);
                    Vector3 direction = (along * Mathf.Cos(lean * Mathf.Deg2Rad) + outward * Mathf.Sin(lean * Mathf.Deg2Rad)).normalized;
                    Vector3 foot = Vector3.Lerp(a, b, t) + outward * Mathf.Lerp(radii[i], radii[i + 1], t) * 0.9f;
                    if (skip != null && (skip(foot + direction * size) || skip(foot + direction * size * 0.5f))) continue;
                    Color color = Color.Lerp(Dark, Fresh, R(0f, 1f) * R(0.3f, 1f));
                    if (R(0f, 1f) < 0.025f) color = Dry;
                    float where = (i + t) / (path.Count - 1);
                    Needle(lab, foot, direction, outward, size, width * R(0.85f, 1.15f), color,
                        Mathf.Lerp(looseFrom, looseTo, where));
                }
            }
        }

        /// <summary>A line from <paramref name="from"/> that sinks under its own weight.</summary>
        public static Vector3[] Droop(Vector3 from, Vector3 direction, float length, float droop, int steps)
        {
            var path = new Vector3[steps + 1];
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                path[i] = from + direction * (length * t) + Vector3.down * (droop * length * t * t);
            }
            return path;
        }

        public static float[] Taper(float from, float to, int steps)
        {
            var r = new float[steps + 1];
            for (int i = 0; i <= steps; i++) r[i] = Mathf.Lerp(from, to, i / (float)steps);
            return r;
        }
    }
}
