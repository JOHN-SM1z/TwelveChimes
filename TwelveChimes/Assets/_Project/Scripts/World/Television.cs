using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>
    /// The TV on the east wall. All evening it only glows. At 11:59 PM it shows a clock, and its big hand
    /// goes to twelve on the first chime. Its light wanders slowly: never a flash.
    /// </summary>
    public class Television : MonoBehaviour
    {
        [Tooltip("The picture. Its material needs Emission switched on.")]
        [SerializeField] private Renderer screen;
        [Tooltip("The clock on the screen. Hidden until 11:59 PM.")]
        [SerializeField] private GameObject clock;
        [Tooltip("The big hand. It turns round its own middle, about the line that comes out of the screen.")]
        [SerializeField] private Transform minuteHand;
        [Tooltip("The light it throws into the room. No shadows.")]
        [SerializeField] private Light glow;
        [SerializeField] private Color eveningColor = new Color(0.25f, 0.4f, 0.65f);
        [SerializeField] private Color clockColor = new Color(0.55f, 0.7f, 1f);
        [Tooltip("Brightness of the picture and of the light, in the evening and with the clock.")]
        [SerializeField] private float eveningEmission = 0.35f;
        [SerializeField] private float clockEmission = 0.45f;
        [SerializeField] private float eveningLight = 150f;
        [SerializeField] private float clockLight = 900f;
        [Tooltip("How much the light wanders (0-1) and how fast (changes per second; keep it below 2, so it never flashes).")]
        [Range(0f, 0.5f)] [SerializeField] private float wander = 0.2f;
        [Range(0f, 2f)] [SerializeField] private float wanderSpeed = 0.7f;
        [Tooltip("Where the people stand to watch: Mom, Laylo, the guest.")]
        [SerializeField] private Transform[] watchSpots;

        private const float OneMinuteToTwelve = -6f; // degrees of the big hand

        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private MaterialPropertyBlock block;
        private bool midnight;

        /// <summary>What everyone looks at.</summary>
        public Transform Screen => screen.transform;
        public Vector3 WatchSpot(int index) => watchSpots[index % watchSpots.Length].position;

        private void Awake()
        {
            if (screen == null || clock == null || minuteHand == null || glow == null || watchSpots == null || watchSpots.Length == 0)
            {
                Debug.LogError("Television: fill in Screen, Clock, Minute Hand, Glow and at least one Watch Spot.", this);
                enabled = false;
                return;
            }
            block = new MaterialPropertyBlock();
            clock.SetActive(false);
        }

        public void ShowClock()
        {
            midnight = true;
            clock.SetActive(true);
            SetClock(0);
        }

        public void SwitchOff()
        {
            clock.SetActive(false);
            block.SetColor(EmissionId, Color.black);
            screen.SetPropertyBlock(block);
            glow.enabled = false;
            enabled = false;
        }

        /// <summary>The first chime is twelve o'clock; before it, it is one minute to twelve.</summary>
        public void SetClock(int chimes) => minuteHand.localRotation = Quaternion.AngleAxis(chimes > 0 ? 0f : OneMinuteToTwelve, Vector3.forward);

        private void Update()
        {
            float level = 1f + wander * (Mathf.PerlinNoise(Time.time * wanderSpeed, 0.5f) * 2f - 1f);
            Color color = midnight ? clockColor : eveningColor;
            block.SetColor(EmissionId, color * ((midnight ? clockEmission : eveningEmission) * level));
            screen.SetPropertyBlock(block);
            glow.color = color;
            glow.intensity = (midnight ? clockLight : eveningLight) * level;
        }
    }
}
