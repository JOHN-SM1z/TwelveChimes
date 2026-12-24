using System.Collections.Generic;
using TwelveChimes.Watchers;
using UnityEngine;
using Ring = TwelveChimes.World.FigureLab.Ring;

namespace TwelveChimes.World
{
    /// <summary>
    /// How a person looks and moves. Looks only: who sees what still depends on the Watcher and the Head object, and where
    /// somebody stands on their own scripts. This one draws a body between the feet and that head: it walks when they
    /// move, sits when the head comes down, holds what they carry and follows the Dancer's arms.
    /// </summary>
    [ExecuteAlways]
    [DefaultExecutionOrder(200)] // after everything that moves heads and arms
    public partial class PersonLook : MonoBehaviour
    {
        // The scene saves the number: add new ones at the end. From Zulfiya20 on they only live in the old photographs (PersonLook.Past.cs).
        public enum Kind { Grandma, Mom, Aunt, Laylo, Dad, DadAtHome, Zulfiya20, Zulfiya40, Husband, Traveller, Boy }

        [SerializeField] private Kind kind;
        [Tooltip("The Head object. The face is drawn on it, so it always looks where they look.")]
        [SerializeField] private Transform head;
        [Tooltip("The Dancer's arms (their direction counts, while they are switched on). Empty = never dances.")]
        [SerializeField] private Transform leftArm, rightArm;
        [Tooltip("Carried with both hands, while it is switched on (Mom's dish).")]
        [SerializeField] private Transform dish;
        [Tooltip("Held in the right hand, while it is switched on (Mom's phone).")]
        [SerializeField] private Transform phone;
        [Tooltip("Grandma's clapping hands: hers go there while these are switched on.")]
        [SerializeField] private Transform leftClap, rightClap;
        [Tooltip("How far the head is above the feet when standing (for Grandma: above the seat).")]
        [SerializeField] private float headHeight = 90f;
        [Tooltip("How far the head comes down when seated. 0 = never sits (then coming down is ducking).")]
        [SerializeField] private float sitDrop;
        [Tooltip("Skin, hair, clothes, second cloth (cardigan, collar, scarf), shoes, white, dark, lips, metal. For Grandma also her wool.")]
        [SerializeField] private Material[] materials;
        [Tooltip("Dad only: what he wears the next morning, in the same order. Empty = he keeps his coat on.")]
        [SerializeField] private Material[] otherClothes;
        [Tooltip("How the face moves. Empty = it doesn't.")]
        [SerializeField] private FaceTuning faceTuning;

        private const int Skin = 0, Hair = 1, Cloth = 2, Second = 3, Shoes = 4, White = 5, Dark = 6, Lips = 7, Metal = 8, Yarn = 9;
        private const float NeckBend = 22f, SeatHeight = 27f, SeatedHip = 5f; // the guest's chair; how high the hips are above a seat

        // Everything in units, for somebody whose head is at 90 u; others are scaled (a child has a bigger head).
        private struct Sizes { public float all, head, wide, belly, hem, stepLength; }
        private Sizes size;
        private float hipY, kneeY, ankleY, waistY, shoulderY, shoulderX, legX, thigh, shin, upperArm, foreArm, neckY;

        // The bones, in the order GrowBody makes them.
        private const int hips = 0, chest = 1, neck = 2, armL = 3, armR = 4, elbowL = 5, elbowR = 6, handL = 7, handR = 8, legL = 9, legR = 10, kneeL = 11, kneeR = 12, footL = 13, footR = 14;
        // Drawn once per person and kept for the whole game: Mom walking in at 8 PM must not make the picture stop.
        private static readonly Dictionary<Kind, (FigureLab body, Mesh skin, Mesh face)> Kept = new Dictionary<Kind, (FigureLab, Mesh, Mesh)>();
        private Transform[] bones;
        private readonly List<Object> grown = new List<Object>();
        private GrandmaBehaviour grandma;
        private Transform face, needleL, needleR, suitcase;
        private FaceMoves faceMoves;

        private Vector3 last;
        private float speed, stride, moving;
        private readonly Vector3[] arms = { Vector3.down, Vector3.down, Vector3.down, Vector3.down }; // upper and lower, left and right
        private bool placed;

        private void OnEnable()
        {
            if (head == null || materials == null || materials.Length < 9 || (kind == Kind.Grandma && materials.Length < 10)) return;
            grandma = GetComponent<GrandmaBehaviour>();
            Measure();
            if (!Kept.TryGetValue(kind, out var figure))
            {
                figure = Draw();
                grown.Add(figure.skin);
                grown.Add(figure.face);
            }
            bones = figure.body.Build(transform, materials, 99f * size.all, figure.skin);
            grown.Add(bones[0].parent.gameObject);
            GameObject go = FigureLab.Hidden("Face", head);
            face = go.transform;
            var look = go.AddComponent<SkinnedMeshRenderer>();
            look.sharedMesh = figure.face;
            look.localBounds = figure.face.bounds;
            faceMoves = Application.isPlaying && faceTuning != null ? new FaceMoves(this, look, faceTuning, SpeakerName) : null;
            look.sharedMaterials = materials;
            look.renderingLayerMask = RoomLight.OnPeople;
            grown.Add(go);
            GrowThings();
            last = transform.position;
            placed = false;
            Move();
        }

        private void OnDisable()
        {
            foreach (Object thing in grown) if (thing != null) DestroyImmediate(thing);
            grown.Clear();
            bones = null;
        }

        private void LateUpdate() => Move();

        /// <summary>Draws this person now, so it doesn't have to happen in the middle of the game.</summary>
        public void Prepare()
        {
            if (head == null || materials == null || materials.Length < 9 || Kept.ContainsKey(kind)) return;
            Measure();
            Kept[kind] = Draw();
        }

        /// <summary>Dad takes off his coat, hat and boots.</summary>
        public void ChangeClothes()
        {
            if (kind != Kind.Dad || otherClothes == null || otherClothes.Length != materials.Length) return;
            bool on = isActiveAndEnabled;
            if (on) OnDisable();
            kind = Kind.DadAtHome;
            materials = otherClothes;
            if (on) OnEnable();
        }

        public static void Forget()
        {
            foreach (var figure in Kept.Values) { DestroyImmediate(figure.skin); DestroyImmediate(figure.face); }
            Kept.Clear();
        }

        // As it stands in the subtitles. The guest has no lines yet.
        private string SpeakerName => kind switch { Kind.Grandma => "Grandma", Kind.Mom => "Mom", Kind.Laylo => "Laylo", Kind.Dad or Kind.DadAtHome => "Dad", _ => "" };

        private (FigureLab, Mesh, Mesh) Draw()
        {
            FigureLab body = DrawBody();
            return (body, body.Skin(materials.Length), DrawHead());
        }

        // ---------------- The body ----------------

