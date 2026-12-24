using System.Collections.Generic;
using TwelveChimes.Watchers;
using UnityEngine;
using Ring = TwelveChimes.World.FigureLab.Ring;

namespace TwelveChimes.World
{
    /// <summary>
    /// How Mosh looks and moves. Looks only: where he is, what he sees and when he leaps is up to CatBehaviour and CatChase.
    /// This one draws a cat between the body, head and tail those two move: legs that walk, fold, stretch in a leap and
    /// grip the trunk, a tail that trails behind, and eyes that are shut while he sleeps.
    /// </summary>
    [ExecuteAlways]
    [DefaultExecutionOrder(200)] // after everything that moves him
    public class CatLook : MonoBehaviour
    {
        [SerializeField] private CatBehaviour cat;
        [Tooltip("The three things CatBehaviour moves.")]
        [SerializeField] private Transform body, head, tail;
        [Tooltip("The trunk he climbs: his paws grip it.")]
        [SerializeField] private Transform trunk;
        [SerializeField] private float trunkRadius = 1.8f;
        [Tooltip("Fur, white fur, pink, eyes, dark.")]
        [SerializeField] private Material[] materials;

        private const int Fur = 0, White = 1, Pink = 2, Eyes = 3, Dark = 4;
        private const float HeadSize = 4.7f, UpperFront = 6.4f, LowerFront = 6.2f, UpperBack = 6.8f, LowerBack = 6.6f, PawHeight = 0.9f;
        private const float ShoulderZ = 7.2f, HipZ = -7.6f, Stride = 15f;
        private const int TailBones = 7;
        private const float TailPiece = 2.5f;

        private int hips, middle, chest, neck, tailFirst;
        private readonly int[] upper = new int[4], lower = new int[4], paw = new int[4]; // left front, right front, left back, right back
        private Transform[] bones;
        private Transform face, lids;
        private readonly List<Object> grown = new List<Object>();
        private readonly Vector3[] tailWay = new Vector3[TailBones];
        private Vector3 last;
        private float cycle, moving, air, climb, sit, asleep, nextBlink;

        private void OnEnable()
        {
            if (body == null || head == null || tail == null || materials == null || materials.Length < 5) return;
            GrowBody();
            GrowHead();
            last = body.position;
            for (int i = 0; i < TailBones; i++) tailWay[i] = Vector3.zero;
            asleep = 1f;
            Move();
        }

        private void OnDisable()
        {
            foreach (Object thing in grown) if (thing != null) DestroyImmediate(thing);
            grown.Clear();
            bones = null;
        }

        // While time stands still (menu, memory card) he does too.
        private void LateUpdate() { if (!Application.isPlaying || Time.deltaTime > 0f) Move(); }

        // ---------------- Growing ----------------

