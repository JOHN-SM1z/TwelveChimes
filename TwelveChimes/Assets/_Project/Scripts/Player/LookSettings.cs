using TwelveChimes.Core;
using TwelveChimes.UI;
using Unity.Cinemachine;
using UnityEngine;

namespace TwelveChimes.Player
{
    /// <summary>
    /// Goes on the camera that follows Momiq. Applies the look settings, and holds the camera still while a menu is
    /// open or a story scene plays, so it still looks the same way afterwards.
    /// </summary>
    [RequireComponent(typeof(CinemachineInputAxisController))]
    public class LookSettings : MonoBehaviour
    {
        [Tooltip("The controller's axis that looks up and down, by its name in the Inspector.")]
        [SerializeField] private string upDownAxis = "Look Orbit Y";

        private CinemachineInputAxisController look;
        private float[] normalGains;

        private void Start()
        {
            look = GetComponent<CinemachineInputAxisController>();
            normalGains = new float[look.Controllers.Count];
            for (int i = 0; i < normalGains.Length; i++) normalGains[i] = look.Controllers[i].Input.Gain;
            Apply();
            GameSettings.OnChanged += Apply;
        }

        private void OnDestroy() => GameSettings.OnChanged -= Apply;

        private void Update()
        {
            bool free = !MenuUI.IsOpen && !Cutscene.Playing;
            if (look.enabled != free) look.enabled = free;
        }

        private void Apply()
        {
            GameSettings.Data s = GameSettings.Current;
            for (int i = 0; i < normalGains.Length; i++)
            {
                bool reversed = s.lookUpDownReversed && look.Controllers[i].Name == upDownAxis;
                look.Controllers[i].Input.Gain = normalGains[i] * s.lookSpeed * (reversed ? -1f : 1f);
            }
        }
    }
}