        private void Measure()
        {
            size = kind switch
            {
                Kind.Grandma => new Sizes { all = 1.02f, head = 7.4f, wide = 1.14f, belly = 1.18f, hem = 14f, stepLength = 26f },
                Kind.Aunt => new Sizes { all = 1f, head = 7.4f, wide = 1.12f, belly = 1.15f, hem = 22f, stepLength = 33f },
                Kind.Laylo => new Sizes { all = 0.75f * headHeight / 68f, head = 7f, wide = 0.96f, belly = 0.98f, hem = 32f, stepLength = 48f },
                Kind.Dad => new Sizes { all = 1.1f, head = 7.7f, wide = 1.2f, belly = 1.12f, hem = 30f, stepLength = 40f },
                Kind.DadAtHome => new Sizes { all = 1.1f, head = 7.7f, wide = 1.14f, belly = 1.1f, hem = 43f, stepLength = 40f },
                Kind.Mom => new Sizes { all = 1f, head = 7.3f, wide = 1f, belly = 1f, hem = 27f, stepLength = 34f },
                _ => PastSizes(),
            };
            float k = size.all;
            hipY = 49f * k; kneeY = 26f * k; ankleY = 4.5f * k; waistY = 59f * k; shoulderY = 77.5f * k; neckY = 81.5f * k;
            shoulderX = 8.9f * k * size.wide; legX = 4.7f * k * size.wide;
            thigh = hipY - kneeY; shin = kneeY - ankleY; upperArm = 17f * k; foreArm = 15f * k;
        }