        // At rest he stands with the middle of his body at the origin, nose along +Z.
        private void GrowBody()
        {
            var f = new FigureLab();
            MeshLab m = f.Shape;
            hips = f.Bone(new Vector3(0f, 0f, HipZ));
            middle = f.Bone(Vector3.zero);
            chest = f.Bone(new Vector3(0f, 0f, ShoulderZ));
            neck = f.Bone(new Vector3(0f, 3.2f, 13.6f));
            // Drawn standing up, then laid down: what was up points forward, what was forward points down.
            Quaternion lay = Quaternion.Euler(90f, 0f, 0f);
            m.Part(Fur).At(Vector3.zero, lay);
            f.Loft(new[]
            {
                new Ring(-12.6f, 0.6f, 0.6f, -1f), new Ring(-11.6f, 3.4f, 3.4f, -0.4f), new Ring(-8f, 5f, 5f, 0.2f), new Ring(-3f, 5.3f, 5f, 0.7f), new Ring(2f, 5f, 4.9f, 0.5f),
                new Ring(6.5f, 4.7f, 5.1f, 0.2f), new Ring(10f, 3.9f, 4.4f, -0.7f), new Ring(13f, 3.2f, 3.4f, -2.6f), new Ring(14.4f, 2.4f, 2.4f, -3.2f),
            }, 32, 40, 24f);
            f.Hang(p =>
            {
                float back = FigureLab.Step(2f, -7f, p.z), front = FigureLab.Step(-2f, 7f, p.z) * (1f - FigureLab.Step(8.5f, 13f, p.z)), n = FigureLab.Step(8.5f, 13f, p.z);
                return FigureLab.Mix(hips, back, middle, Mathf.Max(0f, 1f - back - front - n), chest, front, neck, n);
            });
            // A white bib.
            m.Part(White).At(Vector3.zero, lay);
            f.Loft(new[] { new Ring(2f, 1f, 0.4f, 4.7f), new Ring(5.5f, 2.9f, 2.4f, 3.2f), new Ring(9f, 3.1f, 3f, 1.6f), new Ring(12f, 2.7f, 2.5f, -0.9f), new Ring(13.6f, 1.6f, 1.6f, -2f) }, 20, 16, 24f);
            f.Hang(p => FigureLab.Mix(chest, neck, FigureLab.Step(8.5f, 13f, p.z)));

            for (int i = 0; i < 4; i++)
            {
                bool front = i < 2;
                float side = i % 2 == 0 ? -1f : 1f, x = side * (front ? 2.9f : 3.2f), z = front ? ShoulderZ : HipZ, up = front ? UpperFront : UpperBack, low = front ? LowerFront : LowerBack, top = -1.2f;
                upper[i] = f.Bone(new Vector3(x, top, z));
                lower[i] = f.Bone(new Vector3(x, top - up, z));
                paw[i] = f.Bone(new Vector3(x, top - up - low, z));
                int a = upper[i], b = lower[i], c = paw[i];
                float joint = top - up, ankle = joint - low;
                m.Part(Fur).At(new Vector3(x, 0f, z));
                f.Loft(new[]
                {
                    new Ring(ankle - 0.2f, 1.15f, 1.2f), new Ring(ankle + 2f, 1.2f, 1.3f), new Ring(joint - 1.4f, front ? 1.5f : 1.45f, front ? 1.6f : 1.8f), new Ring(joint + 1.4f, front ? 1.8f : 2.1f, front ? 2f : 2.8f),
                    new Ring(top - 2f, front ? 2.3f : 2.9f, front ? 3f : 4.3f), new Ring(top + 1.4f, front ? 2f : 2.6f, front ? 2.8f : 4f), new Ring(top + 3.2f, 0.6f, 0.8f),
                }, 16, 24, 12f);
                f.Hang(p => p.y < ankle + 1f ? FigureLab.Mix(c, b, FigureLab.Step(ankle - 0.6f, ankle + 1f, p.y)) : FigureLab.Mix(b, a, FigureLab.Step(joint - 1.8f, joint + 1.8f, p.y)));
                // White paw with toes.
                m.Part(White).At(new Vector3(x, ankle, z));
                m.Ball(new Vector3(0f, -0.1f, 0.5f), new Vector3(1.45f, 1.05f, 1.9f), 14);
                for (int t = 0; t < 4; t++) m.Ball(new Vector3((t - 1.5f) * 0.66f, -0.3f, 1.75f - Mathf.Abs(t - 1.5f) * 0.28f), new Vector3(0.46f, 0.6f, 0.75f), 8);
                f.Hang(c);
            }
            // The tail hangs straight down at rest, like the legs, so its bones turn the same way.
            tailFirst = 0;
            for (int i = 0; i < TailBones; i++)
            {
                int bone = f.Bone(new Vector3(0f, -i * TailPiece, HipZ - 4f));
                if (i == 0) tailFirst = bone;
            }
            m.Part(Fur).At(new Vector3(0f, 0f, HipZ - 4f));
            float end = -TailBones * TailPiece;
            f.Loft(new[] { new Ring(end, 0.1f, 0.1f), new Ring(end + 0.8f, 1f, 1f), new Ring(end + 4f, 1.6f, 1.6f), new Ring(end * 0.45f, 1.7f, 1.7f), new Ring(-1.5f, 1.55f, 1.55f), new Ring(0.8f, 1.7f, 1.7f), new Ring(1.8f, 0.3f, 0.3f) }, 14, 34, 12f);
            f.Hang(p =>
            {
                float at = Mathf.Clamp(-p.y / TailPiece - 0.5f, 0f, TailBones - 1.001f);
                int i = Mathf.FloorToInt(at);
                return FigureLab.Mix(tailFirst + i, tailFirst + i + 1, FigureLab.Step(0f, 1f, at - i));
            });
            m.Place = Matrix4x4.identity;
            Mesh mesh = f.Skin(materials.Length);
            bones = f.Build(transform, materials, 40f, mesh);
            grown.Add(mesh);
            grown.Add(bones[0].parent.gameObject);
        }

