using System.Collections.Generic;
using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>
    /// The rest of the tree: thin twigs on the sides where Momiq has no way, so it looks like a fir and not like a spiral
    /// staircase, with strips of shiny foil. One of these per piece of trunk. Nothing here can be touched, and nobody's
    /// sight is blocked by it: it stands where it doesn't look like cover. Grown when the scene opens.
    /// </summary>
    [ExecuteAlways]
    public class TreeFoliage : MonoBehaviour
    {
        [System.Serializable]
        public struct Twig
        {
            public Vector3 from, direction;
            public float length, droop;
            [Tooltip("Strips of foil hanging from it.")]
            public int foil;
        }

        [SerializeField] private MeshFilter wood, green;
        [SerializeField] private Twig[] twigs = new Twig[0];
        [SerializeField] private int seed = 1;
        [Tooltip("Needles per unit of twig.")]
        [SerializeField, Range(0f, 60f)] private float needles = 20f;
        [Tooltip("Length and width of a needle (units).")]
        [SerializeField] private Vector2 needleSize = new Vector2(1.15f, 0.078f);
        [Tooltip("Space between two side twigs (units), from and to.")]
        [SerializeField] private Vector2 sideGap = new Vector2(0.55f, 0.95f);
        [Tooltip("How bright it is close to the trunk, compared with the tips: little light gets into a full tree.")]
        [SerializeField, Range(0f, 1f)] private float inside = 1f;

        private Mesh woodMesh, greenMesh;

        public const int Steps = 7;
        /// <summary>The line a twig takes. The builder hangs ornaments from the same one.</summary>
        public static Vector3[] Line(Twig t) => NeedleLab.Droop(t.from, t.direction, t.length, t.droop, Steps);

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
            MeshLab bark = new MeshLab { UvSize = 1.2f }, leaves = new MeshLab();
            foreach (Twig twig in twigs)
            {
                Vector3[] line = Line(twig);
                Vector3 along = twig.direction;
                float[] thick = NeedleLab.Taper(0.06f + twig.length * 0.022f, 0.04f, Steps);
                bark.Tint = new Color(1f, 1f, 1f, 0f);
                bark.Tube(line, thick, 7, false);
                leaves.Part(0);
                NeedleLab.Needles(leaves, random, line, thick, needles, needleSize.x, needleSize.y, 0f, 0.05f, 0.9f);
                float at = R(0.22f, 0.32f);
                for (int n = 0; at < 0.93f; n++, at += R(sideGap.x, sideGap.y) / twig.length)
                {
                    float hand = n % 2 == 0 ? 1f : -1f, size = Mathf.Lerp(0.42f, 0.16f, at) * twig.length * R(0.75f, 1.15f);
                    int k = Mathf.Min((int)(at * Steps), Steps - 1);
                    Vector3 root = Vector3.Lerp(line[k], line[k + 1], at * Steps - k);
                    Vector3 direction = (Quaternion.AngleAxis(hand * R(36f, 58f), Vector3.up) * along + Vector3.down * R(0f, 0.25f)).normalized;
                    Vector3[] side = NeedleLab.Droop(root, direction, size, R(0.08f, 0.24f), 4);
                    float[] thin = NeedleLab.Taper(0.07f, 0.03f, 4);
                    bark.Tube(side, thin, 5, false);
                    NeedleLab.Needles(leaves, random, side, thin, needles, needleSize.x * 0.92f, needleSize.y * 0.96f, 0f, at * 0.9f, 1f);
                }
                // Foil: thin strips that turn as they hang, so they glint.
                leaves.Part(1);
                for (int f = 0; f < twig.foil; f++)
                {
                    float where = R(0.35f, 0.95f);
                    int k = Mathf.Min((int)(where * Steps), Steps - 1);
                    Vector3 top = Vector3.Lerp(line[k], line[k + 1], where * Steps - k);
                    float drop = R(2.2f, 5.5f), turn = R(0f, 360f), twist = R(60f, 260f);
                    const int parts = 6;
                    int before = -1;
                    for (int p = 0; p <= parts; p++)
                    {
                        float v = p / (float)parts;
                        Vector3 across = Quaternion.Euler(0f, turn + twist * v, 0f) * Vector3.right * 0.045f, middle = top + Vector3.down * (drop * v);
                        Vector3 normal = Vector3.Cross(across, Vector3.up).normalized;
                        leaves.Tint = new Color(1f, 1f, 1f, 0.6f + v);
                        int a = leaves.Add(middle - across, normal, Vector2.zero);
                        leaves.Add(middle + across, normal, Vector2.zero);
                        if (before >= 0) { leaves.Triangle(before, before + 1, a); leaves.Triangle(before + 1, a + 1, a); }
                        before = a;
                    }
                }
            }
            leaves.Part(1); // both materials always get a list, even an empty one
            Shade(bark);
            Shade(leaves);
            Show(wood, ref woodMesh, bark);
            Show(green, ref greenMesh, leaves);
        }

        private void Shade(MeshLab shape)
        {
            if (inside >= 1f) return;
            float reach = 1f;
            foreach (Twig twig in twigs) reach = Mathf.Max(reach, twig.length);
            for (int i = 0; i < shape.Colors.Count; i++)
            {
                Vector3 p = shape.Points[i];
                Color c = shape.Colors[i];
                float light = Mathf.Lerp(inside, 1f, Mathf.Pow(Mathf.Clamp01(new Vector2(p.x, p.z).magnitude / reach), 1.3f));
                shape.Colors[i] = new Color(c.r * light, c.g * light, c.b * light, c.a);
            }
        }

        private static void Show(MeshFilter filter, ref Mesh mesh, MeshLab shape)
        {
            if (mesh == null) mesh = new Mesh { name = filter.name + " (grown)", hideFlags = HideFlags.HideAndDontSave };
            filter.sharedMesh = shape.Fill(mesh, true);
        }
    }
}
