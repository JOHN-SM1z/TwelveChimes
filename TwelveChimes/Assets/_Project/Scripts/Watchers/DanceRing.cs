using System.Collections;
using TwelveChimes.Core;
using TwelveChimes.World;
using UnityEngine;

namespace TwelveChimes.Watchers
{
    /// <summary>
    /// The 11 PM dance. When the song starts, the guest gets up and Mom fetches Laylo from the kitchen.
    /// Then the three turn in a ring east of the tree. Every few seconds the ring stands still, one of them
    /// shouts and looks at the tree. The claps and stomps of the song are theirs: none before they dance,
    /// and none while a crash has them staring at the tree. Goes next to DanceMusic.
    /// </summary>
    [DefaultExecutionOrder(-55)] // after the beat (-60), before the dancers use their spots
    public class DanceRing : MonoBehaviour
    {
        [Tooltip("Drag Settings/DanceTuning here.")]
        [SerializeField] private DanceTuning tuning;
        [Tooltip("The song on this object.")]
        [SerializeField] private DanceMusic music;
        [Tooltip("The phone call: after loading a save in which it is over, they are already dancing.")]
        [SerializeField] private StoryCall storyCall;
        [SerializeField] private Dancer mom;
        [SerializeField] private Dancer laylo;
        [SerializeField] private Dancer guest;
        [Tooltip("The middle of the dance floor.")]
        [SerializeField] private Transform centre;
        [Tooltip("Where Mom goes to fetch Laylo: in the kitchen, next to her.")]
        [SerializeField] private Transform fetchSpot;

        private const float LoadedWindow = 0.5f; // switched on this soon after the scene started = a loaded save

        private Dancer[] dancers; // in ring order, a third of a circle apart
        private bool loaded, gathering, inRing, atTheTv;
        private float angle, turning, nextLookIn;
        private Dancer lastLooker;

        /// <summary>They are dancing right now: claps and stomps can happen.</summary>
        public bool Dancing => inRing && !AnyoneStartled;
        /// <summary>For the F1 overlay.</summary>
        public string Status => atTheTv ? "at the TV" : inRing ? (Looker != null ? $"{Looker.DisplayName}: {Looker.Phase}" : $"next look in {Mathf.Max(0f, nextLookIn):0.0}s")
            : gathering ? "gathering" : "not yet";
        public Dancer Looker
        {
            get
            {
                if (dancers != null) foreach (Dancer d in dancers) if (d.TurnedAway) return d;
                return null;
            }
        }

        private bool AnyoneStartled
        {
            get
            {
                foreach (Dancer d in dancers) if (d.Startled) return true;
                return false;
            }
        }

        private void Awake()
        {
            if (tuning == null || music == null || storyCall == null || mom == null || laylo == null || guest == null || centre == null || fetchSpot == null)
            {
                Debug.LogError("DanceRing: fill in every field.", this);
                enabled = false;
                return;
            }
            dancers = new[] { guest, laylo, mom };
            angle = tuning.ringStartAngle;
            nextLookIn = RandomLookGap();
        }

        private void Start() => loaded = Time.timeSinceLevelLoad < LoadedWindow;

        /// <summary>11:59 PM: whatever they are doing, all three go to the TV. <paramref name="atOnce"/> = a loaded save: they are there already.</summary>
        public void GoToTheTv(Television tv, bool atOnce)
        {
            if (atTheTv) return;
            StopAllCoroutines(); // they may still have been on the way to the dance
            atTheTv = true;
            inRing = false;
            for (int i = 0; i < dancers.Length; i++) StartCoroutine(GoToTheTv(dancers[i], tv.WatchSpot(i), tv.Screen.position, atOnce));
        }

        private IEnumerator GoToTheTv(Dancer dancer, Vector3 spot, Vector3 screen, bool atOnce)
        {
            while (!dancer.TakeOver(atOnce)) yield return null;
            if (!atOnce)
            {
                dancer.WalkTo(spot);
                while (!dancer.Arrived) yield return null;
            }
            dancer.WatchTv(spot, screen, atOnce);
        }

        private void Update()
        {
            if (atTheTv) return;
            if (!inRing)
            {
                if (gathering) return;
                // Only a save in which the call was already over. If the call still has to come after
                // loading, they walk to the dance floor like in an evening played in one go.
                bool dancedBefore = loaded && storyCall.Finished;
                loaded = false;
                if (dancedBefore) { gathering = true; StartCoroutine(StandInRing()); }
                else if (music.Playing) { gathering = true; StartCoroutine(Gather()); }
                return;
            }

            // The ring stands still from the shout until the look is over.
            bool still = !music.Playing || !Dancing || Looker != null;
            turning = Mathf.MoveTowards(turning, still ? 0f : 1f, Time.deltaTime / Mathf.Max(0.01f, tuning.ringStopTime));
            angle += turning * tuning.turnPerBeat * Time.deltaTime / music.BeatLength;
            for (int i = 0; i < dancers.Length; i++) dancers[i].MoveWithRing(Spot(i), centre.position);

            if (still) return;
            nextLookIn -= Time.deltaTime;
            if (nextLookIn <= 0f) SomeoneLooks();
        }

        private void SomeoneLooks()
        {
            Dancer looker;
            do looker = dancers[Random.Range(0, dancers.Length)]; while (looker == lastLooker);
            lastLooker = looker;
            float seconds = Random.Range(tuning.lookMin, Mathf.Max(tuning.lookMin, tuning.lookMax));
            music.Hush(tuning.shoutWarning + seconds);
            looker.Look(seconds);
            nextLookIn = RandomLookGap(); // only counts down while the ring turns
        }

        private float RandomLookGap() => Random.Range(tuning.lookGapMin, Mathf.Max(tuning.lookGapMin, tuning.lookGapMax));

        private IEnumerator StandInRing()
        {
            foreach (Dancer d in dancers) while (!d.TakeOver(atOnce: true)) yield return null;
            EnterRing(atOnce: true);
        }

        private IEnumerator Gather()
        {
            Coroutine guestComes = StartCoroutine(GuestComes());
            while (!mom.TakeOver(atOnce: false)) yield return null;
            mom.WalkTo(fetchSpot.position);
            while (!mom.Arrived) yield return null;
            while (!laylo.TakeOver(atOnce: false)) yield return null; // still running to the kitchen
            yield return new WaitForSeconds(tuning.fetchPause);
            laylo.WalkTo(Spot(1));
            mom.WalkTo(Spot(2));
            while (!mom.Arrived || !laylo.Arrived) yield return null;
            yield return guestComes;
            EnterRing(atOnce: false);
        }

        private IEnumerator GuestComes()
        {
            while (!guest.TakeOver(atOnce: false)) yield return null;
            guest.WalkTo(Spot(0));
            while (!guest.Arrived) yield return null;
        }

        private void EnterRing(bool atOnce)
        {
            for (int i = 0; i < dancers.Length; i++) dancers[i].JoinRing(Spot(i), centre.position, atOnce);
            inRing = true;
        }

        private Vector3 Spot(int index)
        {
            float a = (angle + index * 360f / dancers.Length) * Mathf.Deg2Rad;
            return centre.position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * tuning.ringRadius;
        }
    }
}
