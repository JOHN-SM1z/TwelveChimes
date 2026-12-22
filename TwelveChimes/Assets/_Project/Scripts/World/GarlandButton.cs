using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>
    /// The garland's button box on the floor by the tree. Laylo runs to it and presses it (KidBehaviour):
    /// a loud click, then the garland goes dark for a moment and starts its next light mode.
    /// Until the garland is on (10 PM) the button does nothing.
    /// </summary>
    public class GarlandButton : MonoBehaviour
    {
        [Tooltip("Drag Settings/GarlandTuning here.")]
        [SerializeField] private GarlandTuning tuning;
        [Tooltip("Where the person who presses it stands (on the NavMesh).")]
        [SerializeField] private Transform standSpot;
        [Tooltip("The red cap that goes down when pressed.")]
        [SerializeField] private Transform cap;
        [Tooltip("How far the cap goes down (units) and how long it stays down (s).")]
        [SerializeField] private float capTravel = 0.6f;
        [SerializeField] private float capDownTime = 0.25f;
        [Tooltip("Plays the click. 2D, so it is loud wherever Momiq is: the click is the warning.")]
        [SerializeField] private AudioSource clickSource;
        [Tooltip("The click. Empty = a generated placeholder.")]
        [SerializeField] private AudioClip clickClip;

        private Vector3 capUp;
        private float capDownUntil = float.NegativeInfinity;
        private bool automatic;
        private float nextAutoSwitch;

        /// <summary>True while there is a lit garland to switch.</summary>
        public bool Works => enabled && Garland.Instance != null;
        /// <summary>
        /// On = nobody is at the button any more (Laylo left): the garland switches by itself, with the
        /// same click and blackout.
        /// </summary>
        public bool Automatic
        {
            get => automatic;
            set
            {
                if (value && !automatic) nextAutoSwitch = Time.time + tuning.autoSwitchGap;
                automatic = value;
            }
        }
        /// <summary>On = the dance gives the beat: it calls SwitchOnBeat, and the timer here waits.</summary>
        public bool FollowsMusic { get; set; }
        public Vector3 StandSpot => standSpot.position;

        private void Awake()
        {
            if (tuning == null || standSpot == null || cap == null || clickSource == null)
            {
                Debug.LogError("GarlandButton: fill in Tuning, Stand Spot, Cap and Click Source.", this);
                enabled = false;
                return;
            }
            capUp = cap.localPosition;
            if (clickClip == null) clickClip = MakePlaceholderClick();
        }

        private void Update()
        {
            if (automatic && !FollowsMusic && Works && Time.time >= nextAutoSwitch) Switch();
            cap.localPosition = Time.time < capDownUntil ? capUp + Vector3.down * capTravel : capUp;
        }

        public void Press()
        {
            if (!Works) return;
            capDownUntil = Time.time + capDownTime;
            Switch();
        }

        /// <summary>The song reached a switching beat. Does nothing while Laylo is still the one who presses.</summary>
        public void SwitchOnBeat()
        {
            if (automatic && Works) Switch();
        }

        private void Switch()
        {
            nextAutoSwitch = Time.time + tuning.autoSwitchGap;
            clickSource.PlayOneShot(clickClip, tuning.clickVolume);
            Garland.Instance.SwitchMode();
        }

        // "Cli-clack": two short hard ticks, the second one lower.
        private static AudioClip MakePlaceholderClick()
        {
            const int sampleRate = 44100;
            const float length = 0.16f, second = 0.07f;
            var data = new float[Mathf.CeilToInt(sampleRate * length)];
            var rng = new System.Random(22);
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)sampleRate;
                bool clack = t >= second;
                float local = clack ? t - second : t;
                float tone = Mathf.Sin(2f * Mathf.PI * (clack ? 900f : 1900f) * local);
                data[i] = (tone * 0.6f + ((float)rng.NextDouble() * 2f - 1f) * 0.4f) * Mathf.Exp(-local * 110f);
            }
            AudioClip clip = AudioClip.Create("PlaceholderClick", data.Length, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
