using System.Collections.Generic;
using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>
    /// How a climbing branch looks: bark, needles, thin side twigs, and a line of old cotton wool on top, where Momiq
    /// walks. The shapes are grown when the scene opens (they would be big files). Looks only: what he stands on is
    /// the branch's own capsule, and its top is exactly as high as the bark's.
    /// </summary>
    [ExecuteAlways]
    public class BranchLook : MonoBehaviour
    {
        [Tooltip("Filled in by the builder: the object with the bark, and the one with needles and cotton wool (2 materials).")]
        [SerializeField] private MeshFilter wood, green;
        [SerializeField, Min(1f)] private float length = 10f;
        [Tooltip("The part at the end that pricks (NeedleTip draws it).")]
        [SerializeField, Min(0f)] private float prickly = 1.6f;
        [SerializeField] private int seed = 1;
        [Tooltip("Needles per unit of branch. A real fir has more; this is what still looks full and stays fast.")]
        [SerializeField, Range(0f, 90f)] private float needles = 58f;

        private const float Radius = 0.5f, BulbRoom = 0.75f;
        private const int PointRings = 8;
        private Mesh woodMesh, greenMesh;

        private void OnEnable() => Grow();

        private void OnDisable()
        {
            if (woodMesh != null) DestroyImmediate(woodMesh);
            if (greenMesh != null) DestroyImmediate(greenMesh);
        }

        private void Grow()
        {
            if (wood == null || green == null) return;
            var random = new System.Random(seed);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            // Here the branch lies along Y from -length/2 (in the trunk) to +length/2. "Up" in the world is Z or X, whatever
            // is left over: ask the object itself.
            Vector3 up = transform.InverseTransformDirection(Vector3.up);
            up = Vector3.ProjectOnPlane(up, Vector3.up).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, up);
            var toWorldLike = Matrix4x4.TRS(Vector3.down * length / 2f, Quaternion.LookRotation(Vector3.up, up), Vector3.one); // z = along, y = up, x = across

            // Bark: thinner toward the tip, but its top stays level. The end runs out to a point, or it would look sawn off:
            // in the prickly part toward the middle, where the red needles grow; without needles he can stand there, so its top stays level.
            var bark = new MeshLab { UvSize = Mathf.PI / 2f, Place = toWorldLike };
            bool pricks = prickly > 1f;
            float point = pricks ? prickly * 0.95f : 0.9f, whole = length - point;
            int thickRings = Mathf.CeilToInt(whole / 0.45f), rings = thickRings + PointRings;
            const int around = 18;
            int first = 0;
            for (int i = 0; i <= rings; i++)
            {
                float end = Mathf.Clamp01((i - thickRings) / (float)PointRings); // 0 up to where the point begins, 1 at the very end
                float z = i <= thickRings ? whole * i / thickRings : whole + point * end, t = z / length, flare = Mathf.Exp(-z * 1.1f) * 0.35f;
                float full = Mathf.Lerp(Radius + 0.02f, 0.3f, t * t) + flare, r = Mathf.Lerp(full, 0.03f, Mathf.Pow(end, 0.75f));
                float middle = pricks ? (Radius - full) * (1f - end) : Radius - r;
                for (int s = 0; s <= around; s++)
                {
                    float a = s * Mathf.PI * 2f / around, c = Mathf.Cos(a), h = Mathf.Sin(a);
                    float bump = (Mathf.PerlinNoise(c * 1.4f + 9f + seed, z * 0.9f + h * 1.4f) - 0.5f) * 0.12f * (1f - 0.75f * Mathf.Max(0f, h)) * (1f - end);
                    float y = h * (r + bump) + middle * Mathf.Clamp01(1f - flare);
                    bark.Add(new Vector3(c * (r + bump), y, z), new Vector3(c, h, 0f), new Vector2(s * 2f / around, z / Mathf.PI * 2f));
                }
            }
            for (int i = 0; i < rings; i++)
            for (int s = 0; s < around; s++)
            {
                int a = first + i * (around + 1) + s, b = a + around + 1;
                bark.Triangle(a, a + 1, b);
                bark.Triangle(a + 1, b + 1, b);
            }

            // No needle may stick into a bulb: it would shine like the sun.
            Matrix4x4 toBranch = toWorldLike.inverse;
            var bulbs = new List<Vector3>();
            foreach (GarlandBulb bulb in transform.parent.GetComponentsInChildren<GarlandBulb>(true)) bulbs.Add(toBranch.MultiplyPoint3x4(transform.InverseTransformPoint(bulb.transform.position)));
            bool InBulb(Vector3 p)
            {
                foreach (Vector3 bulb in bulbs) if ((p - bulb).sqrMagnitude < BulbRoom * BulbRoom) return true;
                return false;
            }

            var leaves = new MeshLab { Place = toWorldLike };
            leaves.Part(0);
            const int steps = 12;
            var line = new Vector3[steps + 1];
            var thick = new float[steps + 1];
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                thick[i] = Mathf.Lerp(Radius, 0.32f, t * t);
                line[i] = new Vector3(0f, Radius - thick[i], Mathf.Lerp(0.7f, length - prickly * 0.95f, t));
            }
            NeedleLab.Needles(leaves, random, line, thick, needles, 0.95f, 0.06f, 1f, 0.05f, 0.25f, InBulb);

            // Side twigs, left and right in turn, below the top so they never look like a way to walk.
            var twigs = new List<(Vector3[] path, float[] radii)>();
            float at = R(2f, 2.8f);
            for (int n = 0; at < length - prickly - 0.6f; n++, at += R(0.75f, 1.35f))
            {
                float hand = n % 2 == 0 ? 1f : -1f, size = Mathf.Lerp(3.1f, 1.3f, at / length) * R(0.8f, 1.15f);
                Vector3 direction = Quaternion.AngleAxis(hand * R(42f, 58f), Vector3.up) * Vector3.forward + Vector3.down * R(0.02f, 0.18f);
                twigs.Add((NeedleLab.Droop(new Vector3(hand * 0.2f, -0.12f, at), direction.normalized, size, R(0.06f, 0.18f), 5), NeedleLab.Taper(0.1f, 0.035f, 5)));
            }
            // The tip itself: a fan of young shoots around it, below where he walks: the red needles are the warning and must be seen.
            int young = twigs.Count;
            foreach (float turn in pricks ? new[] { -46f, -24f, 25f, 44f, -8f } : new[] { -30f, 28f })
            {
                float size = (pricks ? 1.75f : 1.1f) * R(0.8f, 1.1f) * (1f - Mathf.Abs(turn) / 140f);
                Vector3 direction = Quaternion.AngleAxis(turn + R(-5f, 5f), Vector3.up) * Vector3.forward + Vector3.down * (pricks ? R(0.3f, 0.55f) : R(0.05f, 0.3f));
                var root = new Vector3(Mathf.Sign(turn) * 0.1f, pricks ? -0.08f : 0.2f, length - point * R(0.75f, 1f));
                twigs.Add((NeedleLab.Droop(root, direction.normalized, size, R(0.02f, 0.12f), 5), NeedleLab.Taper(0.085f, 0.025f, 5)));
            }
            for (int n = 0; n < twigs.Count; n++)
            {
                var twig = twigs[n];
                bark.Tube(twig.path, twig.radii, 6, false);
                NeedleLab.Needles(leaves, random, twig.path, twig.radii, needles * 0.62f, n < young ? 0.8f : 0.58f, 0.055f, 0f, 0.15f, 0.6f, InBulb);
            }

            // Cotton wool: "snow" the way families here have always made it. Pulled thin, with gaps.
            leaves.Part(1);
            float from = R(1.2f, 2f);
            while (from < length - prickly - 0.8f)
            {
                float to = Mathf.Min(from + R(1.4f, 3.4f), length - prickly - 0.2f), start = from;
                float noise = R(0f, 100f);
                if (to - from < 0.9f) break; // too short to look like anything
                leaves.Tint = new Color(1f, 1f, 1f, 0f);
                leaves.Sheet(Mathf.CeilToInt((to - from) * 5f), 9, (u, v) =>
                {
                    float z = Mathf.Lerp(start, to, u), ends = Mathf.Sqrt(Mathf.Clamp01(Mathf.Min(u, 1f - u) * 5f));
                    float width = (0.5f + 0.32f * Mathf.PerlinNoise(noise, z * 1.6f)) * ends, a = (v - 0.5f) * 2f;
                    float r = Mathf.Lerp(Radius, 0.32f, z / length * z / length), angle = a * width * 1.25f + (Mathf.PerlinNoise(noise + 7f, z * 0.8f) - 0.5f) * 0.45f;
                    float lump = Mathf.Sqrt(Mathf.Clamp01(1f - a * a)) * (0.05f + 0.1f * Mathf.PerlinNoise(z * 2.3f + noise, a * 1.7f + 5f)) * ends;
                    return new Vector3(Mathf.Sin(angle) * (r + lump), Mathf.Cos(angle) * (r + lump) + Radius - r - 0.015f, z);
                }, Vector2.one);
                from = to + R(0.35f, 1.3f);
            }

            Show(wood, ref woodMesh, bark, false);
            Show(green, ref greenMesh, leaves, true);
        }

        private static void Show(MeshFilter filter, ref Mesh mesh, MeshLab shape, bool colors)
        {
            if (mesh == null) mesh = new Mesh { name = filter.name + " (grown)", hideFlags = HideFlags.HideAndDontSave };
            filter.sharedMesh = shape.Fill(mesh, colors);
        }
    }
}
