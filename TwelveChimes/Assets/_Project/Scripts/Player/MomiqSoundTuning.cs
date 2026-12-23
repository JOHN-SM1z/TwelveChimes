using UnityEngine;
using TwelveChimes.World;

namespace TwelveChimes.Player
{
    /// <summary>How loud Momiq is, and real recordings for his sounds. An empty list = the sound made by SoundLab.</summary>
    [CreateAssetMenu(menuName = "Twelve Chimes/Momiq Sound Tuning")]
    public class MomiqSoundTuning : ScriptableObject
    {
        [System.Serializable]
        public class Recordings
        {
            public SurfaceKind surface;
            [Tooltip("One step each. One is picked at random.")] public AudioClip[] steps;
            [Tooltip("Landings.")] public AudioClip[] landings;
            [Tooltip("Hands catching hold.")] public AudioClip[] grabs;
        }

        [Tooltip("Real recordings. A surface that isn't listed uses the made ones.")]
        public Recordings[] recordings = new Recordings[0];

        [Header("Loudness, 0-1")]
        [Range(0f, 1f)] public float walk = 0.16f;
        [Range(0f, 1f)] public float run = 0.28f;
        [Range(0f, 1f)] public float jump = 0.16f;
        [Range(0f, 1f)] public float land = 0.55f;
        [Range(0f, 1f)] public float grab = 0.4f;
        [Range(0f, 1f)] public float climb = 0.22f;
        [Range(0f, 1f)] public float freeze = 0.2f;
        [Range(0f, 1f)] public float creak = 0.3f;

        [Header("When")]
        [Tooltip("Landing slower than this (u/s) makes no sound; at the second number it is as loud as it gets.")]
        public float landSoft = 2f;
        public float landHard = 18f;
        [Tooltip("With little grip left his wire creaks this often (s): at the warning, and just before he lets go.")]
        public float creakEvery = 1.1f;
        public float creakEveryAtEnd = 0.35f;
        [Tooltip("Each sound's pitch varies by this much.")]
        [Range(0f, 0.3f)] public float pitchSpread = 0.09f;
    }
}
