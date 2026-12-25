using System.Collections.Generic;
using TwelveChimes.Core;
using TwelveChimes.Player;
using TwelveChimes.World;
using UnityEngine;

namespace TwelveChimes.Watchers
{
    public enum WatcherAlert { Calm, Suspicious, Caught }

    /// <summary>
    /// A human who can notice Momiq. Every Check Interval it asks: is Momiq in range, inside
    /// my view cone, and not hidden behind something? If so and he is moving, suspicion rises.
    /// At 100 he is caught. Where the person looks is decided by a behaviour script
    /// (e.g. GrandmaBehaviour) that turns the Eyes transform.
    /// </summary>
    public class Watcher : MonoBehaviour
    {
        private const float MaxSuspicion = 100f;
        private static readonly List<Watcher> all = new List<Watcher>();
        public static IReadOnlyList<Watcher> All => all;

        /// <summary>Debug (F3): when true, no watcher gains suspicion. Never on in normal play.</summary>
        public static bool Blind { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Blind = false;

        [Tooltip("Name shown in the UI and debug overlay.")]
        [SerializeField] private string displayName = "Grandma";
        [Tooltip("Drag Settings/WatcherTuning here.")]
        [SerializeField] private WatcherTuning tuning;
        [Tooltip("Where the person sees from. Its blue (forward) arrow is where they look.")]
        [SerializeField] private Transform eyes;
        public Vector3 EyePosition => eyes != null ? eyes.position : transform.position;
        [Tooltip("Momiq. Empty = found automatically.")]
        [SerializeField] private MomiqController target;

        // Three points on Momiq (feet, chest, head), so half-hidden means half as noticeable.
        private static readonly float[] SamplePointHeights = { 0.2f, 0.9f, 1.6f };

        private float nextCheckTime;
        private float lastSeenTime = float.NegativeInfinity;
        private float graceUntil;
        private bool looking, lookForgiven; // forgiven: it was already going on when he was put back on the tree
        private float lookStart;
        private bool caughtRaised; // raise Caught once per catch, not every tick until the respawn

        /// <summary>The twelve chimes: everyone looks at the TV and nobody notices anything on the tree. Set by the Finale.</summary>
        public static bool EveryoneAtTheTv { get; set; }
        public string DisplayName => displayName;
        /// <summary>
        /// False while the person is busy and not watching (Mom walking, at the table, in the kitchen).
        /// Set by the behaviour script.
        /// </summary>
        public bool Attentive { get; set; } = true;
        /// <summary>Set by StartleReaction: a loud noise has this person staring at the tree, whatever their routine says.</summary>
        public bool Startled { get; set; }
        /// <summary>Set by the behaviour script: the warning is on (needles or steps stop, a giggle, a shout), the look comes next.</summary>
        public bool AboutToLook { get; set; }
        /// <summary>Set by StartleReaction: heard the crash, but the eyes are not on the tree yet.</summary>
        public bool AboutToStare { get; set; }
        /// <summary>Eyes on the tree, and this look can catch him.</summary>
        public bool LooksNow => HasEyesOnTheTree && !lookForgiven;
        /// <summary>A look is coming: the player's time to freeze.</summary>
        public bool Warns => (AboutToLook || AboutToStare) && !HasEyesOnTheTree && !EveryoneAtTheTv;
        private bool HasEyesOnTheTree => (Attentive || Startled) && !EveryoneAtTheTv;
        public float Suspicion { get; private set; }
        public float Suspicion01 => Suspicion / MaxSuspicion;
        /// <summary>Fraction of Momiq visible at the last check (0, 1/3, 2/3, 1).</summary>
        public float Visibility { get; private set; }
        public WatcherAlert Alert => Suspicion >= MaxSuspicion ? WatcherAlert.Caught
            : Suspicion >= tuning.suspiciousThreshold ? WatcherAlert.Suspicious : WatcherAlert.Calm;

        private void Awake()
        {
            if (tuning == null || eyes == null)
            {
                Debug.LogError($"Watcher '{name}': fill in Tuning and Eyes.", this);
                enabled = false;
            }
        }

        private void OnEnable() => all.Add(this);
        private void OnDisable() => all.Remove(this);

        private void Start()
        {
            if (target == null) target = FindAnyObjectByType<MomiqController>();
            // Spread watchers over frames so they don't all raycast at once.
            nextCheckTime = Time.time + Random.Range(0f, tuning.checkInterval);
        }

        // Late, when every head has its final pose for this frame. In Update a startled person's own routine had
        // just turned the head back to the knitting, so the stare noticed nothing.
        private void LateUpdate()
        {
            if (target == null || Time.time < nextCheckTime) return;
            float interval = tuning.checkInterval;
            nextCheckTime = Time.time + interval;
            Tick(interval);
        }

        private void Tick(float dt)
        {
            FollowTheLook();
            Visibility = 0f;
            float rate = 0f;

            if (TryGetViewFactors(out float distanceMult, out float edgeMult, out float visibility))
            {
                Visibility = visibility;
                if (visibility > 0f && !target.IsFrozen && !Blind)
                {
                    float stillness = target.IsMoving ? 1f : tuning.stillUnfrozenMultiplier;
                    rate = tuning.baseRate * distanceMult * edgeMult * visibility * stillness
                        * tuning.lightMultiplier * GameSettings.Current.suspicion // the assist in the menu
                        * Garland.Exposure // the 10 PM lights: lit = faster, dark = slower
                        * WallCarpet.Exposure; // red and white in front of the red and white carpet
                }
            }

            // The tree is shaking from the dancers' stomp: every ornament moves, so his moving means nothing.
            // It doesn't calm anyone down either. A frozen or hidden Momiq (rate 0) does, as always.
            // Whoever is still looking when it stops has to find him again: the look starts softly once more.
            if (TreeShake.HidesMovement)
            {
                lookStart = Time.time;
                if (rate > 0f) return;
            }

            if (rate > 0f && Time.time >= graceUntil)
            {
                lastSeenTime = Time.time;
                Suspicion = Mathf.Min(MaxSuspicion, Suspicion + rate * Focus * dt);
                if (Suspicion >= MaxSuspicion && !caughtRaised)
                {
                    caughtRaised = true;
                    GameEvents.RaiseCaught(this);
                }
            }
            else if (rate <= 0f && Time.time - lastSeenTime >= tuning.decayDelay)
            {
                Suspicion = Mathf.Max(0f, Suspicion - tuning.decayRate * dt);
                if (Suspicion < MaxSuspicion) caughtRaised = false;
            }
        }

        // Remembers when a look began. A forgiven one ends when the eyes leave the tree; the next one counts again.
        private void FollowTheLook()
        {
            if (!HasEyesOnTheTree) { looking = lookForgiven = false; return; }
            if (looking) return;
            looking = true;
            lookStart = Time.time;
        }

        // Nobody spots a tiny ornament in the first instant: from 0 to 1 over the first moments of a look.
        private float Focus => tuning.focusTime <= 0f ? 1f : Mathf.Clamp01((Time.time - lookStart) / tuning.focusTime);

        private bool TryGetViewFactors(out float distanceMult, out float edgeMult, out float visibility)
        {
            distanceMult = edgeMult = visibility = 0f;
            if (!LooksNow) return false;
            Vector3 eye = eyes.position;
            Vector3 chest = target.transform.position + Vector3.up * SamplePointHeights[1];
            Vector3 toTarget = chest - eye;
            float distance = toTarget.magnitude;
            if (distance > tuning.viewDistance) return false;

            float halfFov = tuning.fovDegrees * 0.5f;
            float angle = Vector3.Angle(eyes.forward, toTarget);
            if (angle > halfFov) return false;

            edgeMult = angle > halfFov - tuning.coneEdgeDegrees ? tuning.edgeMultiplier : 1f;
            distanceMult = distance < tuning.closeDistance ? tuning.closeMultiplier
                         : distance > tuning.farDistance ? tuning.farMultiplier : 1f;

            // Line of sight: a point counts as seen if nothing on the blocking layers is in the way.
            // (Rays don't aim at Momiq's own collider: it is switched off while he hangs.)
            int seen = 0;
            foreach (float h in SamplePointHeights)
            {
                Vector3 p = target.transform.position + Vector3.up * h;
                Vector3 d = p - eye;
                float len = d.magnitude;
                if (!Physics.Raycast(eye, d / len, len - 0.05f, tuning.blockingLayers, QueryTriggerInteraction.Ignore)) seen++;
            }
            visibility = seen / (float)SamplePointHeights.Length;
            return true;
        }

        /// <summary>
        /// Back to calm, and no suspicion for a short grace period. Used after a respawn. Whoever is looking at that moment
        /// (usually the one who caught him) finishes that look without noticing: there was no warning the player could still hear.
        /// </summary>
        public void ResetSuspicion()
        {
            Suspicion = 0f;
            caughtRaised = false;
            lookForgiven = HasEyesOnTheTree;
            graceUntil = Time.time + tuning.graceAfterRespawn;
        }

        /// <summary>Suspicion can't rise for the next seconds (after a pause, so the player can find his place again).</summary>
        public void HoldOff(float seconds) => graceUntil = Mathf.Max(graceUntil, Time.time + seconds);

        public static void ResetAll()
        {
            foreach (Watcher w in all) w.ResetSuspicion();
        }

        private void OnDrawGizmos()
        {
            if (eyes == null || tuning == null) return;
            Gizmos.color = !Application.isPlaying ? Color.green
                : !LooksNow ? Color.gray
                : Alert == WatcherAlert.Caught ? Color.red
                : Alert == WatcherAlert.Suspicious ? Color.yellow : Color.green;

            Vector3 o = eyes.position;
            float half = tuning.fovDegrees * 0.5f;
            float r = tuning.viewDistance;
            const int Rays = 12;
            Vector3 prev = Vector3.zero;
            for (int i = 0; i <= Rays; i++)
            {
                // A ring of rays around the cone's edge, plus the centre line.
                Quaternion around = Quaternion.AngleAxis(360f * i / Rays, eyes.forward);
                Vector3 dir = around * (Quaternion.AngleAxis(half, eyes.up) * eyes.forward);
                Vector3 end = o + dir * r;
                if (i % 3 == 0) Gizmos.DrawLine(o, end);
                if (i > 0) Gizmos.DrawLine(prev, end);
                prev = end;
            }
            Gizmos.DrawLine(o, o + eyes.forward * r);
        }
    }
}
