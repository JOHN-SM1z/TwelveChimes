using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>Numbers of the room's own sounds and of the music box. Settings/RoomSoundTuning.asset.</summary>
    [CreateAssetMenu(menuName = "Twelve Chimes/Room Sound Tuning")]
    public class RoomSoundTuning : ScriptableObject
    {
        [Header("Room")]
        [Tooltip("The quiet hum of the flat: heating, a fridge behind the door.")]
        [Range(0f, 1f)] public float humVolume = 0.1f;
        [Tooltip("Wind and snow behind the window. Heard from there, so it is louder near the window.")]
        [Range(0f, 1f)] public float windVolume = 0.4f;
        [Tooltip("Full volume up to this far from the window, silent at the second number (units).")]
        public float windNear = 50f, windFar = 330f;
        [Tooltip("A gust every this many seconds (from, to).")]
        public Vector2 gustEvery = new Vector2(9f, 22f);
        [Tooltip("The tree creaks every this many seconds (from, to). Kept rare: Grandma's needles must stay the sound to listen for.")]
        public Vector2 creakEvery = new Vector2(14f, 34f);
        [Range(0f, 1f)] public float creakVolume = 0.16f;

        [Header("Music box")]
        [Tooltip("How loud the tune is. Keep it below Grandma's needles.")]
        [Range(0f, 1f)] public float musicVolume = 0.15f;
        [Tooltip("What is left of the tune while Momiq is frozen, and while Grandma is about to look or looks.")]
        [Range(0f, 1f)] public float hushedMusic = 0.25f;
        [Tooltip("How fast it gets quiet and loud again (4 = in a quarter of a second). Her warning lasts only 0.6 s.")]
        public float hushSpeed = 6f;
        [Tooltip("Beats per minute.")]
        public float tempo = 84f;
        [Tooltip("Silence between two rounds of the tune (seconds).")]
        public float restBetween = 14f;
        [Tooltip("The hours at which something joins in (stage numbers: 0 = 7 PM, 1 = 8 PM, 2 = 9 PM, 3 = 10 PM): a low string, soft chords, bells.")]
        public int lowFrom = 1, chordsFrom = 2, bellsFrom = 3;
        [Tooltip("From this hour on the dance and the chimes are the music (4 = 11 PM).")]
        public int silentFrom = 4;
    }
}