        private FigureLab DrawBody()
        {
            float k = size.all, w = size.wide, b = size.belly;
            var f = new FigureLab();
            MeshLab m = f.Shape;
            f.Bone(new Vector3(0f, hipY, 0f));
            f.Bone(new Vector3(0f, waistY, 0f));
            f.Bone(new Vector3(0f, neckY + 8.5f * k, 0f)); // where the head's middle is
            f.Bone(new Vector3(-shoulderX, shoulderY, 0f)); f.Bone(new Vector3(shoulderX, shoulderY, 0f));
            f.Bone(new Vector3(-shoulderX, shoulderY - upperArm, 0f)); f.Bone(new Vector3(shoulderX, shoulderY - upperArm, 0f));
            f.Bone(new Vector3(-shoulderX, shoulderY - upperArm - foreArm, 0f)); f.Bone(new Vector3(shoulderX, shoulderY - upperArm - foreArm, 0f));
            f.Bone(new Vector3(-legX, hipY, 0f)); f.Bone(new Vector3(legX, hipY, 0f));
            f.Bone(new Vector3(-legX, kneeY, 0f)); f.Bone(new Vector3(legX, kneeY, 0f));
            f.Bone(new Vector3(-legX, ankleY, 0f)); f.Bone(new Vector3(legX, ankleY, 0f));

            BoneWeight Torso(Vector3 p)
            {
                if (p.y >= hipY) return FigureLab.Mix(hips, chest, FigureLab.Step(hipY + 2f * k, waistY + 7f * k, p.y));
                // A skirt or coat follows the thighs, and below the knees the shins; in the middle it hangs between both legs.
                float legs = FigureLab.Step(hipY, hipY - 13f * k, p.y) * 0.92f, low = FigureLab.Step(kneeY + 4f * k, kneeY - 6f * k, p.y) * 0.9f, right = FigureLab.Step(-6f * k, 6f * k, p.x);
                float l = legs * (1f - right), r = legs * right;
                if (low > 0f) return FigureLab.Mix(legL, l * (1f - low), legR, r * (1f - low), kneeL, l * low, kneeR, r * low);
                return FigureLab.Mix(hips, 1f - legs, legL, l, legR, r);
            }

            // Dress or coat, in one piece from the neck to the hem.
            bool coat = InCoat, dad = InTrousers, girl = kind == Kind.Laylo;
            float hem = size.hem * k, flare = girl ? 1.5f : dad ? 1.02f : kind == Kind.Mom ? 1.12f : 1.16f, bust = dad || girl ? 0f : 1f;
            m.Part(Cloth);
            f.Loft(new[]
            {
                new Ring(hem, 12.2f * k * w * flare, 9.6f * k * b * flare, 0.4f), new Ring(Mathf.Lerp(hem, hipY, 0.5f), 12f * k * w * Mathf.Lerp(1f, flare, 0.45f), 9.2f * k * b * Mathf.Lerp(1f, flare, 0.45f), 0.4f),
                new Ring(hipY - 2f * k, 11.6f * k * w, 8.4f * k * b, -0.2f), new Ring(waistY - 3f * k, (dad ? 10.6f : 9.4f) * k * w, 7.2f * k * b, 0.2f), new Ring(waistY + 1.5f * k, (dad ? 10.6f : 8.7f) * k * w, 6.7f * k * b, 0.2f),
                new Ring(waistY + 8f * k, 9.8f * k * w, (6.6f + bust * 1.3f) * k * b, 0.3f + bust * 0.9f), new Ring(waistY + 13f * k, 10.8f * k * w, (6.4f + bust * 0.7f) * k, 0.2f + bust * 0.5f),
                new Ring(shoulderY - 0.8f * k, 10.6f * k * w, 5.3f * k, -0.3f), new Ring(shoulderY + 2f * k, 7.6f * k * w, 4.5f * k, -0.6f), new Ring(neckY, 3.8f * k, 3.6f * k, -0.7f),
            }, 40, 44, 20f, girl ? 0.07f : 0.035f, girl ? 11 : 8, true);
            f.Hang(Torso);

            // A cardigan for Grandma, a collar for Laylo, an apron for Mom, a scarf for Dad.
            m.Part(Second);
            if (kind == Kind.Grandma)
                f.Loft(new[]
                {
                    new Ring(hipY - 7f * k, 13.4f * k * w, 10.6f * k * b, 0f), new Ring(hipY, 13.2f * k * w, 10.4f * k * b, 0f), new Ring(waistY - 3f * k, 11.4f * k * w, 9.4f * k * b, 0.2f), new Ring(waistY + 2f * k, 10.8f * k * w, 9f * k * b, 0.4f),
                    new Ring(waistY + 8f * k, 11.1f * k * w, 9f * k * b, 1f), new Ring(waistY + 13f * k, 11.7f * k * w, 8.1f * k, 0.5f), new Ring(shoulderY - 0.6f * k, 11.2f * k * w, 6.1f * k, -0.3f), new Ring(shoulderY + 2.6f * k, 7.9f * k * w, 5.1f * k, -0.7f),
                }, 36, 30, 9f, 0.02f, 6);
            else if (girl)
            {
                f.Loft(new[] { new Ring(shoulderY - 2.5f * k, 9.6f * k, 6.2f * k, 0f), new Ring(shoulderY + 0.8f * k, 8.8f * k, 5.6f * k, -0.2f), new Ring(neckY + 0.3f, 4.2f * k, 4f * k, -0.6f) }, 32, 8, 9f, 0.05f, 10);
                f.Loft(new[] { new Ring(waistY - 2.4f * k, 9.6f * k * w, 7.5f * k, 0.2f), new Ring(waistY + 0.8f * k, 9.2f * k * w, 7.2f * k, 0.2f) }, 32, 3, 9f);
            }
            else if (dad && !coat)
            {
                // A jumper: roll neck and a ribbed hem, and the top of his trousers.
                f.Loft(new[] { new Ring(neckY - 3f * k, 5.6f * k, 5.2f * k, -0.3f), new Ring(neckY - 0.4f * k, 4.5f * k, 4.3f * k, -0.5f), new Ring(neckY + 2.4f * k, 4.2f * k, 4.1f * k, -0.4f), new Ring(neckY + 2.7f * k, 3.2f * k, 3.2f * k, -0.4f) }, 28, 10, 8f, 0.03f, 14);
                f.Loft(new[] { new Ring(hem - 0.6f * k, 12.1f * k * w, 9.4f * k * b, 0.4f), new Ring(hem + 1f * k, 12.7f * k * w, 9.9f * k * b, 0.4f), new Ring(hem + 3.2f * k, 12.2f * k * w, 9.3f * k * b, 0.2f) }, 40, 6, 8f, 0.02f, 20);
                f.Hang(Torso);
                m.Part(Dark);
                f.Loft(new[] { new Ring(hipY - 13f * k, 9.6f * k * w, 5.6f * k * b), new Ring(hipY - 8f * k, 10.6f * k * w, 7.4f * k * b), new Ring(hipY - 2f * k, 10.8f * k * w, 8f * k * b) }, 28, 10, 8f);
            }
            else if (dad)
            {
                f.Loft(new[] { new Ring(neckY - 3.4f * k, 6.6f * k, 6.2f * k, 0.4f), new Ring(neckY - 1f * k, 6.9f * k, 6.4f * k, 0.4f), new Ring(neckY + 2.4f * k, 5.2f * k, 5f * k, 0.2f), new Ring(neckY + 2.8f * k, 4f * k, 4f * k, 0f) }, 28, 10, 8f, 0.06f, 7);
                m.Tube(new[] { new Vector3(-2.4f, neckY - 1f, 6.2f), new Vector3(-3.1f, neckY - 10f, 8.6f), new Vector3(-3.4f, neckY - 22f, 9f) }, new[] { 1.4f, 1.9f, 2f }, 10);
            }
            else if (kind == Kind.Mom)
            {
                Vector3 Apron(float u, float v)
                {
                    float y = Mathf.Lerp(hem + 6f, waistY + 1.5f, v), t = Mathf.InverseLerp(hem, waistY, y), a = Mathf.Lerp(0.25f, 0.75f, u) * Mathf.PI * 1.06f - 0.1f;
                    float rx = Mathf.Lerp(15.6f, 9.4f, Mathf.Pow(t, 0.8f)), rz = Mathf.Lerp(13.4f, 7.7f, Mathf.Pow(t, 0.8f));
                    return new Vector3(Mathf.Cos(a) * rx * 1.02f, y, Mathf.Sin(a) * rz + 0.55f);
                }
                m.Sheet(18, 22, (u, v) => Apron(1f - u, v), new Vector2(3f, 4f), true);
                f.Loft(new[] { new Ring(waistY - 0.4f, 9.1f * w, 7f, 0.2f), new Ring(waistY + 2f, 9f * w, 7.05f, 0.2f) }, 32, 3, 9f);
            }
            f.Hang(Torso);

            // Neck.
            m.Part(Skin);
            m.Tube(new[] { new Vector3(0f, neckY - 3f * k, -0.7f), new Vector3(0f, neckY + 1f, -0.7f), new Vector3(0f, neckY + 4f * k, -0.5f), new Vector3(0f, neckY + 8f * k, -0.2f) }, new[] { 3.6f * k, 3.1f * k, 3f * k, 3.3f * k }, 18, false);
            f.Hang(p => FigureLab.Mix(chest, neck, FigureLab.Step(neckY - 1f, neckY + 5f * k, p.y)));

            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * shoulderX, elbowY = shoulderY - upperArm, wristY = elbowY - foreArm;
                int arm = s < 0 ? armL : armR, elbow = s < 0 ? elbowL : elbowR, hand = s < 0 ? handL : handR;
                BoneWeight Arm(Vector3 p) => p.y > elbowY + 3.5f * k ? FigureLab.Mix(arm, chest, FigureLab.Step(shoulderY + 0.5f * k, shoulderY + 3.5f * k, p.y) * 0.6f) : FigureLab.Mix(arm, elbow, FigureLab.Step(elbowY + 3f * k, elbowY - 3f * k, p.y));
                float thick = kind == Kind.Grandma ? 1.2f : kind == Kind.Boy ? 1.02f : dad ? 1.28f : girl ? 0.92f : 1f;
                bool longSleeve = kind == Kind.Grandma || dad;
                float sleeve = longSleeve ? wristY + 1f * k : girl ? elbowY + 9f * k : elbowY - 5f * k;
                // The sleeve, with a round shoulder.
                m.Part(kind == Kind.Grandma ? Second : Cloth).At(new Vector3(x, 0f, 0f));
                float Wide(float y) => Mathf.Lerp(2.3f, 3.9f, Mathf.InverseLerp(wristY, shoulderY, y)) * k * thick;
                f.Loft(new[]
                {
                    new Ring(sleeve, Wide(sleeve) * (longSleeve ? 1.02f : 1.22f), Wide(sleeve) * (longSleeve ? 1.08f : 1.18f)), new Ring(Mathf.Lerp(sleeve, shoulderY, 0.35f), Wide(Mathf.Lerp(sleeve, shoulderY, 0.35f)) * 1.12f, Wide(Mathf.Lerp(sleeve, shoulderY, 0.35f)) * 1.1f),
                    new Ring(Mathf.Lerp(sleeve, shoulderY, 0.7f), 3.6f * k * thick, 3.7f * k * thick), new Ring(shoulderY - 2.6f * k, 3.9f * k * thick * (girl ? 1.3f : 1f), 4f * k * thick), new Ring(shoulderY + 0.6f * k, 3.1f * k * thick, 3.4f * k * thick, -0.2f), new Ring(shoulderY + 1.7f * k, 0.2f, 0.2f, -0.3f),
                }, 18, 26, 12f, 0f, 0, true);
                f.Hang(Arm);
                // Bare arm and the hand.
                m.Part(Skin);
                f.Loft(new[] { new Ring(wristY - 0.5f * k, 1.45f * k, 1.7f * k), new Ring(wristY + 3f * k, 1.7f * k, 1.9f * k), new Ring(elbowY - 4f * k, 2.35f * k, 2.4f * k), new Ring(elbowY + 1f * k, 2.2f * k, 2.4f * k), new Ring(elbowY + 6f * k, 2.5f * k, 2.6f * k), new Ring(shoulderY - 3f * k, 2.7f * k, 2.8f * k) }, 14, 20);
                f.Hang(Arm);
                float hk = girl || kind == Kind.Boy ? 0.8f : dad ? 1.15f : 1f;
                m.At(new Vector3(x, wristY, 0f));
                m.Ball(new Vector3(0f, -2.6f, 0.1f) * hk, new Vector3(1.05f, 2.7f, 1.95f) * hk, 14);
                for (int finger = 0; finger < 4; finger++)
                {
                    float z = (finger - 1.5f) * 0.92f * hk, length = (finger == 0 || finger == 3 ? 3.1f : 3.7f) * hk;
                    m.Tube(new[] { new Vector3(0f, -4.4f * hk, z), new Vector3(-s * 0.35f, -4.6f * hk - length * 0.5f, z * 1.04f), new Vector3(-s * 1.2f, -4.4f * hk - length * 0.95f, z) }, new[] { 0.56f * hk, 0.52f * hk, 0.36f * hk }, 8);
                }
                m.Tube(new[] { new Vector3(0f, -1.6f, 1.5f) * hk, new Vector3(-s * 0.5f, -3.2f, 2.9f) * hk, new Vector3(-s * 0.9f, -4.7f, 3.1f) * hk }, new[] { 0.75f * hk, 0.62f * hk, 0.42f * hk }, 8);
                f.Hang(hand);

                // Leg: tights or trousers.
                float lx = s * legX;
                int leg = s < 0 ? legL : legR, knee = s < 0 ? kneeL : kneeR, foot = s < 0 ? footL : footR;
                m.Part(dad ? Dark : girl ? White : Skin).At(new Vector3(lx, 0f, 0f));
                float t = kind == Kind.Boy ? 1.05f : dad ? 1.3f : 1f;
                f.Loft(new[] { new Ring(ankleY - 2.5f * k, 1.9f * k * t, 2.1f * k * t, -0.4f), new Ring(ankleY + 3f * k, 1.9f * k * t, 2.2f * k * t, -0.4f), new Ring(kneeY - 9f * k, 3.1f * k * t, 3.5f * k * t, -0.7f), new Ring(kneeY - 3f * k, 2.8f * k * t, 3f * k * t, 0f), new Ring(kneeY + 2f * k, 3.1f * k * t, 3.3f * k * t, 0.3f), new Ring(kneeY + 11f * k, 4.2f * k, 4.5f * k, 0f), new Ring(hipY, 4.9f * k, 5.4f * k, 0f) }, 16, 28);
                f.Hang(p => p.y < ankleY + 1.5f * k ? FigureLab.Mix(foot, knee, FigureLab.Step(ankleY - 1.5f * k, ankleY + 1.5f * k, p.y)) : FigureLab.Mix(knee, leg, FigureLab.Step(kneeY - 3.5f * k, kneeY + 3.5f * k, p.y)));
                // Shoe: a sole, and a soft upper.
                m.Part(Shoes).At(new Vector3(lx, 0f, 0f));
                float sk = k * (dad && kind != Kind.Boy ? 1.15f : 1f);
                m.Ball(new Vector3(0f, 1.5f, 2.6f) * sk, new Vector3(2.7f, 2.3f, 6.4f) * sk, 18, 0.32f, 1f);
                m.Ball(new Vector3(0f, 2.6f, -1.4f) * sk, new Vector3(2.4f, 2.8f, 2.8f) * sk, 14, 0.2f, 1f);
                m.Ball(new Vector3(0f, 0.55f, 2.2f) * sk, new Vector3(2.85f, 0.55f, 6.6f) * sk, 18);
                if (coat) m.Tube(new[] { new Vector3(0f, 2f, -0.6f), new Vector3(0f, 12f, -0.7f) }, new[] { 2.9f * sk, 3.5f * sk }, 16);
                f.Hang(foot);
            }
            m.Place = Matrix4x4.identity;
            if (coat) SnowOnTheShoulders(f, Torso);
            return f;
        }

