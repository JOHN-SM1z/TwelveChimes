using System;
using TwelveChimes.Core;
using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>
    /// A story scene in subtitles, with more than one speaker (the phone call). Text lives here, not
    /// in code, so lines can be rewritten without touching scripts (translations: see Words).
    /// </summary>
    [CreateAssetMenu(fileName = "StoryDialogue", menuName = "Twelve Chimes/Story Dialogue")]
    public class StoryDialogue : ScriptableObject
    {
        [Serializable]
        public class Line
        {
            [Tooltip("Name shown before the line.")]
            public string speaker;
            [Tooltip("Colour of the name.")]
            public Color color = Color.white;
            [TextArea(2, 4)] public string text;
            [Tooltip("Optional recorded voice for this line. Plays at its original pitch.")]
            public AudioClip recording;
            [Tooltip("Pitch of the placeholder sound at the start of the line. Low = Dad, high = a child or an ornament.")]
            [Range(0.4f, 2f)] public float pitch = 1f;
            [Tooltip("Muffled murmur (people, a voice on the phone) or a clear chirp (ornaments).")]
            public bool muffled = true;

            public void PlayVoice(AudioSource source, AudioClip placeholder, float volume)
            {
                source.pitch = recording != null ? 1f : pitch;
                source.PlayOneShot(recording != null ? recording : placeholder, volume);
            }
        }

        [Tooltip("Permanent unique ID for saves. Keep this the same when editing or translating lines.")]
        public string saveId;
        [Tooltip("The lines, in order. One subtitle each.")]
        public Line[] lines;

        [Header("Pacing")]
        [Tooltip("Reading time per character (s). Long lines stay up longer.")]
        [Min(0f)] public float secondsPerCharacter = 0.055f;
        [Tooltip("No line is shown for less than this (s).")]
        [Min(0.5f)] public float minLineTime = 2.2f;
        [Tooltip("Empty pause between lines (s).")]
        [Min(0f)] public float gapBetweenLines = 0.4f;

        public float LineTime(Line line)
        {
            float readTime = Mathf.Max(minLineTime, Words.Get(line.text ?? "").Length * secondsPerCharacter);
            return line.recording != null ? Mathf.Max(readTime, line.recording.length) : readTime;
        }
    }
}
