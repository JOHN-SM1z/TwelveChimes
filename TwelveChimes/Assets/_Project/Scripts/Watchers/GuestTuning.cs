using UnityEngine;

namespace TwelveChimes.Watchers
{
    /// <summary>
    /// The 9 PM guest's feel numbers: the doorbell, the walk to the table, how long she chats,
    /// and the tell (the table chatter goes quiet just before she looks at the tree).
    /// Create: right-click in Settings > Create > Twelve Chimes > Guest Tuning.
    /// </summary>
    [CreateAssetMenu(fileName = "GuestTuning", menuName = "Twelve Chimes/Guest Tuning")]
    public class GuestTuning : ScriptableObject
    {
        [Header("Arriving")]
        [Tooltip("Seconds between the doorbell and her walking in.")]
        public float doorbellToWalk = 2.5f;
        [Tooltip("Doorbell volume.")]
        [Range(0f, 1f)] public float doorbellVolume = 0.8f;
        [Tooltip("Walking speed (units/s). 60 = 1 m/s at the game's 60x scale.")]
        public float walkSpeed = 60f;
        [Tooltip("How far she looks down while walking (degrees).")]
        [Range(0f, 45f)] public float walkHeadDown = 10f;
        [Tooltip("Seconds it takes her to sit down.")]
        public float sitTime = 0.6f;
        [Tooltip("How much lower her eyes are sitting than standing (units). 22 puts seated eyes at ~69 u.")]
        public float sitDrop = 22f;

        [Header("Chatting at the table (busy, not watching)")]
        [Tooltip("Shortest chat between looks (s).")]
        public float chatMin = 4f;
        [Tooltip("Longest chat between looks (s).")]
        public float chatMax = 8f;
        [Tooltip("Chatter volume while she talks.")]
        [Range(0f, 1f)] public float chatterVolume = 0.45f;
        [Tooltip("Seconds for the chatter to fade in or out. Keep it short: the sudden quiet IS the tell.")]
        public float chatterFadeTime = 0.1f;

        [Header("Glance at the tree (danger)")]
        [Tooltip("Time (s) between the chatter going quiet and her eyes reaching the tree. The player's cue to freeze.")]
        public float glanceWarning = 0.6f;
        [Tooltip("How far (0–1) her head turns toward the tree during the warning.")]
        [Range(0f, 0.6f)] public float warningTurn = 0.15f;
        [Tooltip("Shortest look (s).")]
        public float lookMin = 1.5f;
        [Tooltip("Longest look (s).")]
        public float lookMax = 3f;
        [Tooltip("She looks at the tree near Momiq's height, plus or minus this many units.")]
        public float lookHeightJitter = 10f;
        [Tooltip("How snappily she turns to the tree once the warning ends. Higher = faster.")]
        public float lookTurnSharpness = 8f;
        [Tooltip("Time (s) to turn her head back to the table before chatting again.")]
        public float returnTime = 0.5f;
    }
}
