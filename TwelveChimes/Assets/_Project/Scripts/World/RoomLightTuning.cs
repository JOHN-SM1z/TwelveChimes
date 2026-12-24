using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>The light in the room: in the evening, from 10 PM (ceiling lamp off) and on the next morning.</summary>
    [CreateAssetMenu(menuName = "Twelve Chimes/Room Light Tuning")]
    public class RoomLightTuning : ScriptableObject
    {
        [System.Serializable]
        public class Mood
        {
            [Tooltip("Light that comes from everywhere: from above, from the sides and back up from the floor.")]
            public Color above = Color.grey, beside = Color.grey, below = Color.grey;
            [Tooltip("The main light: colour as a temperature (K), brightness, and where it comes from (degrees: height, compass).")]
            [Range(1500f, 12000f)] public float keyKelvin = 3400f;
            [Min(0f)] public float key = 1f;
            [Tooltip("Light on the walls and the ceiling.")]
            [Min(0f)] public float walls = 8000f;
            [Tooltip("How brightly the ceiling lamp's own shades glow.")]
            [Min(0f)] public float shades = 3f;
            [Tooltip("Cold light from the window.")]
            [Min(0f)] public float window = 1500f;
            [Tooltip("A soft light that shines on nobody but Momiq, from the camera's side: the player must always find him.")]
            [Min(0f)] public float momiq = 0f;
            [Tooltip("The air: far things fade a little into this colour.")]
            public Color haze = new Color(0.1f, 0.08f, 0.07f);
        }

        public Mood evening = new Mood
        {
            above = new Color(0.4f, 0.36f, 0.32f), beside = new Color(0.33f, 0.29f, 0.26f), below = new Color(0.24f, 0.18f, 0.13f),
            keyKelvin = 4300f, key = 1.6f, walls = 13000f, shades = 3.2f, window = 900f, momiq = 3f, haze = new Color(0.16f, 0.11f, 0.08f)
        };
        [Tooltip("From 10 PM. The main light's brightness is set by GarlandTuning (Room Light), as before.")]
        public Mood night = new Mood
        {
            above = new Color(0.085f, 0.095f, 0.15f), beside = new Color(0.075f, 0.08f, 0.12f), below = new Color(0.07f, 0.055f, 0.05f),
            keyKelvin = 5200f, key = 0.4f, walls = 1100f, shades = 0f, window = 2600f, momiq = 9f, haze = new Color(0.03f, 0.035f, 0.055f)
        };
        public Mood morning = new Mood
        {
            above = new Color(0.55f, 0.6f, 0.68f), beside = new Color(0.45f, 0.48f, 0.53f), below = new Color(0.3f, 0.26f, 0.22f),
            keyKelvin = 6200f, key = 1.7f, walls = 14000f, shades = 0f, window = 9000f, haze = new Color(0.5f, 0.55f, 0.62f)
        };
        [Tooltip("Behind the title: the lamp is off and the tree gives the light.")]
        public Mood title = new Mood
        {
            above = new Color(0.07f, 0.075f, 0.12f), beside = new Color(0.065f, 0.065f, 0.1f), below = new Color(0.06f, 0.045f, 0.04f),
            keyKelvin = 5200f, key = 0.16f, walls = 750f, shades = 0f, window = 2600f, momiq = 0f, haze = new Color(0.03f, 0.03f, 0.05f)
        };
        [Tooltip("In the morning the main light comes in through the window (degrees: height, compass).")]
        public Vector2 morningSun = new Vector2(38f, 168f);
        [Tooltip("The light on people, as a share of the light on the walls.")]
        [Range(0f, 2f)] public float peopleShare = 1f;
        [Tooltip("How thick the air is.")]
        [Range(0f, 0.01f)] public float hazeDensity = 0.0019f;
    }
}
