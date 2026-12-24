using TwelveChimes.Core;
using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>
    /// What one talking ornament says, and how fast. Text lives here, not in code, so lines can be
    /// rewritten without touching scripts (translations: see Words).
    /// </summary>
    [CreateAssetMenu(fileName = "Dialogue", menuName = "Twelve Chimes/Ornament Dialogue")]
    public class OrnamentDialogue : ScriptableObject
    {
        [Tooltip("Permanent unique ID for saves. Keep this the same when editing or translating dialogue.")]
        public string saveId;
        [Tooltip("Name shown before each line.")]
        public string speaker = "Ornament";
        [Tooltip("Colour of the name in the subtitle.")]
        public Color speakerColor = new Color(0.75f, 0.85f, 1f);
        [Tooltip("The lines, in order. One subtitle each.")]
        [TextArea(2, 4)] public string[] lines;

        [Header("Pacing")]
        [Tooltip("Seconds before the first line, after Momiq enters the zone.")]
        [Min(0f)] public float startDelay = 1.5f;
        [Tooltip("Reading time per character (s). Long lines stay up longer.")]
        [Min(0f)] public float secondsPerCharacter = 0.055f;
        [Tooltip("No line is shown for less than this (s).")]
        [Min(0.5f)] public float minLineTime = 2.5f;
        [Tooltip("Empty pause between lines (s).")]
        [Min(0f)] public float gapBetweenLines = 0.35f;

        [Header("Blip (instead of a voice)")]
        [Tooltip("Played at the start of each line. Empty = a generated placeholder chirp.")]
        public AudioClip blip;
        [Tooltip("Pitch of the blip. Give each ornament its own.")]
        [Range(0.5f, 2f)] public float blipPitch = 1.2f;
        [Tooltip("Random pitch change per line, so repeated blips sound less robotic.")]
        [Range(0f, 0.3f)] public float blipPitchJitter = 0.08f;
        [Range(0f, 1f)] public float blipVolume = 0.6f;

        public float LineTime(string line) => Mathf.Max(minLineTime, Words.Get(line).Length * secondsPerCharacter);
    }
}