        private void GrowHead()
        {
            const float r = HeadSize;
            var m = new MeshLab { UvSize = 14f };
            for (int i = 0; i <= Dark; i++) m.Part(i);
            // A round skull, wide in the cheeks and flat on top.
            m.Part(Fur).Sheet(36, 24, (u, v) =>
            {
                float a = u * Mathf.PI * 2f - Mathf.PI / 2f, y = Mathf.Lerp(-1f, 1f, v), round = Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow(Mathf.Abs(y), 2.4f)));
                float cheek = 1f + 0.12f * Mathf.Exp(-Mathf.Pow((y + 0.35f) * 2.6f, 2f)) * Mathf.Abs(Mathf.Cos(a)), brow = Mathf.Sin(a) > 0f ? -0.07f * Mathf.Exp(-Mathf.Pow((y - 0.05f) * 4f, 2f)) : 0f;
                return new Vector3(Mathf.Cos(a) * round * cheek * 1.03f, y * 0.88f, Mathf.Sin(a) * round * 0.95f + brow) * r;
            }, new Vector2(1f, 0.5f));
            foreach (int s in new[] { -1, 1 })
            {
                // Ears: a flattened cone, pink inside.
                var ear = Matrix4x4.TRS(new Vector3(s * 0.56f, 0.6f, 0.02f) * r, Quaternion.Euler(-6f, s * 26f, -s * 20f), new Vector3(1f, 1f, 0.42f));
                m.Place = ear;
                m.Part(Fur).Lathe(new[] { new Vector2(2f, -0.6f), new Vector2(1.7f, 0.7f), new Vector2(1.15f, 2.2f), new Vector2(0.5f, 3.4f), new Vector2(0.02f, 3.9f) }, 16);
                m.Place = ear * Matrix4x4.Translate(new Vector3(0f, -0.1f, 1.1f));
                m.Part(Pink).Lathe(new[] { new Vector2(1.35f, 0f), new Vector2(1.15f, 0.9f), new Vector2(0.72f, 2.1f), new Vector2(0.02f, 3.1f) }, 14);
                m.Place = Matrix4x4.identity;
                Vector3 eye = new Vector3(s * 0.4f, 0.12f, 0.76f) * r;
                m.Part(Dark).Ball(eye - new Vector3(0f, 0f, 0.1f), new Vector3(0.24f, 0.215f, 0.17f) * r, 16);
                m.Part(Eyes).Ball(eye, new Vector3(0.2f, 0.19f, 0.175f) * r, 18);
                m.Part(Dark).Ball(eye + new Vector3(-s * 0.012f, 0f, 0.085f) * r, new Vector3(0.062f, 0.145f, 0.1f) * r, 12);
                m.Part(White).Ball(eye + new Vector3(0.035f, 0.06f, 0.175f) * r, Vector3.one * 0.022f * r, 6);
                m.Part(White).Ball(new Vector3(s * 0.16f, -0.36f, 0.83f) * r, new Vector3(0.25f, 0.2f, 0.25f) * r, 14);
                for (int w = 0; w < 4; w++)
                {
                    float up = (w - 1.4f) * 0.09f;
                    m.Tube(new[] { new Vector3(s * 0.26f, -0.34f + up * 0.4f, 0.98f) * r, new Vector3(s * 0.85f, -0.3f + up * 1.6f, 1.02f) * r, new Vector3(s * 1.55f, -0.42f + up * 3.2f, 0.8f) * r }, new[] { 0.012f * r, 0.01f * r, 0.003f * r }, 4, false);
                }
            }
            m.Part(White).Ball(new Vector3(0f, -0.58f, 0.7f) * r, new Vector3(0.24f, 0.17f, 0.2f) * r, 12);
            m.Part(Pink).Ball(new Vector3(0f, -0.2f, 1.02f) * r, new Vector3(0.105f, 0.075f, 0.07f) * r, 10);
            m.Part(Dark).Tube(new[] { new Vector3(-0.17f, -0.47f, 1.01f) * r, new Vector3(-0.07f, -0.5f, 1.06f) * r, new Vector3(0f, -0.4f, 1.08f) * r, new Vector3(0.07f, -0.5f, 1.06f) * r, new Vector3(0.17f, -0.47f, 1.01f) * r }, new[] { 0.01f * r, 0.015f * r, 0.015f * r, 0.015f * r, 0.01f * r }, 5);
            face = Thing("CatFace", m);

