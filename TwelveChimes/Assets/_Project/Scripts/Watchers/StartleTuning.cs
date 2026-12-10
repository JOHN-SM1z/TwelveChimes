using UnityEngine;

namespace TwelveChimes.Watchers
{
    /// <summary>
    /// How the people react to a loud noise at the tree (a candy ornament crashing down):
    /// everyone stops and stares at the tree for a moment, whatever they were doing.
    /// Create: right-click in Settings > Create > Twelve Chimes > Startle Tuning.
    /// </summary>
    [CreateAssetMenu(fileName = "StartleTuning", menuName = "Twelve Chimes/Startle Tuning")]
    public class StartleTuning : ScriptableObject
    {
        [Tooltip("People within this distance of the noise hear it (units). 1000 = the whole flat.")]
        [Min(0f)] public float hearingRange = 1000f;
        [Tooltip("Seconds from the crash to their eyes being on the tree. Momiq's time to freeze.")]
        [Min(0f)] public float reactionDelay = 0.35f;
        [Tooltip("How long they stare at the tree (s).")]
        [Min(0f)] public float lookTime = 2.5f;
        [Tooltip("How fast their heads snap round (higher = faster).")]
        [Min(0f)] public float lookTurnSharpness = 14f;
        [Tooltip("Seconds to go back to what they were doing.")]
        [Min(0f)] public float returnTime = 0.6f;
    }
}
