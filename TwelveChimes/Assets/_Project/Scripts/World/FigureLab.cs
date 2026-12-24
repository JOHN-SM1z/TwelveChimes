using System.Collections.Generic;
using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>
    /// Makes a living shape: one soft skin over a few bones. Used by <see cref="PersonLook"/> and <see cref="CatLook"/>,
    /// which grow their figures when the scene opens. In the resting pose no bone is turned, so a bone's rotation is
    /// simply how far that part is turned from rest.
    /// </summary>
    public class FigureLab
    {
        /// <summary>One cross-section of a body, at a height: how wide, how deep, and how far forward its middle is.</summary>
        public readonly struct Ring
        {
            public readonly float Y, X, Z, Forward;
            public Ring(float y, float x, float z, float forward = 0f) { Y = y; X = x; Z = z; Forward = forward; }
        }

        public readonly MeshLab Shape = new MeshLab();
        private readonly List<BoneWeight> weights = new List<BoneWeight>();
        private readonly List<Vector3> joints = new List<Vector3>();

        public int Bone(Vector3 at) { joints.Add(at); return joints.Count - 1; }
        public Vector3 Joint(int bone) => joints[bone];

        /// <summary>Everything drawn since the last call hangs on these bones.</summary>
        public void Hang(System.Func<Vector3, BoneWeight> on)
        {
            for (int i = weights.Count; i < Shape.Points.Count; i++) weights.Add(on(Shape.Points[i]));
        }
        public void Hang(int bone) => Hang(_ => On(bone));

        public static BoneWeight On(int bone) => new BoneWeight { boneIndex0 = bone, weight0 = 1f };
        /// <summary>From one bone (0) to the other (1).</summary>
        public static BoneWeight Mix(int from, int to, float t) => new BoneWeight { boneIndex0 = from, weight0 = 1f - t, boneIndex1 = to, weight1 = t };
        public static BoneWeight Mix(int a, float wa, int b, float wb, int c, float wc, int d = 0, float wd = 0f)
        {
            float sum = Mathf.Max(1e-5f, wa + wb + wc + wd);
            return new BoneWeight { boneIndex0 = a, weight0 = wa / sum, boneIndex1 = b, weight1 = wb / sum, boneIndex2 = c, weight2 = wc / sum, boneIndex3 = d, weight3 = wd / sum };
        }
        public static float Step(float from, float to, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, x));

        /// <summary>A body through these cross-sections, bottom to top. <paramref name="folds"/>: folds in the cloth, growing toward the bottom.</summary>
        public void Loft(Ring[] rings, int sides, int rows, float cloth = 20f, float folds = 0f, int foldCount = 9, bool inside = false)
        {
            float low = rings[0].Y, high = rings[rings.Length - 1].Y;
            Vector3 At(float u, float v)
            {
                float f = v * (rings.Length - 1);
                int i = Mathf.Clamp(Mathf.FloorToInt(f), 0, rings.Length - 2);
                f -= i;
                Ring a = rings[Mathf.Max(0, i - 1)], b = rings[i], c = rings[i + 1], d = rings[Mathf.Min(rings.Length - 1, i + 2)];
                float Curve(float p0, float p1, float p2, float p3) => p1 + 0.5f * f * (p2 - p0 + f * (2f * p0 - 5f * p1 + 4f * p2 - p3 + f * (3f * (p1 - p2) + p3 - p0)));
                float angle = u * Mathf.PI * 2f - Mathf.PI / 2f, y = Mathf.Lerp(b.Y, c.Y, f);
                float down = folds > 0f ? Mathf.Pow(Mathf.InverseLerp(high, low, y), 2.2f) : 0f, fold = 1f + folds * down * Mathf.Sin(angle * foldCount + Mathf.Sin(angle * 2f) * 1.3f);
                return new Vector3(Mathf.Cos(angle) * Mathf.Max(0f, Curve(a.X, b.X, c.X, d.X)) * fold, y, Mathf.Sin(angle) * Mathf.Max(0f, Curve(a.Z, b.Z, c.Z, d.Z)) * fold + Curve(a.Forward, b.Forward, c.Forward, d.Forward));
            }
            float widest = 0f;
            foreach (Ring r in rings) widest = Mathf.Max(widest, r.X + r.Z);
            float repeat = Mathf.Max(1f, Mathf.Round(widest * Mathf.PI / cloth));
            // How far up the cloth each row is, measured along it: on a shoulder, which is nearly flat, a pattern would be pulled into stripes.
            var along = new float[rows + 1];
            along[0] = low;
            for (int y = 1; y <= rows; y++) along[y] = along[y - 1] + (Vector3.Distance(At(0f, y / (float)rows), At(0f, (y - 1f) / rows)) + Vector3.Distance(At(0.25f, y / (float)rows), At(0.25f, (y - 1f) / rows))) / 2f;
            for (int face = 0; face < (inside ? 2 : 1); face++)
            {
                int first = Shape.Points.Count;
                for (int y = 0; y <= rows; y++)
                for (int s = 0; s <= sides; s++)
                {
                    float u = s / (float)sides, v = y / (float)rows, iv = Mathf.Clamp(v, 0.01f, 0.99f);
                    Vector3 du = At(u + 0.004f, iv) - At(u - 0.004f, iv), dv = At(u, iv + 0.004f) - At(u, iv - 0.004f), n = Vector3.Cross(dv, du);
                    n = n.sqrMagnitude > 1e-14f ? n / n.magnitude : v < 0.5f ? Vector3.down : Vector3.up;
                    Vector3 p = At(u, v);
                    Shape.Add(p, face == 0 ? n : -n, new Vector2(u * repeat, along[y] / cloth));
                }
                for (int y = 0; y < rows; y++)
                for (int s = 0; s < sides; s++)
                {
                    int a = first + y * (sides + 1) + s, b = a + sides + 1;
                    if (face == 0) { Shape.Triangle(a, b, a + 1); Shape.Triangle(a + 1, b, b + 1); }
                    else { Shape.Triangle(a, a + 1, b); Shape.Triangle(a + 1, b + 1, b); }
                }
            }
        }

        /// <summary>The finished skin. The slow part: everything else is quick.</summary>
        public Mesh Skin(int materials)
        {
            Shape.Part(materials - 1); // one part per material: Unity would draw the last part again for every spare one
            Mesh mesh = Shape.Fill(new Mesh { name = "Figure", hideFlags = HideFlags.HideAndDontSave });
            mesh.boneWeights = weights.ToArray();
            mesh.bindposes = joints.ConvertAll(j => Matrix4x4.Translate(-j)).ToArray();
            return mesh;
        }

        /// <summary>Puts the skin and its bones under <paramref name="parent"/>. Nothing of it is saved in the scene.</summary>
        public Transform[] Build(Transform parent, Material[] materials, float size, Mesh mesh)
        {
            var bones = new Transform[joints.Count];
            GameObject skin = Hidden("Skin", parent);
            for (int i = 0; i < joints.Count; i++)
            {
                bones[i] = Hidden("Bone_" + i, skin.transform).transform;
                bones[i].localPosition = joints[i];
            }
            var r = skin.AddComponent<SkinnedMeshRenderer>();
            r.sharedMesh = mesh;
            r.bones = bones;
            r.rootBone = bones[0];
            r.localBounds = new Bounds(Vector3.zero, Vector3.one * size * 2.4f);
            r.sharedMaterials = materials;
            r.renderingLayerMask = RoomLight.OnPeople;
            r.quality = SkinQuality.Bone4;
            return bones;
        }

        // Nothing here can be touched. The layer only keeps people out of the picture that glass reflects: it is taken once, and they walk away.
        private const int WatcherLayer = 9;

        public static GameObject Hidden(string name, Transform parent)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave, layer = WatcherLayer };
            go.transform.SetParent(parent, false);
            return go;
        }

        /// <summary>
        /// Two bones in a row (thigh and shin): which way each has to point so that the end is at <paramref name="to"/>.
        /// <paramref name="bend"/>: the side the joint between them goes to.
        /// </summary>
        public static void Reach(Vector3 from, Vector3 to, float first, float second, Vector3 bend, out Vector3 firstWay, out Vector3 secondWay)
        {
            Vector3 way = to - from;
            float d = Mathf.Clamp(way.magnitude, Mathf.Abs(first - second) + 0.01f, (first + second) * 0.999f);
            way = way.sqrMagnitude > 1e-6f ? way.normalized : Vector3.down;
            float along = (first * first + d * d - second * second) / (2f * d), out2 = Mathf.Sqrt(Mathf.Max(0f, first * first - along * along));
            Vector3 side = Vector3.ProjectOnPlane(bend, way);
            side = side.sqrMagnitude > 1e-6f ? side.normalized : Vector3.zero;
            Vector3 joint = way * along + side * out2;
            firstWay = joint.normalized;
            secondWay = (way * d - joint).normalized;
        }

        /// <summary>The turn of something that hangs straight down at rest and now points this way.</summary>
        public static Quaternion Pointing(Vector3 way) => Quaternion.FromToRotation(Vector3.down, way);
    }
}
