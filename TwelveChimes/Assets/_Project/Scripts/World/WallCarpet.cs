using TwelveChimes.Core;
using TwelveChimes.Player;
using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>
    /// Grandma's wall carpet (Phase 8). Red and white like Qorbobo himself: while Momiq is right in front of it, everyone
    /// notices him more slowly (the Watchers ask Exposure). It never hides him completely, and frozen he is as safe as anywhere.
    /// The woven rows he climbs are separate objects; this one is only the cloth behind them.
    /// </summary>
    public class WallCarpet : MonoBehaviour
    {
        [Tooltip("Drag Settings/DetourTuning here (the Wall carpet numbers).")]
        [SerializeField] private DetourTuning tuning;
        [Tooltip("The cloth. Its outline is where the camouflage works.")]
        [SerializeField] private Renderer cloth;
        [Tooltip("Momiq. Empty = found automatically.")]
        [SerializeField] private MomiqController momiq;

        private static WallCarpet current;
        private bool told;

        /// <summary>Momiq is in front of the carpet now.</summary>
        public static bool HidesMomiq => current != null && current.InFront;
        /// <summary>Suspicion is multiplied by this: 1 anywhere else.</summary>
        public static float Exposure => HidesMomiq ? current.tuning.carpetSuspicion : 1f;

        private void Awake()
        {
            if (tuning != null && cloth != null) return;
            Debug.LogError("WallCarpet: fill in Tuning and Cloth.", this);
            enabled = false;
        }

        private void Start()
        {
            if (momiq == null) momiq = FindAnyObjectByType<MomiqController>();
        }

        private void OnEnable() => current = this;
        private void OnDisable() { if (current == this) current = null; }

        private void Update()
        {
            // Not in mid-air: a missed first jump would show it on the way down, and he would read it back on the tree.
            if (told || !InFront || momiq.State == MomiqState.Airborne) return;
            told = true; // once per evening is enough
            GameEvents.RaiseCamouflaged(this);
        }

        private bool InFront
        {
            get
            {
                if (momiq == null) return false;
                Bounds b = cloth.bounds;
                Vector3 p = momiq.transform.position;
                return p.x - b.max.x <= tuning.carpetReach && p.y >= b.min.y && p.y <= b.max.y && p.z >= b.min.z && p.z <= b.max.z;
            }
        }
    }
}
