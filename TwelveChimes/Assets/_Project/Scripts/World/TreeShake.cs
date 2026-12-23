using TwelveChimes.Core;
using TwelveChimes.Player;
using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>
    /// What the dancers' stomp does to the tree. Every branch bounces for a moment. Everything on the
    /// tree is moving then, so people don't notice Momiq (Watcher asks HidesMovement). But if he
    /// is hanging when it hits, it costs him grip. Goes next to DanceMusic.
    /// </summary>
    public class TreeShake : MonoBehaviour
    {
        [Tooltip("Drag Settings/DanceTuning here.")]
        [SerializeField] private DanceTuning tuning;
        [Tooltip("The song that gives the beat.")]
        [SerializeField] private DanceMusic music;
        [Tooltip("Momiq. Empty = found automatically.")]
        [SerializeField] private MomiqController momiq;

        private static TreeShake instance;
        private BranchBend[] branches;
        private GripSystem grip;
        private float shakeUntil = float.NegativeInfinity, nextJolt;

        /// <summary>True while the whole tree sways: Momiq is just one more moving ornament.</summary>
        public static bool HidesMovement => instance != null && instance.Shaking;
        public bool Shaking => Time.time < shakeUntil;
        public float ShakeTimeLeft => Mathf.Max(0f, shakeUntil - Time.time);

        private static readonly int ShakeId = Shader.PropertyToID("_TreeShake");
        private float looks; // 0-1: how much the picture of the tree shakes

        private void Awake()
        {
            if (tuning != null && music != null) return;
            Debug.LogError("TreeShake: fill in Tuning and Music.", this);
            enabled = false;
        }

        private void OnEnable()
        {
            if (!enabled) return; // a missing field was reported in Awake
            instance = this;
            music.Clapped += HandleClap;
            music.Stomped += HandleStomp;
        }

        private void OnDisable()
        {
            if (instance == this) instance = null;
            looks = 0f;
            Shader.SetGlobalFloat(ShakeId, 0f);
            if (music == null) return;
            music.Clapped -= HandleClap;
            music.Stomped -= HandleStomp;
        }

        private void Start()
        {
            if (momiq == null) momiq = FindAnyObjectByType<MomiqController>();
            if (momiq != null) grip = momiq.GetComponent<GripSystem>();
            branches = FindObjectsByType<BranchBend>(FindObjectsSortMode.None);
        }

        private void Update()
        {
            // One push would die out long before the shake is over. The branches must keep moving for
            // as long as he is hidden, or the player can't see when to stop.
            if (Shaking && Time.time >= nextJolt && ShakeTimeLeft >= tuning.joltGap * 0.5f) Jolt();
            // Needles, twigs and glass shake along (TreeLit shader) for exactly as long.
            looks = Mathf.MoveTowards(looks, Shaking ? 1f : 0f, Time.deltaTime * (Shaking ? 12f : 2.5f));
            Shader.SetGlobalFloat(ShakeId, looks);
        }

        private void HandleClap(int number) => Kick(tuning.clapTremble * number / tuning.claps);

        private void HandleStomp()
        {
            shakeUntil = Time.time + tuning.shakeTime;
            Jolt();
            if (momiq == null || grip == null || momiq.State != MomiqState.Hanging) return;
            GameEvents.RaiseStompGrip(); // first: at 0 grip he lets go, and "Grip lost!" is the message that should stay
            grip.LoseGrip(tuning.hangGripCost);
        }

        private void Jolt()
        {
            nextJolt = Time.time + tuning.joltGap;
            Kick(tuning.joltKick);
        }

        private void Kick(float degreesPerSecond)
        {
            if (branches == null) return;
            foreach (BranchBend branch in branches) if (branch != null) branch.Kick(degreesPerSecond);
        }
    }
}
