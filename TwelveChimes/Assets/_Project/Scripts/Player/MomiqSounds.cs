using System.Collections.Generic;
using UnityEngine;
using TwelveChimes.Core;
using TwelveChimes.World;

namespace TwelveChimes.Player
{
    /// <summary>
    /// What Momiq himself sounds like: felt boots on wood, cardboard or crackling needles, a soft thump when he lands,
    /// hands that catch hold, and the wire inside him that creaks when he freezes or gets tired. All quiet and high, so
    /// they never cover the sounds that warn the player (the needles, footsteps, the giggle).
    /// </summary>
    public class MomiqSounds : MonoBehaviour
    {
        private const int Variants = 4;

        [SerializeField] private MomiqController controller;
        [SerializeField] private GripSystem grip;
        [SerializeField] private MomiqTuning movement;
        [SerializeField] private MomiqSoundTuning tuning;
        [Tooltip("2D source on Momiq.")]
        [SerializeField] private AudioSource source;

        private enum Act { Step, Land, Grab }
        private static readonly Dictionary<(SurfaceKind, Act), AudioClip[]> made = new Dictionary<(SurfaceKind, Act), AudioClip[]>();
        private static AudioClip[] cloth, creaks;
        private static AudioClip stiffen;

        private MomiqState last;
        private float fallSpeed, nextCreak;
        private int lastPick = -1;
        private MomiqFeet feet;

        private void Awake()
        {
            if (controller != null && grip != null && movement != null && tuning != null && source != null) return;
            Debug.LogError("MomiqSounds: fill in Controller, Grip, Movement, Tuning and Source.", this);
            enabled = false;
        }

        private void Start() => Make(); // now, not in the middle of the first jump

        private void OnEnable()
        {
            if (controller == null) return;
            controller.StateChanged += HandleState;
            controller.FrozenChanged += HandleFrozen;
        }

        private void OnDisable()
        {
            if (controller != null) { controller.StateChanged -= HandleState; controller.FrozenChanged -= HandleFrozen; }
            if (feet != null) feet.Stepped -= HandleStep;
        }

        private void Update()
        {
            if (Time.deltaTime <= 0f) return;
            if (feet == null && (feet = GetComponentInChildren<MomiqFeet>()) != null) feet.Stepped += HandleStep; // the model arrives when the game starts
            if (controller.State == MomiqState.Airborne) fallSpeed = -controller.Velocity.y;

            float left = grip.Grip / movement.gripLowWarning;
            if (controller.State != MomiqState.Hanging || left >= 1f || Time.time < nextCreak) return;
            nextCreak = Time.time + Mathf.Lerp(tuning.creakEveryAtEnd, tuning.creakEvery, left);
            Play(creaks, tuning.creak);
        }

        private void HandleStep(float speed)
        {
            if (controller.IsFrozen) return;
            float running = Mathf.InverseLerp(movement.walkSpeed, movement.runSpeed, speed);
            float walking = Mathf.InverseLerp(0f, movement.walkSpeed, speed);
            Play(Clips(controller.GroundCollider, Act.Step), Mathf.Lerp(tuning.walk * walking, tuning.run, running));
        }

        private void HandleState(MomiqState now)
        {
            switch (now)
            {
                case MomiqState.Airborne when last == MomiqState.Grounded && controller.Velocity.y > 1f:
                    Play(cloth, tuning.jump);
                    break;
                case MomiqState.Grounded when last == MomiqState.Airborne:
                    float hard = Mathf.InverseLerp(tuning.landSoft, tuning.landHard, fallSpeed);
                    if (hard > 0f) Play(Clips(controller.GroundCollider, Act.Land), Mathf.Lerp(0.25f, 1f, hard) * tuning.land, 1.08f - 0.16f * hard);
                    break;
                case MomiqState.Hanging:
                    Play(Clips(controller.CurrentHold?.Collider, Act.Grab), tuning.grab);
                    break;
                case MomiqState.Climbing:
                    Play(cloth, tuning.climb, 0.8f);
                    break;
            }
            last = now;
        }

        private void HandleFrozen(bool frozen)
        {
            if (frozen) { source.pitch = 1f; source.PlayOneShot(stiffen, tuning.freeze); }
        }

        private AudioClip[] Clips(Collider thing, Act act)
        {
            SurfaceKind kind = Surface.Of(thing, transform.position);
            foreach (var r in tuning.recordings)
            {
                if (r.surface != kind) continue;
                AudioClip[] real = act == Act.Step ? r.steps : act == Act.Land ? r.landings : r.grabs;
                if (real != null && real.Length > 0) return real;
            }
            return made[(kind, act)];
        }