            var shut = new MeshLab { UvSize = 14f };
            for (int i = 0; i <= Dark; i++) shut.Part(i);
            foreach (int s in new[] { -1, 1 })
            {
                Vector3 eye = new Vector3(s * 0.4f, 0.12f, 0.76f) * r;
                shut.Part(Fur).Ball(eye, new Vector3(0.27f, 0.24f, 0.215f) * r, 16);
                shut.Part(Dark).Tube(new[] { eye + new Vector3(-0.2f, 0.01f, 0.14f) * r, eye + new Vector3(0f, -0.07f, 0.215f) * r, eye + new Vector3(0.2f, 0.01f, 0.14f) * r }, new[] { 0.012f * r, 0.022f * r, 0.012f * r }, 6);
            }
            lids = Thing("CatLids", shut);
            lids.SetParent(face, false);
        }

        private Transform Thing(string name, MeshLab lab)
        {
            GameObject go = FigureLab.Hidden(name, transform);
            Mesh mesh = lab.Fill(new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave });
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = materials;
            r.renderingLayerMask = RoomLight.OnPeople;
            grown.Add(mesh);
            grown.Add(go);
            return go.transform;
        }

        // ---------------- Moving ----------------

        private void Move()
        {
            if (bones == null || bones[0] == null || face == null) return;
            bool playing = Application.isPlaying && cat != null;
            float dt = Application.isPlaying ? Time.deltaTime : 0f;
            CatState state = playing ? cat.State : CatState.Asleep;
            Quaternion turn = body.rotation;
            Vector3 nose = turn * Vector3.forward, up = turn * Vector3.up, right = turn * Vector3.right, travel = body.position - last;
            last = body.position;
            if (travel.magnitude > 30f) travel = Vector3.zero;
            float floor = playing ? cat.Feet.y : body.position.y - 5.5f, high = body.position.y - floor;

            // What he is doing, each from 0 to 1 and never at once.
            float slope = Mathf.Clamp01(-Mathf.DeltaAngle(0f, turn.eulerAngles.x) / 50f);
            void Toward(ref float value, bool on, float rate) => value = dt > 0f ? Mathf.MoveTowards(value, on ? 1f : 0f, dt * rate) : on ? 1f : 0f;
            Toward(ref climb, state == CatState.Climbing, 5f);
            Toward(ref asleep, state == CatState.Asleep, 1.2f);
            Toward(ref air, state == CatState.Pounce || (state != CatState.Climbing && dt > 0f && Mathf.Abs(travel.y) / dt > 14f), 7f);
            sit = slope * (1f - climb) * (1f - air);
            float along = climb > 0.5f ? Mathf.Abs(travel.y) : new Vector2(travel.x, travel.z).magnitude;
            if (dt > 0f)
            {
                cycle += along / Stride * Mathf.PI * 2f;
                moving = Mathf.MoveTowards(moving, along / dt > 1.5f ? 1f : 0f, dt * 5f);
            }

            // The body. He stands a bit taller than the plain shape did, and a sitting cat sinks onto his haunches.
            float lift = Mathf.Lerp(Mathf.Clamp((high - 5f) * 0.83f, 0.3f, 2.5f), -1f, sit) * (1f - climb);
            float breathe = body.localScale.x, sway = Mathf.Sin(cycle) * moving;
            Vector3 centre = body.position + Vector3.up * (lift + Mathf.Abs(Mathf.Sin(cycle)) * 0.35f * moving);
            Quaternion bent = turn * Quaternion.Euler(0f, sway * 4f, 0f), bentBack = turn * Quaternion.Euler(-14f * sit + 8f * asleep, -sway * 4f + 14f * asleep, 0f);
            Vector3 hipAt = centre + bentBack * new Vector3(0f, 0f, HipZ), chestAt = centre + bent * new Vector3(0f, 0f, ShoulderZ);
            Put(hips, hipAt, bentBack);
            Put(middle, centre + up * (0.5f + 0.8f * sit), turn);
            Put(chest, chestAt, bent);
            bones[middle].localScale = Vector3.one * (1f + (breathe - 1f) * 1.5f);

            // The head: exactly where CatBehaviour has it (his eyes see from there); the neck comes along.
            face.SetPositionAndRotation(head.position, head.rotation);
            Put(neck, Vector3.Lerp(chestAt + bent * new Vector3(0f, 2.6f, 5.6f), head.position - head.forward * 1.2f, 0.8f), Quaternion.Slerp(bent, head.rotation, 0.4f));
            bool blink = Application.isPlaying && Time.time > nextBlink;
            if (blink && Time.time > nextBlink + 0.14f) nextBlink = Time.time + Random.Range(2f, 6f);
            bool shut = asleep > 0.5f || blink || state == CatState.Recover;
            if (lids.gameObject.activeSelf != shut) lids.gameObject.SetActive(shut);

            // Legs.
            Vector3 flat = Vector3.ProjectOnPlane(nose, Vector3.up).sqrMagnitude > 0.05f ? Vector3.ProjectOnPlane(nose, Vector3.up).normalized : Vector3.ProjectOnPlane(-up, Vector3.up).normalized;
            Vector3 beside = Vector3.Cross(Vector3.up, flat);
            for (int i = 0; i < 4; i++)
            {
                bool front = i < 2;
                float side = i % 2 == 0 ? -1f : 1f, phase = Mathf.Repeat(cycle + (i == 0 || i == 3 ? 0f : Mathf.PI), Mathf.PI * 2f);
                Vector3 joint = (front ? chestAt : hipAt) + (front ? bent : bentBack) * new Vector3(side * (front ? 2.9f : 3.2f), -1.2f, 0f);
                bool stands = phase < Mathf.PI;
                float t = stands ? phase / Mathf.PI : phase / Mathf.PI - 1f, reach = (stands ? Mathf.Lerp(1f, -1f, t) : Mathf.Lerp(-1f, 1f, Mathf.SmoothStep(0f, 1f, t))) * Stride * 0.25f * moving, step = (stands ? 0f : Mathf.Sin(t * Mathf.PI)) * moving;

                Vector3 ground = new Vector3(joint.x, floor + PawHeight + step * 2.2f, joint.z) + flat * (reach + (front ? 0.6f : -0.4f)) - beside * side * 0.5f;
                if (sit > 0f)
                {
                    // Sitting: front legs straight, paws together; hind paws flat beside them.
                    Vector3 seated = front ? new Vector3(joint.x, floor + PawHeight, joint.z) + flat * 0.6f - beside * side * 1.1f : new Vector3(hipAt.x, floor + PawHeight, hipAt.z) + flat * 6.4f + beside * side * 4.1f;
                    ground = Vector3.Lerp(ground, seated, sit);
                    if (i == 1 && state == CatState.Recover) ground = Vector3.Lerp(ground, head.position + head.forward * 3.6f + Vector3.down * (3.4f + 0.9f * Mathf.Sin(Time.time * 7f)), sit); // licks a paw
                }
                if (asleep > 0f) ground = Vector3.Lerp(ground, front ? chestAt + turn * new Vector3(side * 2.4f, -4.3f, 5.4f) : hipAt + turn * new Vector3(side * 4.6f, -4.4f, 5f), asleep);
                if (air > 0f) ground = Vector3.Lerp(ground, joint + turn * (front ? new Vector3(0f, -4.5f, 10f) : new Vector3(0f, -5.5f, -9f)), air);
                if (climb > 0f && trunk != null)
                {
                    // On the trunk: each paw on the bark, two pulling while the other two reach up.
                    Vector3 grip = new Vector3(trunk.position.x, joint.y + (front ? 5.2f : -1.4f) + reach * 0.9f, trunk.position.z) + (right * side * 0.82f + up * 0.57f) * (trunkRadius + 0.7f + step * 1.1f);
                    ground = Vector3.Lerp(ground, grip, climb);
                }
                Vector3 bend = front ? -nose * 0.9f + up * 0.1f + right * side * 0.25f : nose + right * side * 0.45f;
                if (climb > 0.5f) bend = right * side + up * 0.8f - nose * (front ? 0.5f : -0.5f);
                FigureLab.Reach(joint, ground, front ? UpperFront : UpperBack, front ? LowerFront : LowerBack, bend, out Vector3 first, out Vector3 second);
                Vector3 knee = joint + first * (front ? UpperFront : UpperBack), end = knee + second * (front ? LowerFront : LowerBack);
                Put(upper[i], joint, Hanging(first, flat));
                Put(lower[i], knee, Hanging(second, flat));
                Quaternion flatPaw = Quaternion.LookRotation(flat, Vector3.up) * Quaternion.Euler(step * 35f, 0f, 0f), gripPaw = Quaternion.LookRotation(nose, up), airPaw = turn * Quaternion.Euler(front ? 20f : 70f, 0f, 0f);
                Put(paw[i], end, Quaternion.Slerp(Quaternion.Slerp(flatPaw, airPaw, air), gripPaw, climb));
            }

            // The tail: its root points where CatBehaviour says, the rest trails behind and curls.
            Vector3 way = tail.up, at = hipAt + bentBack * new Vector3(0f, 1f, -4f);
            float lowest = floor + 1.5f, curl = Mathf.Lerp(Mathf.Lerp(9f, 4f, sit), 17f, asleep) * (1f - climb * 0.7f);
            Vector3 axis = asleep > 0.5f ? Vector3.up : right;
            for (int i = 0; i < TailBones; i++)
            {
                Vector3 want = Quaternion.AngleAxis(curl * i * (asleep > 0.5f ? 1f : -0.6f), axis) * way;
                if (at.y + want.y * TailPiece < lowest && climb < 0.5f) want = new Vector3(want.x, Mathf.Max(want.y, (lowest - at.y) / TailPiece), want.z).normalized;
                tailWay[i] = dt > 0f && tailWay[i] != Vector3.zero ? Vector3.Slerp(tailWay[i], want, 1f - Mathf.Exp(-(16f - i * 1.7f) * dt)).normalized : want;
                Put(tailFirst + i, at, FigureLab.Pointing(tailWay[i]));
                at += tailWay[i] * TailPiece;
            }
        }

        // A leg that hangs down at rest, turned this way without spinning round itself.
        private static Quaternion Hanging(Vector3 way, Vector3 front)
        {
            Vector3 ahead = Vector3.ProjectOnPlane(front, way);
            return ahead.sqrMagnitude > 0.01f ? Quaternion.LookRotation(ahead, -way) : FigureLab.Pointing(way);
        }

        private void Put(int bone, Vector3 at, Quaternion turn) => bones[bone].SetPositionAndRotation(at, turn);
    }
}
