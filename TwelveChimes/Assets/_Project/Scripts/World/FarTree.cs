using System.Collections.Generic;
using TwelveChimes.Core;
using TwelveChimes.Watchers;
using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>
    /// The full fir, for looking at it from across the room. Long boughs would hide everything while Momiq climbs, so they
    /// only show when the camera is far from the trunk, and fade out as it comes near. Whoever could see Momiq is never hidden
    /// behind them. Only a picture: nothing here can be touched or blocks anybody's sight.
    /// </summary>
    [DefaultExecutionOrder(400)] // after the camera has moved
    public class FarTree : MonoBehaviour
    {
        [Tooltip("The boughs appear when the camera is this far from the trunk (units), and vanish when it is nearer than the second number.")]
        [SerializeField, Min(0f)] private float appearFrom = 44f;
        [SerializeField, Min(0f)] private float vanishWithin = 35f;
        [Tooltip("How long that takes (s).")]
        [SerializeField, Min(0.01f)] private float fadeTime = 0.7f;
        [Tooltip("A camera that jumps further than this in one picture (units) is a cut: no fading.")]
        [SerializeField, Min(0f)] private float cut = 15f;
        [Tooltip("How far around the head of somebody who watches the boughs stay open (units).")]
        [SerializeField, Min(0f)] private float openAround = 20f;

        private const int MostOnlookers = 4; // as many as the shader knows
        private static readonly int FadeId = Shader.PropertyToID("_FarTree"), OnlookersId = Shader.PropertyToID("_Onlookers");

        private readonly Vector4[] onlookers = new Vector4[MostOnlookers];
        private Renderer[] boughs;
        private Vector3 lastEye;
        private bool wanted, drawn = true;
        private float fade;

        private void Start()
        {
            boughs = GetComponentsInChildren<Renderer>(true);
            Draw(false);
        }

        private void OnDisable() => Shader.SetGlobalFloat(FadeId, 0f);

        private void LateUpdate()
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            Vector3 eye = cam.transform.position, side = eye - transform.position;
            side.y = 0f;
            float away = side.magnitude;
            wanted = wanted ? away > vanishWithin : away > appearFrom;
            bool jumped = (eye - lastEye).sqrMagnitude > cut * cut;
            lastEye = eye;
            // Unscaled: the title and the menus stop the time.
            fade = jumped ? (wanted ? 1f : 0f) : Mathf.MoveTowards(fade, wanted ? 1f : 0f, Time.unscaledDeltaTime / fadeTime);
            Draw(fade > 0f);
            if (!drawn) return;
            Shader.SetGlobalFloat(FadeId, fade);
            int n = 0;
            if (!Cutscene.Playing && !Watcher.EveryoneAtTheTv && !TitleScene.Showing)
                foreach (Watcher watcher in Watcher.All)
                {
                    if (n == MostOnlookers) break;
                    if (!watcher.isActiveAndEnabled) continue;
                    onlookers[n] = watcher.EyePosition;
                    onlookers[n++].w = openAround;
                }
            for (; n < MostOnlookers; n++) onlookers[n] = Vector4.zero;
            Shader.SetGlobalVectorArray(OnlookersId, onlookers);
        }

        // Switched off completely while he climbs, so they cost nothing there.
        private void Draw(bool on)
        {
            if (on == drawn) return;
            drawn = on;
            foreach (Renderer bough in boughs) bough.enabled = on;
        }
    }
}
