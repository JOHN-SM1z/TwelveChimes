using UnityEngine;
using UnityEngine.Rendering;

namespace TwelveChimes.World
{
    /// <summary>
    /// The light in the room, apart from the garland, the TV and the star: ceiling lamp, window, the light that comes
    /// from everywhere, the haze and what glass reflects. The Garland tells it when the ceiling lamp goes off (10 PM)
    /// and when it is the next morning. Looks only: what people notice is decided by the Watchers and the Garland.
    /// </summary>
    public class RoomLight : MonoBehaviour
    {
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor"), MorningId = Shader.PropertyToID("_Morning");

        [Tooltip("Drag Settings/RoomLightTuning here.")]
        [SerializeField] private RoomLightTuning tuning;
        [Tooltip("The main light (Directional Light). At 10 PM the Garland dims it.")]
        [SerializeField] private Light key;
        [Tooltip("Lights only the walls and the ceiling, so they are brighter near the lamp.")]
        [SerializeField] private Light walls;
        [Tooltip("Lights only people and Mosh, from high above, so it is about as bright everywhere.")]
        [SerializeField] private Light people;
        [Tooltip("The cold light in front of the window.")]
        [SerializeField] private Light window;
        [Tooltip("The ceiling lamp's glass shades.")]
        [SerializeField] private Renderer[] shades;
        [Tooltip("The view through the window.")]
        [SerializeField] private Renderer view;
        [Tooltip("What glass and metal reflect. Taken again when the light changes.")]
        [SerializeField] private ReflectionProbe reflections;

        [Tooltip("Momiq's own soft light, and Momiq.")]
        [SerializeField] private Light momiqLight;
        [SerializeField] private Transform momiq;

        /// <summary>The group of light that only Momiq's light belongs to.</summary>
        public const uint OnlyMomiq = 1u << 2;

        /// <summary>The main light, and one high above the room: people walk close by the light of the walls, which would burn them out.</summary>
        public const uint OnPeople = 1u << 0 | HighLight, HighLight = 1u << 3;

        public static RoomLight Instance { get; private set; }

        private MaterialPropertyBlock block;
        private float takeReflectionsAt = -1f;
        private bool title;

        private void Awake()
        {
            if (tuning == null || key == null || walls == null || people == null || window == null || view == null || reflections == null || momiqLight == null || momiq == null)
            {
                Debug.LogError("RoomLight: fill in Tuning, Key, Walls, People, Window, View, Reflections, Momiq Light and Momiq.", this);
                enabled = false;
                return;
            }
            Instance = this;
            block = new MaterialPropertyBlock();
            key.intensity = tuning.evening.key; // before the Garland remembers it as "the lamp is on"
            Show(tuning.evening, tuning.evening, 0f);
            takeReflectionsAt = 0f;
        }

        private void OnDestroy() { if (Instance == this) Instance = null; }

        // His model is put on him when the game starts, so this can't be done in the Editor.
        private void Start()
        {
            foreach (Renderer part in momiq.GetComponentsInChildren<Renderer>(true)) part.renderingLayerMask |= OnlyMomiq;
        }

        private void LateUpdate()
        {
            momiqLight.enabled = momiqLight.intensity > 0f && Camera.main != null;
            if (!momiqLight.enabled) return;
            Vector3 chest = momiq.position + Vector3.up, toEye = (Camera.main.transform.position - chest).normalized;
            momiqLight.transform.position = chest + toEye * 3f + Vector3.up * 2.2f + Camera.main.transform.right * 1.2f;
        }

        private void Update()
        {
            if (takeReflectionsAt < 0f || Time.time < takeReflectionsAt) return;
            takeReflectionsAt = -1f;
            reflections.RenderProbe();
        }

        /// <summary>How bright the main light is while the ceiling lamp burns.</summary>
        public float LampKey => tuning.evening.key;

        /// <summary>The dark room behind the title, and back to the evening. After 10 PM the Garland then dims it again.</summary>
        public void SetTitle(bool on)
        {
            if (!enabled) return;
            title = on;
            RoomLightTuning.Mood mood = on ? tuning.title : tuning.evening;
            Show(mood, mood, 0f);
            key.intensity = mood.key;
            takeReflectionsAt = 0f; // glass must not reflect the other room
        }

        /// <summary>From the evening (0) to the dark room after 10 PM (1). The main light's brightness is the Garland's.</summary>
        public void SetNight(float dark)
        {
            if (!enabled || title) return;
            Show(tuning.evening, tuning.night, dark);
            if (dark <= 0f || dark >= 1f) takeReflectionsAt = Time.time + 0.5f;
        }

        public void SetMorning()
        {
            if (!enabled) return;
            Show(tuning.morning, tuning.morning, 0f);
            key.intensity = tuning.morning.key;
            key.transform.rotation = Quaternion.Euler(tuning.morningSun.x, tuning.morningSun.y, 0f);
            block.Clear();
            block.SetFloat(MorningId, 1f);
            view.SetPropertyBlock(block);
            takeReflectionsAt = 0f;
        }

        private void Show(RoomLightTuning.Mood from, RoomLightTuning.Mood to, float t)
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Color.Lerp(from.above, to.above, t);
            RenderSettings.ambientEquatorColor = Color.Lerp(from.beside, to.beside, t);
            RenderSettings.ambientGroundColor = Color.Lerp(from.below, to.below, t);
            RenderSettings.fogColor = Color.Lerp(from.haze, to.haze, t);
            RenderSettings.fogDensity = tuning.hazeDensity;
            key.useColorTemperature = true;
            key.colorTemperature = Mathf.Lerp(from.keyKelvin, to.keyKelvin, t);
            walls.intensity = Mathf.Lerp(from.walls, to.walls, t);
            people.intensity = walls.intensity * tuning.peopleShare;
            window.intensity = Mathf.Lerp(from.window, to.window, t);
            momiqLight.intensity = Mathf.Lerp(from.momiq, to.momiq, t);
            float glow = Mathf.Lerp(from.shades, to.shades, t);
            foreach (Renderer shade in shades)
            {
                shade.GetPropertyBlock(block);
                block.SetColor(EmissionId, new Color(1f, 0.8f, 0.55f) * glow);
                shade.SetPropertyBlock(block);
            }
        }
    }
}
