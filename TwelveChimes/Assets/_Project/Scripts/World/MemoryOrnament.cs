using System.Collections.Generic;
using TwelveChimes.Core;
using TwelveChimes.Player;
using TwelveChimes.UI;
using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>
    /// An old ornament on a small detour. When Momiq touches it the game pauses and a card shows a
    /// past New Year in the flat. It glows until it is found; the save remembers it.
    /// No collider: touching is by distance, so it never blocks sight or Momiq's way.
    /// </summary>
    public class MemoryOrnament : MonoBehaviour
    {
        [Tooltip("Drag Settings/MemoryTuning here.")]
        [SerializeField] private MemoryTuning tuning;
        [Tooltip("The memory it shows (Settings/Dialogue).")]
        [SerializeField] private MemoryStory story;
        [Tooltip("The card on the HUD.")]
        [SerializeField] private MemoryCardUI card;
        [Tooltip("The part that swells and glows.")]
        [SerializeField] private Renderer body;
        [Tooltip("The branch it is clipped to. It follows that branch when it bends.")]
        [SerializeField] private Transform branch;
        [Tooltip("Stays dark until this ornament has told everything, so the memory can't give its secret away. Empty = it glows from the start.")]
        [SerializeField] private TalkingOrnament toldFirst;
        [Tooltip("Momiq. Empty = found automatically.")]
        [SerializeField] private MomiqController momiq;

        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        private static readonly List<MemoryOrnament> all = new List<MemoryOrnament>();
        public static IReadOnlyList<MemoryOrnament> All => all;

        public bool Found { get; private set; }
        public MemoryStory Story => story;
        public Transform Branch => branch;
        /// <summary>Glows and can be touched.</summary>
        public bool Open { get; private set; }

        private Vector3 branchLocalPoint, baseScale;
        private float momiqMiddle;
        private MaterialPropertyBlock block;

        private void Awake()
        {
            if (tuning == null || story == null || card == null || body == null || branch == null)
            {
                Debug.LogError("MemoryOrnament: fill in Tuning, Story, Card, Body and Branch.", this);
                enabled = false;
                return;
            }
            // Remembered in the branch's own space, so a bent branch carries the ornament with it.
            branchLocalPoint = branch.InverseTransformPoint(transform.position);
            baseScale = body.transform.localScale;
            block = new MaterialPropertyBlock();
        }

        private void OnEnable() => all.Add(this);
        private void OnDisable() => all.Remove(this);

        // The SaveSystem's Start runs earlier, so a loaded save is already known here.
        private void Start()
        {
            if (momiq == null) momiq = FindAnyObjectByType<MomiqController>();
            if (momiq != null) momiqMiddle = momiq.GetComponent<CharacterController>().center.y;
            Found = SaveSystem.Instance != null && SaveSystem.Instance.HasFoundMemory(story.saveId);
            Open = !Found && ToldFirst;
            SetGlow(Open);
        }

        private void Update()
        {
            if (Found || momiq == null || MemoryCardUI.IsOpen) return;
            if (!Open)
            {
                if (!ToldFirst) return;
                Open = true;
                SetGlow(true);
            }
            body.transform.localScale = baseScale * (1f + tuning.pulseAmount * Mathf.Sin(Time.time * tuning.pulseRate * Mathf.PI * 2f));
            // Not while the screen fades after a catch: the card would open over the respawn.
            if (CheckpointManager.Instance != null && CheckpointManager.Instance.Respawning) return;
            Vector3 middle = momiq.transform.position + Vector3.up * momiqMiddle;
            if (Vector3.Distance(middle, body.transform.position) <= tuning.touchReach) card.Open(story, tuning, HandleClosed);
        }

        // Counted when the card closes (read or skipped), so quitting in the middle doesn't lose it.
        private void HandleClosed()
        {
            Found = true;
            Open = false;
            body.transform.localScale = baseScale;
            SetGlow(false);
            GameEvents.RaiseMemoryFound(this);
        }

        private bool ToldFirst => toldFirst == null || toldFirst.Heard;

        private void LateUpdate() => transform.position = branch.TransformPoint(branchLocalPoint);

        private void SetGlow(bool on)
        {
            body.GetPropertyBlock(block);
            block.SetColor(EmissionColor, on ? tuning.glow : Color.black);
            body.SetPropertyBlock(block);
        }
    }
}
