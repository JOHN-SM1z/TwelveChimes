using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>
    /// One past New Year in the flat, shown when Momiq touches a memory ornament: a year, a short
    /// title, and the lines (inherited from StoryDialogue, with their pacing and Save Id).
    /// </summary>
    [CreateAssetMenu(fileName = "Memory", menuName = "Twelve Chimes/Memory Story")]
    public class MemoryStory : StoryDialogue
    {
        [Header("The card")]
        [Tooltip("The year, shown big on the card.")]
        public int year = 1968;
        [Tooltip("A few words under the year.")]
        public string title;
        [Tooltip("The photograph with its paper border (Tools > Twelve Chimes > Take the Family Photographs). Any other picture of that shape works, too. Empty = only the year.")]
        public Sprite picture;
        [Tooltip("How wide the picture's paper border is, in its own pixels. The small prints in the album leave it out.")]
        [Min(0f)] public float paper = 30f;
        [Tooltip("Shown in the photo album until it is found. The level builder writes it, because it knows where the ornament hangs.")]
        public string hint;

        [Header("Sound (empty = made from numbers, see MemorySounds)")]
        [Tooltip("Optional recording that goes on quietly under the photograph, round and round.")]
        public AudioClip ambience;
        [Tooltip("Optional recording of the single sound in the story, like the knock at the wall in 1972.")]
        public AudioClip moment;
    }
}