        private void Play(AudioClip[] clips, float volume, float pitch = 1f)
        {
            if (clips == null || volume <= 0.001f) return;
            int pick = Random.Range(0, clips.Length);
            if (pick == lastPick) pick = (pick + 1) % clips.Length; // the same one twice sounds like a machine
            lastPick = pick;
            source.pitch = pitch * Random.Range(1f - tuning.pitchSpread, 1f + tuning.pitchSpread);
            source.PlayOneShot(clips[pick], volume);
        }

        private static void Make()
        {
            if (made.Count > 0 && cloth != null && cloth[0] != null) return;
            made.Clear();
            foreach (SurfaceKind kind in System.Enum.GetValues(typeof(SurfaceKind)))
                foreach (Act act in System.Enum.GetValues(typeof(Act)))
                {
                    var clips = new AudioClip[Variants];
                    for (int i = 0; i < Variants; i++) clips[i] = Make(kind, act, (int)kind * 100 + (int)act * 10 + i + 1);
                    made[(kind, act)] = clips;
                }
            cloth = new AudioClip[3];
            creaks = new AudioClip[3];
            for (int i = 0; i < 3; i++)
            {
                cloth[i] = SoundLab.Silence(0.22f).Noise(900 + i, 0f, 0.2f, 500f, 2600f, 1f, 0.04f).ToClip("MomiqCloth", 0.5f);
                float hz = 820f + 130f * i;
                creaks[i] = SoundLab.Silence(0.2f).Tone(0f, 0.07f, hz, hz * 1.25f, 0.6f, 0.01f).Tone(0.06f, 0.12f, hz * 1.1f, hz * 0.85f, 0.5f, 0.01f)
                    .Tone(0f, 0.16f, hz * 2.7f, hz * 2.9f, 0.18f, 0.01f).Grains(950 + i, 0f, 0.15f, 14, 1500f, 5000f, 0.4f).ToClip("MomiqCreak", 0.6f);
            }
            stiffen = SoundLab.Silence(0.12f).Tone(0f, 0.05f, 1900f, 1500f, 0.5f).Tone(0.02f, 0.08f, 620f, 560f, 0.5f).Noise(970, 0f, 0.03f, 1500f, 6000f, 0.6f).ToClip("MomiqStiffen", 0.6f);
        }

        // A felt boot: a soft low thump, and on top of it what the surface answers.
        private static AudioClip Make(SurfaceKind kind, Act act, int seed)
        {
            bool land = act == Act.Land, grab = act == Act.Grab;
            float size = land ? 1.7f : 1f;
            float wobble = 1f + 0.07f * ((seed * 7) % 5 - 2);
            float[] s = SoundLab.Silence(land ? 0.45f : grab ? 0.35f : 0.2f);
            if (!grab) s.Tone(0f, 0.09f * size, 190f / size * wobble, 90f / size, 0.7f).Noise(seed, 0f, 0.06f * size, 120f, 900f, 0.6f);
            else s.Noise(seed, 0f, 0.05f, 300f, 1800f, 0.7f).Tone(0f, 0.05f, 320f * wobble, 220f, 0.35f);
            switch (kind)
            {
                case SurfaceKind.Wood:
                    s.Tone(0f, 0.08f * size, 420f * wobble, 380f, 0.45f).Tone(0f, 0.05f, 980f * wobble, 930f, 0.2f).Noise(seed + 1, 0f, 0.02f, 1200f, 4500f, 0.35f);
                    break;
                case SurfaceKind.Branch:
                    s.Grains(seed + 1, 0f, 0.13f * size, land || grab ? 42 : 16, 2500f, 9000f, land || grab ? 0.5f : 0.3f)
                        .Noise(seed + 2, 0.005f, 0.12f * size, 1800f, 7000f, land ? 0.3f : 0.16f, 0.015f);
                    break;
                case SurfaceKind.Card:
                    s.Tone(0f, 0.12f * size, 150f * wobble, 120f, 0.8f).Noise(seed + 1, 0f, 0.09f * size, 250f, 1400f, 0.6f).Grains(seed + 2, 0f, 0.06f, 8, 2000f, 6000f, 0.2f);
                    break;
                case SurfaceKind.Tinsel:
                    s.Grains(seed + 1, 0f, 0.16f * size, land || grab ? 60 : 26, 5000f, 14000f, 0.55f).Tone(0f, 0.1f, 5200f * wobble, 5000f, 0.06f);
                    break;
                case SurfaceKind.Cloth:
                    s.Noise(seed + 1, 0f, 0.1f * size, 200f, 1500f, 0.7f, 0.008f);
                    break;
            }
            return s.ToClip($"Momiq{act}{kind}", 0.8f);
        }
    }
}
