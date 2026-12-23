using System.Collections;
using TwelveChimes.Core;
using TwelveChimes.Player;
using TwelveChimes.UI;
using TwelveChimes.Watchers;
using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>
    /// An ornament that talks to Momiq once, when he comes close (a trigger zone). Lines appear as
    /// subtitles with a short blip, no voice acting. Humans can't hear ornaments, so talking never
    /// raises suspicion; Momiq can keep moving while he listens.
    /// If he is caught mid-conversation it stops, and starts again next time he comes by (or right
    /// after the respawn, with Tells Again When Caught).
    /// </summary>
    [RequireComponent(typeof(SphereCollider))]
    public class TalkingOrnament : MonoBehaviour
    {
        [Tooltip("What this ornament says.")]
        [SerializeField] private OrnamentDialogue dialogue;
        [Tooltip("The HUD subtitle line.")]
        [SerializeField] private SubtitleUI subtitles;
        [Tooltip("Plays the blip. A 2D AudioSource on this object.")]
        [SerializeField] private AudioSource blipSource;
        [Tooltip("The branch it hangs from. It follows that branch when it bends. Empty = stays put.")]
        [SerializeField] private Transform hangFrom;
        [Tooltip("Talk again every time Momiq comes back (off = only once, after all lines were heard).")]
        [SerializeField] private bool repeat;
        [Tooltip("Caught in the middle: start again right after the respawn, even if Momiq is no longer close. For stories he must not miss.")]
        [SerializeField] private bool tellsAgainWhenCaught;
        [Tooltip("Stay quiet until this phone call is over, so two people never talk at once. Empty = don't wait.")]
        [SerializeField] private StoryCall waitForCall;
        [Tooltip("Stay quiet until this chase is over and nobody stares at the tree any more. Empty = don't wait.")]
        [SerializeField] private CatChase waitForChase;
        [Tooltip("The same ornament in its old place: switched off when this one is switched on. Empty = none.")]
        [SerializeField] private GameObject movedFrom;

        public bool Heard => heardThisSession || (SaveSystem.Instance?.HasHeardOrnament(SaveId) ?? false);
        public string SaveId => dialogue == null ? null : dialogue.saveId;
        public bool Talking => routine != null;
        /// <summary>Momiq has met him and hasn't heard everything yet (he may still be waiting for his turn).</summary>
        public bool HasMoreToTell => met && !Heard;
        public OrnamentDialogue Dialogue => dialogue;

        private bool heardThisSession;
        private bool met; // Momiq came by and hasn't been told everything yet
        private bool quiet;
        private Coroutine routine;
        private Vector3 hangLocalPoint;
        private AudioClip placeholderBlip;

        private void Reset()
        {
            GetComponent<SphereCollider>().isTrigger = true;
        }

        private void Awake()
        {
            if (dialogue == null || subtitles == null)
            {
                Debug.LogError("TalkingOrnament: fill in Dialogue and Subtitles.", this);
                enabled = false;
                return;
            }
            // Remembered in the branch's own space, so a bent branch carries the ornament with it.
            if (hangFrom != null) hangLocalPoint = hangFrom.InverseTransformPoint(transform.position);
            if (dialogue.blip == null) placeholderBlip = MakePlaceholderBlip();
        }

        private void OnEnable()
        {
            GameEvents.OnRespawned += HandleRespawned;
            if (movedFrom != null) movedFrom.SetActive(false);
        }

        private void OnDisable()
        {
            GameEvents.OnRespawned -= HandleRespawned;
            Stop();
        }

        private void LateUpdate()
        {
            // Position only: an ornament on a string keeps hanging straight down.
            if (hangFrom != null) transform.position = hangFrom.TransformPoint(hangLocalPoint);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!enabled || quiet || Talking || (Heard && !repeat)) return;
            if (other.GetComponent<MomiqController>() != null) met = true;
        }

        private void Update()
        {
            if (!met || Talking) return;
            if (waitForCall != null && !waitForCall.Finished || waitForChase != null && !waitForChase.Finished) return;
            routine = StartCoroutine(Talk());
        }

        private IEnumerator Talk()
        {
            GameEvents.RaiseDialogueStarted(this);
            yield return new WaitForSeconds(dialogue.startDelay);
            foreach (string line in dialogue.lines)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                PlayBlip();
                subtitles.Show(this, dialogue.speaker, dialogue.speakerColor, line);
                yield return new WaitForSeconds(dialogue.LineTime(line));
                subtitles.Hide(this);
                yield return new WaitForSeconds(dialogue.gapBetweenLines);
            }
            routine = null;
            met = false;
            heardThisSession = true;
            GameEvents.RaiseDialogueFinished(this);
        }

        // Caught or fell off: the conversation is interrupted, not counted as heard.
        private void HandleRespawned()
        {
            Stop();
            if (!tellsAgainWhenCaught) met = false;
        }

        /// <summary>His moment is over: nothing more this evening, also not when Momiq comes back.</summary>
        public void Quiet()
        {
            quiet = true;
            Stop();
            met = false;
        }

        private void Stop()
        {
            if (routine == null) return;
            StopCoroutine(routine);
            routine = null;
            if (subtitles != null) subtitles.Hide(this);
        }

        private void PlayBlip()
        {
            if (blipSource == null) return;
            blipSource.pitch = dialogue.blipPitch * (1f + Random.Range(-dialogue.blipPitchJitter, dialogue.blipPitchJitter));
            blipSource.PlayOneShot(dialogue.blip != null ? dialogue.blip : placeholderBlip, dialogue.blipVolume);
        }

        // Two quick rising beeps, like a tiny radio, so the prototype needs no sound files.
        // Replace with a real sound later (Dialogue asset > Blip).
        private const int BlipSampleRate = 44100;
        private const float BeepLength = 0.045f, BeepGap = 0.025f;

        private static AudioClip MakePlaceholderBlip()
        {
            int beep = Mathf.CeilToInt(BlipSampleRate * BeepLength), gap = Mathf.CeilToInt(BlipSampleRate * BeepGap);
            var data = new float[beep * 2 + gap];
            float[] freqs = { 880f, 1175f };
            for (int b = 0; b < 2; b++)
            {
                int start = b * (beep + gap);
                for (int i = 0; i < beep; i++)
                {
                    float t = i / (float)BlipSampleRate;
                    float envelope = Mathf.Min(1f, i / 80f) * Mathf.Min(1f, (beep - i) / 300f); // no clicks
                    data[start + i] = Mathf.Sin(2f * Mathf.PI * freqs[b] * t) * envelope * 0.5f;
                }
            }
            AudioClip clip = AudioClip.Create("PlaceholderBlip", data.Length, 1, BlipSampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private void OnDrawGizmos()
        {
            var zone = GetComponent<SphereCollider>();
            if (zone == null) return;
            Gizmos.color = Heard ? new Color(0.5f, 0.5f, 0.5f, 0.4f) : new Color(0.6f, 0.8f, 1f, 0.6f);
            Gizmos.DrawWireSphere(transform.TransformPoint(zone.center), zone.radius * transform.lossyScale.x);
        }
    }
}