        // ---------------- The head ----------------

        // The face at rest, and what moves to where in each expression.
        private Mesh DrawHead()
        {
            MeshLab rest = DrawHead(-1);
            Mesh mesh = rest.Fill(new Mesh { name = "Face", hideFlags = HideFlags.HideAndDontSave });
            int n = rest.Points.Count;
            for (int shape = 0; shape < FaceMoves.Shapes; shape++)
            {
                MeshLab moved = DrawHead(shape);
                var points = new Vector3[n];
                var normals = new Vector3[n];
                for (int i = 0; i < n; i++) { points[i] = moved.Points[i] - rest.Points[i]; normals[i] = moved.Normals[i] - rest.Normals[i]; }
                mesh.AddBlendShapeFrame("Shape" + shape, 100f, points, normals, null);
            }
            return mesh;
        }

        private MeshLab DrawHead(int shape)
        {
            // Every expression has to use the same points in the same order, so these only ever move something.
            float talk = shape == FaceMoves.Talk ? 1f : 0f, shut = shape == FaceMoves.Shut ? 1f : 0f, smile = shape == FaceMoves.Smile ? 1f : 0f, sad = shape == FaceMoves.Sad ? 1f : 0f;
            float r = size.head;
            var m = new MeshLab { UvSize = 12f };
            for (int i = 0; i < materials.Length; i++) m.Part(i); // every material keeps its number, used or not
            // The skull, by direction: how far its surface is from the middle.
            Vector3 Face(float u, float v, float swell)
            {
                float a = u * Mathf.PI * 2f - Mathf.PI / 2f, y = Mathf.Lerp(-1.18f, 1.08f, v);
                float round = Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow(Mathf.Abs(Mathf.InverseLerp(-1.18f, 1.08f, y) * 2f - 1f), 2.6f)));
                float jaw = Mathf.Clamp01(-y * 1.05f), wide = 0.86f - 0.24f * jaw * jaw, front = Mathf.Sin(a) > 0f ? 0.93f - 0.1f * jaw : 1.02f - 0.4f * jaw;
                var p = new Vector3(Mathf.Cos(a) * wide * round, y, Mathf.Sin(a) * front * round + 0.16f * jaw);
                if (Mathf.Sin(a) > 0f) p.z += 0.05f * Mathf.Exp(-Mathf.Pow((y + 0.95f) * 5f, 2f)) * Mathf.Exp(-p.x * p.x * 16f); // chin
                foreach (int s in new[] { -1, 1 }) if (Mathf.Sin(a) > 0f)
                {
                    float ex = p.x - s * 0.33f, ey = y - 0.06f;
                    p.z -= 0.09f * Mathf.Exp(-(ex * ex * 22f + ey * ey * 36f)); // eye sockets
                    float cx = p.x - s * 0.42f, cy = y + 0.34f - 0.06f * smile;
                    p.z += (0.045f + 0.045f * smile) * Mathf.Exp(-(cx * cx * 16f + cy * cy * 18f)); // cheeks
                }
                p.y -= 0.13f * talk * FigureLab.Step(-0.5f, -0.75f, y) * FigureLab.Step(-0.2f, 0.4f, p.z); // the jaw drops
                return p * r * swell;
            }
            m.Part(Skin).Sheet(44, 34, (u, v) => Face(u, v, 1f), Vector2.one);
            m.Tube(new[] { new Vector3(0f, 0.12f, 0.82f) * r, new Vector3(0f, -0.04f, 0.9f) * r, new Vector3(0f, -0.2f, 0.98f) * r, new Vector3(0f, -0.28f, 0.92f) * r }, new[] { 0.06f * r, 0.085f * r, 0.125f * r, 0.09f * r }, 12);
            foreach (int s in new[] { -1, 1 })
            {
                m.Part(Skin).Ball(new Vector3(s * 0.09f, -0.235f, 0.9f) * r, new Vector3(0.075f, 0.065f, 0.085f) * r, 10);
                m.At(new Vector3(s * 0.87f, -0.08f, -0.04f) * r, Quaternion.Euler(0f, s * 24f, 0f));
                m.Ball(Vector3.zero, new Vector3(0.07f, 0.24f, 0.15f) * r, 12);
                m.Place = Matrix4x4.identity;
                Vector3 eye = new Vector3(s * 0.32f, 0.05f, 0.76f) * r;
                m.Part(White).Ball(eye, new Vector3(0.155f, 0.12f, 0.12f) * r, 16);
                m.Part(Dark).Ball(eye + new Vector3(-s * 0.005f, -0.004f, 0.05f) * r, new Vector3(0.094f, 0.1f, 0.084f) * r, 14);
                m.Part(White).Ball(eye + new Vector3(0.025f, 0.03f, 0.13f) * r, Vector3.one * 0.013f * r, 6);
                // Lids: the upper one hangs a little lower with age.
                float lid = kind == Kind.Grandma ? -0.032f : kind == Kind.Laylo ? 0.014f : -0.004f;
                m.Part(Skin).At(eye + Vector3.up * lid * (1f - shut) * r, Quaternion.Euler(-14f + 58f * shut, 0f, 0f)).Ball(Vector3.zero, new Vector3(0.178f, 0.142f, 0.15f) * r, 16, 0.57f, 1f);
                m.At(eye, Quaternion.Euler(12f - 10f * shut - 9f * smile, 0f, 0f)).Ball(Vector3.zero, new Vector3(0.17f, 0.135f, 0.135f) * r, 16, 0f, 0.3f);
                m.Place = Matrix4x4.identity;
                float brow = InTrousers && kind != Kind.Boy ? 0.05f : 0.03f;
                m.Part(Hair).Tube(new[] { new Vector3(s * 0.15f, 0.31f + 0.07f * sad + 0.015f * smile, 0.9f) * r, new Vector3(s * 0.33f, 0.345f + 0.025f * smile, 0.86f) * r, new Vector3(s * 0.54f, 0.25f - 0.03f * sad, 0.7f) * r }, new[] { brow * r, brow * r, brow * 0.4f * r }, 8);
            }
            // The mouth: upper and lower lip, and behind them the dark and the teeth, which lie inside the head while it is closed.
            float corner = 0.26f + 0.08f * smile - 0.03f * talk, cornerY = -0.475f + 0.09f * smile - 0.06f * sad - 0.03f * talk, inside = Mathf.Lerp(0.76f, 0.885f, talk);
            m.Part(Lips).Tube(new[] { new Vector3(-corner, cornerY, 0.83f) * r, new Vector3(-0.1f - 0.02f * smile, -0.53f, 0.925f) * r, new Vector3(0.1f + 0.02f * smile, -0.53f, 0.925f) * r, new Vector3(corner, cornerY, 0.83f) * r }, new[] { 0.012f * r, 0.043f * r, 0.043f * r, 0.012f * r }, 8);
            float lowX = 0.2f + 0.06f * smile, lowY = -0.545f + 0.05f * smile - 0.03f * sad - 0.05f * talk, deep = -0.61f - 0.16f * talk;
            float round = Mathf.Lerp(lowY, deep, 0.8f), near = 0.91f - 0.02f * talk;
            m.Tube(new[] { new Vector3(-lowX, lowY, 0.85f) * r, new Vector3(-0.1f, round, near) * r, new Vector3(0f, deep, near + 0.015f) * r, new Vector3(0.1f, round, near) * r, new Vector3(lowX, lowY, 0.85f) * r }, new[] { 0.015f * r, 0.045f * r, 0.052f * r, 0.045f * r, 0.015f * r }, 8);
            m.Part(Dark).Ball(new Vector3(0f, -0.56f - 0.08f * talk, inside) * r, new Vector3(0.17f, 0.012f + 0.085f * talk, 0.065f) * r, 14);
            m.Part(White).Ball(new Vector3(0f, -0.56f - 0.028f * talk, inside + 0.012f * talk) * r, new Vector3(0.115f, 0.01f + 0.018f * talk, 0.055f) * r, 10);

            // Hair is a second, slightly bigger skull that dives under the skin where the face is.
            void Cover(int material, float thick, float line, float sides, System.Func<Vector3, float> wave)
            {
                m.Part(material).Sheet(104, 76, (u, v) => // fine enough that the edge around the face isn't jagged
                {
                    Vector3 p = Face(u, v, 1f) / r;
                    // How far a point is inside the face: in front, below the hairline, between the temples.
                    float open = FigureLab.Step(-0.12f, 0.12f, p.z - sides) * FigureLab.Step(0.1f, -0.06f, p.y - line + p.x * p.x * 0.35f);
                    open = Mathf.Max(open, FigureLab.Step(-0.62f, -0.85f, p.y) * (material == Hair ? 1f : 0f));
                    return p * r * Mathf.Lerp(1f + thick + (wave != null ? wave(p) : 0f), 0.9f, open);
                }, new Vector2(4f, 3f));
            }
            var random = new System.Random((int)kind + 3);
            float R(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
            float Strands(Vector3 p) => 0.018f * Mathf.Sin(Mathf.Atan2(p.x, p.z + 0.2f) * 34f);
            switch (kind)
            {
                case Kind.Grandma:
                    Cover(Hair, 0.03f, 0.62f, 0.1f, Strands);
                    // Her white scarf, tied at the back of the neck.
                    Cover(White, 0.1f, 0.7f, 0.22f, p => 0.012f * Mathf.Sin(p.y * 9f + p.x * 5f) + (p.y < -0.3f && p.z < 0.1f ? 0.05f : 0f));
                    m.Part(White).Ball(new Vector3(0f, -0.72f, -0.86f) * r, new Vector3(0.2f, 0.16f, 0.16f) * r, 12);
                    foreach (int s in new[] { -1, 1 }) m.Sheet(6, 8, (u, v) => new Vector3(s * (0.06f + v * 0.34f) + (u - 0.5f) * 0.3f * (0.4f + v), -0.74f - v * 0.75f, -0.9f - 0.12f * Mathf.Sin(v * 3f)) * r, Vector2.one, true);
                    // Glasses.
                    m.Part(Metal);
                    foreach (int s in new[] { -1, 1 })
                    {
                        var ring = new Vector3[19]; var thin = new float[19];
                        for (int i = 0; i < 19; i++) { float a = i / 18f * Mathf.PI * 2f; ring[i] = new Vector3(s * 0.33f + Mathf.Cos(a) * 0.23f, 0f + Mathf.Sin(a) * 0.19f, 1f - Mathf.Abs(Mathf.Cos(a) + s) * 0.03f) * r; thin[i] = 0.02f * r; }
                        m.Tube(ring, thin, 6, false);
                        m.Tube(new[] { new Vector3(s * 0.56f, 0.05f, 0.95f) * r, new Vector3(s * 0.9f, 0.03f, 0.4f) * r, new Vector3(s * 0.95f, -0.02f, -0.02f) * r }, new[] { 0.018f * r, 0.018f * r, 0.018f * r }, 6);
                    }
                    m.Tube(new[] { new Vector3(-0.11f, 0.03f, 1f) * r, new Vector3(0f, 0.07f, 1.02f) * r, new Vector3(0.11f, 0.03f, 1f) * r }, new[] { 0.018f * r, 0.018f * r, 0.018f * r }, 6);
                    break;
                case Kind.Mom:
                    Cover(Hair, 0.09f, 0.58f, 0.2f, Strands);
                    m.Part(Hair).Ball(new Vector3(0f, 0.12f, -1.2f) * r, new Vector3(0.42f, 0.42f, 0.34f) * r, 20); // a bun
                    for (int i = 0; i < 6; i++) { float a = i * Mathf.PI / 3f; m.Tube(new[] { new Vector3(Mathf.Cos(a) * 0.12f, 0.12f + Mathf.Sin(a) * 0.12f, -1.53f) * r, new Vector3(Mathf.Cos(a + 0.7f) * 0.36f, 0.12f + Mathf.Sin(a + 0.7f) * 0.36f, -1.38f) * r, new Vector3(Mathf.Cos(a + 1.2f) * 0.42f, 0.12f + Mathf.Sin(a + 1.2f) * 0.42f, -1.15f) * r }, new[] { 0.05f * r, 0.08f * r, 0.05f * r }, 7); }
                    m.Tube(new[] { new Vector3(-0.72f, 0.3f, 0.52f) * r, new Vector3(-0.3f, 0.6f, 0.86f) * r, new Vector3(0.25f, 0.78f, 0.75f) * r }, new[] { 0.06f * r, 0.13f * r, 0.08f * r }, 10); // swept to the side
                    foreach (int s in new[] { -1, 1 }) m.Part(Metal).Ball(new Vector3(s * 0.92f, -0.42f, 0f) * r, new Vector3(0.05f, 0.09f, 0.05f) * r, 10);
                    break;
                case Kind.Aunt:
                    Cover(Hair, 0.1f, 0.56f, 0.16f, null);
                    // Short curls.
                    for (int i = 0; i < 150; i++)
                    {
                        Vector3 p = Face(R(0f, 1f), R(0.36f, 0.97f), 1f) / r;
                        if (p.z > 0.12f && p.y < 0.6f) continue;
                        m.Part(Hair).Ball(p * r * 1.1f, Vector3.one * R(0.13f, 0.2f) * r, 8);
                    }
                    for (int i = -4; i <= 4; i++) m.Part(Metal).Ball(new Vector3(i * 0.13f, -1.36f - 0.1f * Mathf.Cos(i * 0.36f), 0.5f - i * i * 0.022f) * r, Vector3.one * 0.075f * r, 8); // beads
                    break;
                case Kind.Laylo:
                    Cover(Hair, 0.075f, 0.5f, 0.22f, Strands);
                    foreach (int s in new[] { -1, 1 })
                    {
                        // Plaits, with a bow at each end.
                        Vector3 at = new Vector3(s * 0.84f, -0.42f, -0.3f) * r;
                        for (int i = 0; i < 9; i++)
                        {
                            Vector3 p = at + new Vector3(s * (0.1f + i * 0.012f), -i * 0.21f, 0.02f * i) * r;
                            m.Part(Hair).At(p, Quaternion.Euler(0f, 0f, (i % 2 == 0 ? 1f : -1f) * 26f)).Ball(Vector3.zero, new Vector3(0.19f, 0.15f, 0.15f) * r * (1f - i * 0.035f), 10);
                        }
                        Vector3 end = at + new Vector3(s * 0.22f, -1.92f, 0.18f) * r;
                        m.Place = Matrix4x4.identity;
                        m.Part(Hair).Tube(new[] { end, end + new Vector3(0f, -0.2f, 0f) * r, end + new Vector3(0f, -0.42f, 0.02f) * r }, new[] { 0.07f * r, 0.12f * r, 0.02f * r }, 8);
                        m.Part(Cloth);
                        foreach (int side in new[] { -1, 1 }) m.At(end + new Vector3(side * 0.17f, 0.02f, 0.06f) * r, Quaternion.Euler(0f, 0f, side * 22f)).Ball(Vector3.zero, new Vector3(0.19f, 0.13f, 0.06f) * r, 10);
                        m.At(end).Ball(Vector3.zero, Vector3.one * 0.09f * r, 8);
                        m.Place = Matrix4x4.identity;
                    }
                    for (int i = -4; i <= 4; i++) m.Part(Hair).Tube(new[] { new Vector3(i * 0.07f, 0.86f, 0.55f) * r, new Vector3(i * 0.12f, 0.62f, 0.89f - i * i * 0.008f) * r, new Vector3(i * 0.135f, 0.36f, 0.945f - i * i * 0.012f) * r }, new[] { 0.06f * r, 0.085f * r, 0.03f * r }, 7); // fringe
                    break;
                case Kind.Zulfiya20: case Kind.Zulfiya40: case Kind.Boy: PastHair(m, r, Cover, Strands); break;
                default:
                    Cover(Hair, 0.045f, 0.5f, 0.2f, Strands);
                    m.Part(Hair).Tube(new[] { new Vector3(-0.36f, -0.46f, 0.8f) * r, new Vector3(-0.14f, -0.38f, 0.98f) * r, new Vector3(0.14f, -0.38f, 0.98f) * r, new Vector3(0.36f, -0.46f, 0.8f) * r }, new[] { 0.03f * r, 0.085f * r, 0.085f * r, 0.03f * r }, 10); // moustache
                    if (!InCoat) { Cover(Hair, 0.07f, 0.56f, 0.16f, Strands); break; }
                    if (kind == Kind.Traveller) { FurHat(m, r, R); break; }
                    // A knitted hat like his scarf, with a turned-up edge and snow on it.
                    Cover(Second, 0.14f, 0.62f, 0.3f, p => p.y > 0.3f ? 0.012f * Mathf.Sin(Mathf.Atan2(p.x, p.z) * 40f) + 0.05f * Mathf.Clamp01(p.y - 0.6f) : -0.12f);
                    var edge = new Vector3[41]; var fold = new float[41];
                    for (int i = 0; i <= 40; i++) { float a = i / 40f * Mathf.PI * 2f; edge[i] = new Vector3(Mathf.Cos(a) * 0.93f, 0.4f + 0.16f * Mathf.Sin(a), Mathf.Sin(a) * 0.95f - 0.03f) * r; fold[i] = (0.135f + 0.008f * (i % 2)) * r; }
                    m.Part(Second).Tube(edge, fold, 12, false);
                    for (int i = 0; i < 90; i++) { Vector3 p = Face(R(0f, 1f), R(0.74f, 0.99f), R(1.15f, 1.18f)); m.Part(White).Ball(p, Vector3.one * R(0.014f, 0.036f) * r, 7); }
                    break;
            }
            return m;
        }

        // Grandma's knitting, Dad's suitcase.
        private void GrowThings()
        {
            Transform Thing(string name, MeshLab lab, Transform parent)
            {
                GameObject go = FigureLab.Hidden(name, parent);
                Mesh mesh = lab.Fill(new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave });
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterials = materials;
                r.renderingLayerMask = RoomLight.OnPeople;
                grown.Add(mesh);
                grown.Add(go);
                return go.transform;
            }
            MeshLab Empty() { var lab = new MeshLab { UvSize = 9f }; for (int i = 0; i < materials.Length; i++) lab.Part(i); return lab; }
            if (kind == Kind.Grandma)
            {
                Transform Needle(string name, float side)
                {
                    MeshLab lab = Empty();
                    lab.Part(Metal).Tube(new[] { new Vector3(side * 7f, 2.6f, -1.5f), new Vector3(-side * 3.6f, -1.6f, 3f) }, new[] { 0.24f, 0.2f }, 7);
                    lab.Ball(new Vector3(side * 7f, 2.6f, -1.5f), Vector3.one * 0.6f, 8);
                    return Thing(name, lab, transform);
                }
                needleL = Needle("Needle_L", -1f);
                needleR = Needle("Needle_R", 1f);
                // What she knits: a red scarf that lies over her knees, and the ball of wool on the floor beside the chair.
                MeshLab wool = Empty();
                wool.Part(Yarn).Sheet(10, 24, (u, v) => new Vector3((u - 0.5f) * 8.4f, 0.6f - 0.4f * v - Mathf.Max(0f, v - 0.35f) * 17f + Mathf.Sin(u * 9f) * 0.12f, Mathf.Min(v, 0.42f) * 26f + Mathf.Sin(v * 11f) * 0.4f), new Vector2(1f, 3f), true);
                Thing("Knitting", wool, needleL).localPosition = new Vector3(3.4f, -0.8f, 1f);
                MeshLab ball = Empty();
                ball.Part(Yarn).Ball(Vector3.zero, Vector3.one * 3.4f, 20);
                for (int i = 0; i < 12; i++)
                {
                    var way = new Vector3[25]; var thin = new float[25];
                    Quaternion turn = Quaternion.Euler(i * 37f, i * 71f, i * 23f);
                    for (int j = 0; j < 25; j++) { float a = j / 24f * Mathf.PI * 2f; way[j] = turn * new Vector3(Mathf.Cos(a), 0.12f * Mathf.Sin(i), Mathf.Sin(a)) * 3.42f; thin[j] = 0.28f; }
                    ball.Tube(way, thin, 6, false);
                }
                Thing("Wool", ball, transform).localPosition = new Vector3(-13.5f, 3.6f, 13f); // beside her on the seat
            }
            if (kind == Kind.Dad)
            {
                MeshLab box = Empty();
                box.Part(Shoes).Box(new Vector3(0f, -15f, 0f), new Vector3(9f, 20f, 30f), 1.6f);
                box.Tube(new[] { new Vector3(0f, -5f, -4f), new Vector3(0f, -1.2f, -3.4f), new Vector3(0f, -1.2f, 3.4f), new Vector3(0f, -5f, 4f) }, new[] { 0.7f, 0.7f, 0.7f, 0.7f }, 8);
                foreach (float z in new[] { -13f, 13f }) foreach (float y in new[] { -24f, -6f }) box.Part(Dark).Box(new Vector3(0f, y, z), new Vector3(9.6f, 3f, 5f), 0.5f);
                suitcase = Thing("Suitcase", box, transform);
            }
        }

        // ---------------- Moving ----------------

        private void Move()
        {
            if (bones == null || bones[0] == null || head == null) return;
            float dt = Application.isPlaying ? Time.deltaTime : 0f, k = size.all;
            Vector3 here = transform.position, step = here - last;
            last = here;
            step.y = 0f;
            float went = step.magnitude;
            if (went > 40f) went = 0f; // put somewhere else, not walked
            if (dt > 0f)
            {
                speed = Mathf.Lerp(speed, went / dt, 1f - Mathf.Exp(-12f * dt));
                moving = Mathf.MoveTowards(moving, speed > 4f ? 1f : 0f, dt * 5f);
                stride += went / size.stepLength * Mathf.PI;
            }
            Vector3 headAt = transform.InverseTransformPoint(head.position);
            float floor = -here.y; // the floor is at 0 in the world
            float drop = Mathf.Max(0f, headHeight - headAt.y), kneel = kind != Kind.Grandma ? Mathf.Clamp01(-here.y / 12f) : 0f;
            float sit = kind == Kind.Grandma ? 1f : sitDrop > 0f ? Mathf.Clamp01(drop / sitDrop) : 0f;
            float duck = sitDrop > 0f || kind == Kind.Grandma ? 0f : drop;

            // Hips: on the seat, or over the feet with a small bounce in every step.
            float bounce = moving * Mathf.Abs(Mathf.Sin(stride)) * 1.6f * k, run = Mathf.InverseLerp(80f, 150f, speed) * moving;
            float seat = kind == Kind.Grandma ? SeatedHip : SeatHeight + SeatedHip, bend = Mathf.Lerp(0.8f, 3.5f, run) * moving * k;
            Vector3 hip = new Vector3(0f, Mathf.Lerp(hipY - bend + bounce, seat, sit) - duck * 0.55f, Mathf.Lerp(0f, kind == Kind.Grandma ? -5f : -3f, sit));
            float spine = headHeight - hipY, upright = Mathf.Max(1f, headAt.y - hip.y);
            if (duck > 0f) hip.z -= Mathf.Sqrt(Mathf.Max(0f, spine * spine - Mathf.Min(upright, spine) * Mathf.Min(upright, spine))) * 0.6f;
            float swing = Mathf.Sin(stride) * moving;
            Quaternion hipTurn = Quaternion.Euler(0f, -swing * 6f, Mathf.Cos(stride) * moving * 2.5f);
            Put(hips, hip, hipTurn);

            // Chest: from the waist toward the neck, which hangs under the head.
            float headAbove = neckY + 8.5f * k - neckY;
            Vector3 waist = hip + hipTurn * new Vector3(0f, waistY - hipY, 0f), under = headAt + new Vector3(0f, -headAbove, -0.6f) + Vector3.back * run * 2f;
            Quaternion chestTurn = Quaternion.FromToRotation(Vector3.up, under - waist) * Quaternion.Euler(0f, swing * 7f, 0f);
            float breath = Application.isPlaying ? Mathf.Sin(Time.time * 1.5f + (int)kind) * 0.12f : 0f;
            Vector3 chestAt = under - chestTurn * new Vector3(0f, neckY - waistY, 0f); // hang the chest on the neck, so no gap opens there
            Put(chest, Vector3.Lerp(waist, chestAt, 0.75f) + Vector3.up * breath, chestTurn);
            Quaternion headTurn = Quaternion.Inverse(transform.rotation) * head.rotation;
            // Somebody who looks into their lap bends the neck only so far; the eyes do the rest.
            Vector3 looks = headTurn * Vector3.forward;
            float down = -Mathf.Asin(Mathf.Clamp(looks.y, -1f, 1f)) * Mathf.Rad2Deg;
            if (down > NeckBend) headTurn = Quaternion.AngleAxis((down - NeckBend) * -0.7f, headTurn * Vector3.right) * headTurn;
            if (face != null) face.rotation = transform.rotation * headTurn;
            faceMoves?.Tick(dt, down);
            Put(neck, headAt, Quaternion.Slerp(chestTurn, headTurn, 0.7f));

            for (int s = 0; s < 2; s++)
            {
                float side = s == 0 ? -1f : 1f, phase = Mathf.Repeat(stride + (s == 0 ? 0f : Mathf.PI), Mathf.PI * 2f);
                // Legs. In the first half of its cycle a foot stands and stays behind, in the second it swings forward.
                bool stands = phase < Mathf.PI;
                float t = stands ? phase / Mathf.PI : phase / Mathf.PI - 1f, reach = size.stepLength * 0.5f * moving;
                float z = stands ? Mathf.Lerp(reach, -reach, t) : Mathf.Lerp(-reach, reach, Mathf.SmoothStep(0f, 1f, t)), lift = stands ? 0f : Mathf.Sin(t * Mathf.PI) * Mathf.Lerp(3.5f, 11f, run) * k * moving;
                float toe = (stands ? Mathf.Max(0f, t - 0.6f) * 60f : Mathf.Lerp(40f, -14f, t)) * moving;
                var foot = new Vector3(side * legX * (sit > 0.5f ? 1.25f : 0.92f), floor + ankleY + lift, z);
                if (sit > 0f) foot = Vector3.Lerp(foot, new Vector3(side * legX * 1.15f, floor + ankleY, hip.z + thigh * 0.98f + side * 1.5f), sit);
                if (kneel > 0f) { foot = Vector3.Lerp(foot, new Vector3(side * legX, floor + ankleY * 0.6f, -shin * 0.8f), kneel); toe = Mathf.Lerp(toe, 70f, kneel); }
                Vector3 hipJoint = hip + hipTurn * new Vector3(side * legX, 0f, 0f);
                FigureLab.Reach(hipJoint, foot, thigh, shin, Vector3.forward + Vector3.up * sit + Vector3.right * side * 0.12f, out Vector3 up, out Vector3 low);
                Vector3 knee = hipJoint + up * thigh;
                Put(s == 0 ? legL : legR, hipJoint, FigureLab.Pointing(up));
                Put(s == 0 ? kneeL : kneeR, knee, FigureLab.Pointing(low));
                Put(s == 0 ? footL : footR, knee + low * shin, Quaternion.Euler(toe, side * 6f, 0f));

                // Arms.
                Vector3 shoulder = Vector3.Lerp(waist, chestAt, 0.75f) + chestTurn * new Vector3(side * shoulderX, shoulderY - waistY, 0f);
                Transform dance = s == 0 ? leftArm : rightArm, clap = s == 0 ? leftClap : rightClap;
                Vector3 upper, lower, outward = Vector3.right * side;
                float follow = 10f;
                Vector3? hand = null;
                Vector3 elbowSide = Vector3.down * 0.7f + outward * 0.8f + Vector3.back * 0.5f;
                if (clap != null && clap.gameObject.activeInHierarchy) { hand = transform.InverseTransformPoint(clap.position) + new Vector3(side * 1.6f, -3f, 0f); follow = 60f; LayAside(side); }
                else if (kind == Kind.Grandma) hand = Knitting(side);
                else if (dish != null && dish.gameObject.activeInHierarchy) hand = transform.InverseTransformPoint(dish.position) + new Vector3(side * 8.4f, 1.6f, -2f);
                else if (s == 1 && phone != null && phone.gameObject.activeInHierarchy) hand = transform.InverseTransformPoint(phone.position) + new Vector3(1.4f, 1.2f, -1.6f);
                if (dance != null && dance.gameObject.activeInHierarchy)
                {
                    upper = transform.InverseTransformDirection(-dance.up);
                    lower = (upper + Vector3.up * 0.35f * Mathf.Clamp01(1f - Mathf.Abs(upper.y)) + Vector3.forward * 0.28f).normalized;
                }
                else if (hand.HasValue) FigureLab.Reach(shoulder, hand.Value + Vector3.up * 2f * k, upperArm, foreArm + 3f * k, elbowSide, out upper, out lower);
                else
                {
                    float back = -Mathf.Cos(stride + (s == 0 ? 0f : Mathf.PI)) * moving * Mathf.Lerp(24f, 48f, run), elbow = Mathf.Lerp(12f, 85f, run) + 14f * moving;
                    upper = Quaternion.Euler(back, 0f, side * (kind == Kind.Laylo ? 12f : 8f)) * Vector3.down;
                    lower = Quaternion.Euler(back - elbow, 0f, side * 2f) * Vector3.down;
                    if (sit > 0f)
                    {
                        FigureLab.Reach(shoulder, knee + new Vector3(-side * 1.5f, 5.5f * k, -5f), upperArm, foreArm + 3f * k, elbowSide, out Vector3 u2, out Vector3 l2);
                        upper = Vector3.Slerp(upper, u2, sit);
                        lower = Vector3.Slerp(lower, l2, sit);
                    }
                    follow = 25f;
                }
                float ease = placed && dt > 0f ? 1f - Mathf.Exp(-follow * dt) : placed && Application.isPlaying ? 0f : 1f;
                arms[s * 2] = Vector3.Slerp(arms[s * 2], upper, ease).normalized;
                arms[s * 2 + 1] = Vector3.Slerp(arms[s * 2 + 1], lower, ease).normalized;
                Quaternion upTurn = FigureLab.Pointing(arms[s * 2]), lowTurn = FigureLab.Pointing(arms[s * 2 + 1]);
                Vector3 elbowAt = shoulder + arms[s * 2] * upperArm, wrist = elbowAt + arms[s * 2 + 1] * foreArm;
                Put(s == 0 ? armL : armR, shoulder, upTurn);
                Put(s == 0 ? elbowL : elbowR, elbowAt, lowTurn);
                Put(s == 0 ? handL : handR, wrist, lowTurn);
                if (s == 0 && suitcase != null) suitcase.localPosition = wrist + arms[1] * 5.5f;
            }
            placed = true;
        }

        // Her hands work in her lap as long as the needles click, and stop when they stop: the warning can be seen, too.
        private Vector3 Knitting(float side)
        {
            bool clicks = Application.isPlaying && grandma != null && grandma.enabled && grandma.Knits;
            float beat = clicks ? Time.time * 9f : 0f;
            var hand = new Vector3(side * (4.2f + 0.5f * Mathf.Sin(beat)), 18.5f + side * 0.7f * Mathf.Sin(beat), 15.5f + 0.6f * Mathf.Cos(beat) * side);
            Transform needle = side < 0f ? needleL : needleR;
            if (needle != null)
            {
                needle.localPosition = hand + new Vector3(-side * 3f, -3.4f, 1.5f);
                needle.localRotation = Quaternion.Euler(3f * Mathf.Sin(beat) * side, 0f, 5f * Mathf.Sin(beat + side));
            }
            return hand;
        }

        // While she claps, the knitting lies in her lap.
        private void LayAside(float side)
        {
            Transform needle = side < 0f ? needleL : needleR;
            if (needle != null) needle.SetLocalPositionAndRotation(new Vector3(side * 0.8f, 12.5f, 13f + side), Quaternion.Euler(0f, side * 24f, 0f));
        }

        private void Put(int bone, Vector3 at, Quaternion turn) => bones[bone].SetLocalPositionAndRotation(at, turn);
    }
}
