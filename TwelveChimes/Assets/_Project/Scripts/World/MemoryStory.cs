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
        [Tooltip("The painted picture, later. Empty = a plain grey card.")]
        public Sprite picture;
        [Tooltip("Shown in the photo album until it is found. The level builder writes it, because it knows where the ornament hangs.")]
        public string hint;
    }
}
