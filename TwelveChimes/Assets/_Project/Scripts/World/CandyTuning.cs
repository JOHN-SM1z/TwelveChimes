using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>
    /// Numbers for the candy ornaments Momiq can knock down (a distraction for Mosh that
    /// makes every person look at the tree). Distances are at the game's 60x scale.
    /// Create: right-click in Settings > Create > Twelve Chimes > Candy Tuning.
    /// </summary>
    [CreateAssetMenu(fileName = "CandyTuning", menuName = "Twelve Chimes/Candy Tuning")]
    public class CandyTuning : ScriptableObject
    {
        [Header("Knocking it down")]
        [Tooltip("Momiq knocks a candy down with Grab while standing within this distance of it (units, his middle to the candy's middle).")]
        [Min(0f)] public float knockReach = 3f;
        [Tooltip("While Momiq is in reach, the candy swells and shrinks a little (0.15 = 15%) so you know Grab will knock it.")]
        [Range(0f, 0.5f)] public float pulseAmount = 0.15f;
        [Tooltip("Swells per second while in reach.")]
        [Min(0f)] public float pulseRate = 3f;

        [Header("Falling")]
        [Tooltip("Sideways push of the knock, away from the trunk (units/s).")]
        [Min(0f)] public float knockSpeed = 3f;
        [Tooltip("Small upward pop of the knock (units/s).")]
        [Min(0f)] public float knockHop = 2f;
        [Tooltip("How fast it falls (units/s²). 120 = about 1 s from the glass belt to the floor.")]
        [Min(1f)] public float fallGravity = 120f;
        [Tooltip("How fast it tumbles while falling (degrees/s).")]
        [Min(0f)] public float spinSpeed = 540f;
        [Tooltip("What it lands on (Obstacle: the floor and furniture). It falls through branches.")]
        public LayerMask landingLayers = 1 << 11;

        [Header("The crash")]
        [Tooltip("Volume of the crash when it hits the floor. Every person hears it and looks at the tree.")]
        [Range(0f, 1f)] public float crashVolume = 1f;
    }
}
