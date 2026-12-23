using System;
using TwelveChimes.Player;
using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>
    /// The hand that picks Momiq up when somebody notices him. Whoever sees an ornament move thinks it fell and puts it
    /// back, so the same hand sets him down at the checkpoint. Only a picture: CheckpointManager moves him and asks for
    /// the hand. It comes in from the side of the screen with more room, so it never covers the camera.
    /// </summary>
    public class CatchHand : MonoBehaviour
    {
        [Serializable]
        private struct Owner
        {
            [Tooltip("The person this hand belongs to.")]
            public GameObject person;
            public Material skin, sleeve, nails;
            [Tooltip("1 = a grown-up's hand.")]
            public float size;
            [Tooltip("The sleeve reaches down to the wrist.")]
            public bool longSleeve;
        }

        private enum Phase { Away, Reaching, Holding, Leaving }

        [SerializeField] private Owner[] owners;
        [Tooltip("How long the hand needs to get to him (s).")]
        [SerializeField] private float reachTime = 0.32f;
        [Tooltip("How long the fingers need to close (s).")]
        [SerializeField] private float closeTime = 0.12f;
        [Tooltip("How long it needs to let go and leave, after it has put him back (s).")]
        [SerializeField] private float leaveTime = 0.7f;
        [Tooltip("How far away it starts (units).")]
        [SerializeField] private float farAway = 16f;
        [Tooltip("How fast it lifts him while the screen goes dark (units per second).")]
        [SerializeField] private float liftSpeed = 7f;
        [Tooltip("With less room than this above him (units) it pulls him out sideways.")]
        [SerializeField] private float roomAbove = 5f;
        [Tooltip("Where on his body the fingers close, above his feet (units), and half his width there.")]
        [SerializeField] private float gripHeight = 0.95f, halfWidth = 0.42f;
        [Tooltip("What the arm should not come through.")]
        [SerializeField] private LayerMask walls;

        private const int Fingers = 5, Thumb = 4;
        private const float FingerTip = 0.42f, OpenGap = 2.7f;
        // Index, middle, ring, little finger, thumb. The point between thumb and index finger is the origin, the arm goes back along -Z.
        private static readonly Vector3[] Knuckle = { new Vector3(1.75f, 0.95f, -5.1f), new Vector3(1.85f, -0.2f, -5.2f), new Vector3(1.75f, -1.3f, -5.5f), new Vector3(1.5f, -2.25f, -6f), new Vector3(-0.75f, 0.95f, -6.3f) };
        private static readonly float[] First = { 3.1f, 3.3f, 3.1f, 2.5f, 3.6f }, Second = { 2.9f, 3.1f, 2.8f, 2.3f, 3.3f }, Thick = { 0.62f, 0.64f, 0.6f, 0.52f, 0.72f };

        private Transform[] bones;
        private Renderer skin;
        private Mesh mesh;
        private GameObject drawn;
        private bool drawnLong;
        private readonly Material[] worn = new Material[3];
        private MomiqController momiq;
        private Phase phase;
        private float time;
        private Vector3 from, heldFeet, lift;

        /// <summary>How long it takes from being noticed until the fingers have him.</summary>
        public float TakeTime => reachTime + closeTime;

        private void Awake() => Draw(true); // while the scene loads, not at the first catch

        private void OnDestroy() { if (mesh != null) Destroy(mesh); }

        /// <summary>This person's hand reaches for him. False if it isn't a person with a hand.</summary>
        public bool Take(MomiqController target, Component by)
        {
            int i = by == null ? -1 : Array.FindIndex(owners, o => o.person != null && by.transform.IsChildOf(o.person.transform));
            if (i < 0) return false;
            Owner owner = owners[i];
            if (drawnLong != owner.longSleeve) Draw(owner.longSleeve);
            worn[0] = owner.skin;
            worn[1] = owner.sleeve;
            worn[2] = owner.nails;
            skin.sharedMaterials = worn;
            transform.localScale = Vector3.one * owner.size;
            momiq = target;
            momiq.Caught = true; // he goes stiff, too late
            from = Side();
            Begin(Phase.Reaching);
            return true;
        }

        /// <summary>He is at the checkpoint again: let go and leave.</summary>
        public void PutBack()
        {
            if (phase == Phase.Away) return;
            from = Side();
            Begin(Phase.Leaving);
        }

        private void Begin(Phase next)
        {
            phase = next;
            time = 0f;
            skin.enabled = next != Phase.Away;
            if (next != Phase.Away) LateUpdate();
        }

        private void LateUpdate()
        {
            if (phase == Phase.Away || momiq == null) return;
            time += Time.deltaTime;
            float away = 0f, open = 0f;
            switch (phase)
            {
                case Phase.Reaching:
                    float t = Mathf.Clamp01(time / reachTime);
                    away = (1f - t) * (1f - t);
                    open = 1f - Mathf.SmoothStep(0f, 1f, (time - reachTime) / closeTime);
                    if (time >= TakeTime)
                    {
                        heldFeet = momiq.transform.position;
                        // Up and away, or only sideways when there is a branch right above him: lifted through it, he would be lost to the camera.
                        bool roofed = Physics.SphereCast(heldFeet + Vector3.up * gripHeight, 0.4f, Vector3.up, out _, roomAbove, walls, QueryTriggerInteraction.Ignore);
                        lift = roofed ? Vector3.ProjectOnPlane(from, Vector3.up).normalized : Vector3.up + from * 0.8f;
                        phase = Phase.Holding;
                    }
                    break;
                case Phase.Holding:
                    heldFeet += lift * (liftSpeed * Time.deltaTime);
                    momiq.Carry(heldFeet);
                    break;
                case Phase.Leaving:
                    float gone = Mathf.Clamp01(time / leaveTime);
                    open = Mathf.SmoothStep(0f, 1f, gone * 3f);
                    away = Mathf.Pow(Mathf.Clamp01((gone - 0.2f) / 0.8f), 2f);
                    if (gone >= 1f) { Begin(Phase.Away); return; }
                    break;
            }
            Quaternion turn = Quaternion.LookRotation(-from, Vector3.up);
            transform.SetPositionAndRotation(momiq.transform.position + Vector3.up * gripHeight + from * (away * farAway), turn);
            Pose(open);
        }

        // From the left or the right of the screen, wherever there is more room, and a little from above.
        private Vector3 Side()
        {
            Transform cam = Camera.main != null ? Camera.main.transform : transform;
            Vector3 right = Vector3.ProjectOnPlane(cam.right, Vector3.up).normalized, best = right, middle = momiq.transform.position + Vector3.up * gripHeight;
            float most = -1f;
            foreach (float s in new[] { 1f, -1f })
            {
                Vector3 way = (right * s + Vector3.up * 0.42f).normalized;
                float room = Physics.SphereCast(middle + way, 0.8f, way, out RaycastHit hit, farAway, walls, QueryTriggerInteraction.Ignore) ? hit.distance : farAway;
                if (room > most) { most = room; best = way; }
            }
            return best;
        }

        private void Pose(float open)
        {
            float scale = transform.localScale.x, gap = Mathf.Lerp((halfWidth + FingerTip * scale) / scale, OpenGap, open);
            for (int i = 0; i < Fingers; i++)
            {
                Vector3 tip = i switch
                {
                    0 => new Vector3(gap, 0.45f, 0f),
                    1 => new Vector3(gap, -0.5f, 0.05f),
                    2 => new Vector3(Mathf.Lerp(0.5f, 2.2f, open), -1.5f, Mathf.Lerp(-3.4f, -1.2f, open)),
                    3 => new Vector3(Mathf.Lerp(0.3f, 1.9f, open), -2.5f, Mathf.Lerp(-4.3f, -2.4f, open)),
                    _ => new Vector3(-gap, 0f, 0f),
                };
                FigureLab.Reach(Knuckle[i], tip, First[i], Second[i], i == Thumb ? Vector3.left : new Vector3(1f, 0f, 0.35f), out Vector3 a, out Vector3 b);
                bones[1 + i * 2].SetLocalPositionAndRotation(Knuckle[i], FigureLab.Pointing(a));
                bones[2 + i * 2].SetLocalPositionAndRotation(Knuckle[i] + a * First[i], FigureLab.Pointing(b));
            }
        }

        private void Draw(bool longSleeve)
        {
            if (drawn != null) Destroy(drawn);
            if (mesh != null) Destroy(mesh);
            drawnLong = longSleeve;
            var f = new FigureLab();
            MeshLab m = f.Shape;
            m.UvSize = 12f;
            Quaternion lay = Quaternion.Euler(90f, 0f, 0f); // drawn standing up, then laid down: up becomes forward
            int palm = f.Bone(Vector3.zero);
            m.Part(0).At(new Vector3(1.15f, -0.65f, 0f), lay);
            f.Loft(new[]
            {
                new FigureLab.Ring(-46f, 3.6f, 3.6f), new FigureLab.Ring(-28f, 3f, 3.1f), new FigureLab.Ring(-19f, 2.3f, 2.6f), new FigureLab.Ring(-13.5f, 1.5f, 1.95f), new FigureLab.Ring(-11.4f, 1.4f, 1.95f),
                new FigureLab.Ring(-9f, 1.4f, 2.3f), new FigureLab.Ring(-7f, 1.25f, 2.45f), new FigureLab.Ring(-5.6f, 1f, 2.25f), new FigureLab.Ring(-4.8f, 0.55f, 1.7f), new FigureLab.Ring(-4.5f, 0.1f, 0.6f),
            }, 28, 60, 12f);
            // The ball of the thumb.
            m.At(Vector3.zero).Tube(new[] { new Vector3(1.2f, -0.2f, -10.4f), new Vector3(0.4f, 0.5f, -8.4f), Knuckle[Thumb] }, new[] { 1.1f, 1.35f, 0.85f }, 16);
            f.Hang(palm);
            for (int i = 0; i < Fingers; i++)
            {
                Vector3 k = Knuckle[i];
                float first = First[i], length = First[i] + Second[i], r = Thick[i];
                int a = f.Bone(k), b = f.Bone(k + Vector3.down * first);
                m.Part(0).At(k);
                // Thicker at the joints, and a round tip: a tube alone would end like a cut stick.
                float second = Second[i], tip = length - 0.55f;
                m.Tube(new[] { Vector3.up * 0.3f, Vector3.down * (first * 0.25f), Vector3.down * (first * 0.6f), Vector3.down * (first - 0.15f), Vector3.down * (first + 0.35f), Vector3.down * (first + second * 0.4f), Vector3.down * (first + second * 0.62f), Vector3.down * (tip - 0.25f), Vector3.down * tip },
                    new[] { r * 1.1f, r * 1.02f, r * 0.96f, r * 1.05f, r * 0.98f, r * 0.9f, r * 0.94f, r * 0.9f, r * 0.8f }, 24, false);
                m.Ball(Vector3.down * tip, new Vector3(r * 0.8f, 0.55f, r * 0.8f), 24);
                // The nail, on the outside of the finger.
                m.Part(2).Ball(new Vector3(0f, -tip - 0.02f, 0f) + (i == Thumb ? Vector3.left : Vector3.right) * (r * 0.6f), new Vector3(r * 0.3f, 0.52f, r * 0.56f), 18);
                f.Hang(p => FigureLab.Mix(a, b, FigureLab.Step(k.y - first + 0.7f, k.y - first - 0.7f, p.y)));
            }
            float cuff = longSleeve ? -13f : -30f;
            m.Part(1).At(new Vector3(1.15f, -0.65f, 0f), lay);
            f.Loft(new[] { new FigureLab.Ring(-46f, 5f, 5f), new FigureLab.Ring(Mathf.Lerp(cuff, -46f, 0.35f), 3.9f, 4.1f), new FigureLab.Ring(cuff - 2f, 2.7f, 3f), new FigureLab.Ring(cuff, 2.5f, 2.8f) }, 28, 24, 12f, 0.03f, 7, true);
            f.Hang(palm);
            m.Place = Matrix4x4.identity;
            mesh = f.Skin(3);
            bones = f.Build(transform, worn, 50f, mesh);
            drawn = bones[0].parent.gameObject;
            skin = drawn.GetComponent<Renderer>();
            skin.enabled = false;
            Pose(1f);
        }
    }
}
