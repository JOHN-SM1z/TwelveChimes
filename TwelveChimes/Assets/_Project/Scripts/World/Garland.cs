using System.Collections.Generic;
using TwelveChimes.Core;
using TwelveChimes.Player;
using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>
    /// Steady: string A lit, string B dark. Blink: the strings swap. Chase: a lit group runs up the
    /// garland. Fade: all bulbs brighten and dim together.
    /// </summary>
    public enum GarlandMode { Steady, Blink, Chase, Fade }

    /// <summary>
    /// The garland of Stage 4 (10 PM). Leave its GameObject switched OFF in the scene: the StageClock
    /// switches it on. Then the ceiling lamp goes off and the bulbs light up. In its light people
    /// notice Momiq faster, in the dark slower (the Watchers ask ExposureOf). Only the part of the
    /// tree that carries the garland counts, so the earlier stages keep their balance.
    /// Right next to a hot bulb his grip drains (GripSystem), and at 0 he hops away from it.
    /// The light mode decides which bulbs are lit when. SwitchMode goes to the next one through a
    /// short blackout.
    /// </summary>
    public class Garland : MonoBehaviour
    {
        private const float BodyHeight = 1.8f; // Momiq, feet to hat
        // Flash safety: no bulb switches on or off more than 2 times per second, whatever the mode,
        // the tuning or the cheat key ask for. Not a tuning number on purpose.
        private const float MinSwitchGap = 0.5f;
        private static readonly int SkyExposureId = Shader.PropertyToID("_Exposure");

        [Tooltip("Drag Settings/GarlandTuning here.")]
        [SerializeField] private GarlandTuning tuning;
        [Tooltip("Momiq. Empty = found automatically.")]
        [SerializeField] private MomiqController momiq;
        [Tooltip("All bulbs, from the lowest branch up.")]
        [SerializeField] private GarlandBulb[] bulbs;
        [Tooltip("The light mode at 10 PM.")]
        [SerializeField] private GarlandMode startMode = GarlandMode.Steady;
        [Tooltip("Light and dark count only while Momiq's feet are above this height (units).")]
        [SerializeField] private float sectionBottom = 92.9f;
        [Tooltip("The room's main light (the ceiling lamp). It dims at 10 PM.")]
        [SerializeField] private Light roomLamp;
        [Tooltip("Plays the bulbs' hum. A 2D AudioSource on this object.")]
        [SerializeField] private AudioSource humSource;
        [Tooltip("The hum, a loop. Empty = a generated placeholder.")]
        [SerializeField] private AudioClip humClip;

        public static Garland Instance { get; private set; }
        public GarlandTuning Tuning => tuning;
        public IReadOnlyList<GarlandBulb> Bulbs => bulbs;
        public float SectionBottom => sectionBottom;
        public GarlandMode Mode { get; private set; }
        /// <summary>True between the button's click and the start of the next mode.</summary>
        public bool Blackout { get; private set; }
        /// <summary>True while Momiq is on the garland's part of the tree.</summary>
        public bool InSection { get; private set; }
        /// <summary>True while a lit bulb shines on Momiq.</summary>
        public bool MomiqLit { get; private set; }
        /// <summary>True while a hot bulb burns Momiq.</summary>
        public bool MomiqInHeat { get; private set; }

        private GripSystem grip;
        private float lampStart, ambientStart, skyStart, roomFade;
        private Material daySky, nightSky;
        private float modeTime; // seconds since this mode started
        private float darkTime; // seconds of blackout so far
        private float[] levels, targets, switchedAt, distances;
        private int[] nearestFirst;

        /// <summary>How much faster (or slower) people notice Momiq because of the light on him. 1 = no garland here.</summary>
        public static float Exposure
        {
            get
            {
                if (Instance == null || !Instance.InSection) return 1f;
                return Instance.MomiqLit ? Instance.tuning.litMultiplier : Instance.tuning.darkMultiplier;
            }
        }

        private void Awake()
        {
            if (tuning == null || bulbs == null || bulbs.Length == 0 || roomLamp == null || humSource == null)
            {
                Debug.LogError("Garland: fill in Tuning, Bulbs, Room Lamp and Hum Source.", this);
                enabled = false;
                return;
            }
            if (momiq == null) momiq = FindAnyObjectByType<MomiqController>();
            if (momiq != null) grip = momiq.GetComponent<GripSystem>();
            Mode = startMode;
            levels = new float[bulbs.Length];
            targets = new float[bulbs.Length];
            switchedAt = new float[bulbs.Length];
            distances = new float[bulbs.Length];
            nearestFirst = new int[bulbs.Length];
            for (int i = 0; i < bulbs.Length; i++) { nearestFirst[i] = i; switchedAt[i] = float.NegativeInfinity; }
            // Not "as it is now": a saved evening that goes on after 10 PM starts behind the dark title.
            lampStart = RoomLight.Instance != null ? RoomLight.Instance.LampKey : roomLamp.intensity;
            ambientStart = RenderSettings.ambientIntensity;
            daySky = RenderSettings.skybox;
            if (daySky != null && daySky.HasProperty(SkyExposureId))
            {
                // A copy: changing the shared sky material would darken every scene that uses it.
                skyStart = daySky.GetFloat(SkyExposureId);
                nightSky = new Material(daySky);
                RenderSettings.skybox = nightSky;
            }
            humSource.clip = humClip != null ? humClip : MakePlaceholderHum();
            humSource.loop = true;
            humSource.volume = 0f;
        }

        private void OnEnable()
        {
            if (!enabled) return; // a missing field was reported in Awake
            Instance = this;
            humSource.Play();
        }

        private void OnDisable()
        {
            if (Instance == this) Instance = null;
            if (grip != null) grip.HeatDrain = 0f;
        }

        private void OnDestroy()
        {
            if (nightSky == null) return;
            if (RenderSettings.skybox == nightSky) RenderSettings.skybox = daySky;
            Destroy(nightSky);
        }

        private void Update()
        {
            DimRoom();
            modeTime += Time.deltaTime;
            if (Blackout) RunBlackout();
            if (momiq == null) return;

            Vector3 feet = momiq.transform.position;
            float nearestLit = float.PositiveInfinity, nearestHot = float.PositiveInfinity;
            GarlandBulb hotBulb = null;
            for (int i = 0; i < bulbs.Length; i++)
            {
                levels[i] = Mathf.MoveTowards(levels[i], SafeTarget(i), Time.deltaTime / tuning.switchTime);
                distances[i] = GarlandBulb.DistanceToBody(bulbs[i].Position, feet, BodyHeight);
            }
            SortByDistance();

            int lights = 0;
            foreach (int i in nearestFirst)
            {
                bool cast = levels[i] > 0f && lights < tuning.realLights;
                if (cast) lights++;
                bulbs[i].Show(levels[i], cast, tuning);
                if (bulbs[i].IsLit) nearestLit = Mathf.Min(nearestLit, distances[i]);
                if (hotBulb == null && bulbs[i].IsHot) { hotBulb = bulbs[i]; nearestHot = distances[i]; }
            }

            InSection = feet.y >= sectionBottom;
            MomiqLit = InSection && nearestLit <= tuning.glowRadius;
            MomiqInHeat = nearestHot <= tuning.heatRadius;
            if (grip != null) Burn(hotBulb);
            humSource.volume = tuning.humVolume * Mathf.Clamp01(1f - nearestLit / tuning.humRange);
        }

        private void Burn(GarlandBulb hotBulb)
        {
            grip.HeatDrain = MomiqInHeat ? tuning.heatGripDrain : 0f;
            // Hanging at 0 he simply lets go (GripSystem). Standing, he would otherwise stay there for free.
            if (!MomiqInHeat || grip.Grip > 0f || momiq.State != MomiqState.Grounded) return;
            grip.HeatDrain = 0f;
            momiq.KnockBack(CoolSide(hotBulb), tuning.heatHopSpeed, tuning.heatHopUp, tuning.heatHopTime, 0f);
            GameEvents.RaiseHeatHop(hotBulb);
        }

        // Along the branch toward its other bulbs. The middle between them is always cool (Check Branch
        // Reach tests it), while "straight away from the bulb" could mean the trunk, the needles or a fall.
        private Vector3 CoolSide(GarlandBulb hotBulb)
        {
            Vector3 toOthers = Vector3.zero;
            foreach (GarlandBulb bulb in bulbs)
                if (bulb.Branch == hotBulb.Branch) toOthers += bulb.Position - hotBulb.Position;
            return Vector3.Project(toOthers, hotBulb.Branch.up);
        }

        /// <summary>The button was pressed: everything goes dark for a moment, then the next mode starts.</summary>
        public void SwitchMode()
        {
            if (Blackout) return;
            Blackout = true;
            darkTime = 0f;
        }

        private void RunBlackout()
        {
            // A bulb that lit up just before the click may stay on up to MinSwitchGap longer (flash
            // safety). Count the dark time from the last bulb, so the player always gets all of it.
            foreach (float target in targets)
                if (GarlandBulb.CountsAsLit(target)) return;
            darkTime += Time.deltaTime;
            if (darkTime >= tuning.blackoutTime) NextMode();
        }

        /// <summary>Starts a light mode at once, from its beginning.</summary>
        public void SetMode(GarlandMode mode)
        {
            Blackout = false;
            Mode = mode;
            modeTime = 0f;
        }

        /// <summary>Steady, Blink, Chase, Fade, and round again.</summary>
        public void NextMode() => SetMode((GarlandMode)(((int)Mode + 1) % System.Enum.GetValues(typeof(GarlandMode)).Length));

        /// <summary>
        /// How bright a bulb should be, 0 to 1, <paramref name="time"/> seconds into a mode.
        /// <paramref name="index"/> counts the bulbs from the lowest up.
        /// </summary>
        public static float ModeLevel(GarlandMode mode, float time, int index, int stringIndex, GarlandTuning tuning)
        {
            switch (mode)
            {
                case GarlandMode.Blink:
                    return stringIndex == Mathf.FloorToInt(time / tuning.blinkInterval) % 2 ? 1f : 0f;
                case GarlandMode.Chase:
                    // Groups follow each other at a fixed distance, so a longer garland gets more groups
                    // instead of longer waits in the dark.
                    int repeat = Mathf.Max(tuning.chaseRepeat, tuning.chaseGroup + 1);
                    int first = Mathf.FloorToInt(time / tuning.chaseStep) % repeat; // lowest bulb of the lit group
                    return (index % repeat - first + repeat) % repeat < tuning.chaseGroup ? 1f : 0f;
                case GarlandMode.Fade:
                    // Starts dark, so the first thing the player sees is the light coming, not a hit.
                    return 0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * time / tuning.fadePeriod);
                default:
                    return stringIndex == 0 ? 1f : 0f;
            }
        }

        // What the mode wants, held back if this bulb switched less than MinSwitchGap ago.
        private float SafeTarget(int i)
        {
            float want = Blackout ? 0f : ModeLevel(Mode, modeTime, i, bulbs[i].StringIndex, tuning);
            if (GarlandBulb.CountsAsLit(want) != GarlandBulb.CountsAsLit(targets[i]))
            {
                if (Time.time - switchedAt[i] < MinSwitchGap) return targets[i];
                switchedAt[i] = Time.time;
            }
            return targets[i] = want;
        }

        /// <summary>The ceiling lamp goes on again (12:07 AM, the doorbell). The garland goes on burning.</summary>
        public void LampOn()
        {
            roomFade = 1f; // no dimming after this
            roomLamp.intensity = lampStart;
            RenderSettings.ambientIntensity = ambientStart;
            if (RoomLight.Instance != null) RoomLight.Instance.SetNight(0f);
        }

        /// <summary>The next morning: every bulb dark, and the room as bright as before 10 PM.</summary>
        public void SwitchOffForGood()
        {
            foreach (GarlandBulb bulb in bulbs) bulb.Show(0f, false, tuning);
            humSource.Stop();
            roomLamp.intensity = lampStart;
            RenderSettings.ambientIntensity = ambientStart;
            if (nightSky != null) nightSky.SetFloat(SkyExposureId, skyStart);
            if (RoomLight.Instance != null) RoomLight.Instance.SetMorning();
            enabled = false;
        }

        private void DimRoom()
        {
            if (roomFade >= 1f || TitleScene.Showing) return;
            roomFade = Mathf.Min(1f, roomFade + Time.deltaTime / tuning.roomFadeTime);
            roomLamp.intensity = lampStart * Mathf.Lerp(1f, tuning.roomLight, roomFade);
            RenderSettings.ambientIntensity = ambientStart * Mathf.Lerp(1f, tuning.roomAmbient, roomFade);
            if (nightSky != null) nightSky.SetFloat(SkyExposureId, skyStart * Mathf.Lerp(1f, tuning.skyLight, roomFade));
            if (RoomLight.Instance != null) RoomLight.Instance.SetNight(roomFade);
        }

        // The order barely changes from frame to frame, so a simple insertion sort is cheapest
        // (and, unlike Array.Sort with a comparer, makes no garbage).
        private void SortByDistance()
        {
            for (int i = 1; i < nearestFirst.Length; i++)
            {
                int bulb = nearestFirst[i], j = i - 1;
                while (j >= 0 && distances[nearestFirst[j]] > distances[bulb]) { nearestFirst[j + 1] = nearestFirst[j]; j--; }
                nearestFirst[j + 1] = bulb;
            }
        }

        // A soft mains hum, so the prototype needs no audio file. Every tone fits a whole number of
        // times into the clip, so the loop has no click.
        private static AudioClip MakePlaceholderHum()
        {
            const int sampleRate = 44100;
            var data = new float[sampleRate];
            for (int i = 0; i < data.Length; i++)
            {
                float t = 2f * Mathf.PI * i / sampleRate;
                data[i] = 0.5f * Mathf.Sin(100f * t) + 0.25f * Mathf.Sin(200f * t) + 0.12f * Mathf.Sin(400f * t);
            }
            AudioClip clip = AudioClip.Create("PlaceholderHum", data.Length, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
