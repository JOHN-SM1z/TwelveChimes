using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>How the family's faces move: talking, blinking, smiling. Pictures only. Settings/FaceTuning.asset.</summary>
    [CreateAssetMenu(menuName = "Twelve Chimes/Face Tuning")]
    public class FaceTuning : ScriptableObject
    {
        [Header("Talking")]
        [Tooltip("How many times a second the mouth opens while somebody talks.")]
        public float syllables = 4.5f;
        [Tooltip("How far it opens (0 = closed, 1 = wide open): the smallest and the largest.")]
        public Vector2 opens = new Vector2(0.18f, 0.75f);
        [Tooltip("How fast the mouth gets there (per second). It closes just as fast: a mouth that stops is a warning for the eye.")]
        public float mouthSpeed = 9f;
        [Tooltip("The mouth while somebody shouts 'Hey!'.")]
        [Range(0f, 1f)] public float shouting = 1f;
        [Tooltip("The mouth while a crash has them staring.")]
        [Range(0f, 1f)] public float surprised = 0.35f;

        [Header("Eyes")]
        [Tooltip("Seconds between two blinks (from, to).")]
        public Vector2 blinkEvery = new Vector2(2.2f, 6f);
        [Tooltip("How long a blink takes (s).")]
        public float blinkTime = 0.17f;
        [Tooltip("The lids of somebody who looks down (0 = open, 1 = shut), from this many degrees on, fully at the second number.")]
        [Range(0f, 1f)] public float lookingDown = 0.5f;
        public Vector2 downAngles = new Vector2(8f, 28f);

        [Header("Mood (0 = none, 1 = as much as the face can)")]
        [Tooltip("How fast a mood comes and goes (per second).")]
        public float moodSpeed = 2.2f;
        [Range(0f, 1f)] public float dancing = 0.85f;
        [Range(0f, 1f)] public float clapping = 0.6f;
        [Range(0f, 1f)] public float chatting = 0.45f;
        [Range(0f, 1f)] public float giggling = 1f;
        [Range(0f, 1f)] public float playing = 0.6f;
        [Tooltip("Mom, reading the message on her phone.")]
        [Range(0f, 1f)] public float goodNews = 0.95f;
        [Tooltip("Mom on the phone when the flight is cancelled, and Laylo running off.")]
        [Range(0f, 1f)] public float badNews = 0.9f;
        [Tooltip("Laylo under the tree at 7 PM, wishing for her father.")]
        [Range(0f, 1f)] public float wishing = 0.45f;
        [Tooltip("Everybody from midnight on.")]
        [Range(0f, 1f)] public float newYear = 0.85f;
    }
}
