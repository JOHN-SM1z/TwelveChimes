using TwelveChimes.Core;
using TwelveChimes.Player;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TwelveChimes.World
{
    /// <summary>
    /// Keeps Momiq sharp and lets the room behind him go soft, as a camera does that looks at something 3 cm tall: the
    /// people become blurred giants. In the story scenes and behind the title everything is sharp. Who is watching stays readable: the eye
    /// icons are drawn over the picture. It also tells the tree where he is, so needles and
    /// branches between him and the camera dissolve. The player's own choices for blur, grain and brightness are used here, too.
    /// </summary>
    public class LensFocus : MonoBehaviour
    {
        [Tooltip("The volume with the Depth Of Field effect (Look).")]
        [SerializeField] private Volume look;
        [SerializeField] private Transform momiq;
        [Tooltip("The blur begins this far behind Momiq (units) and is full at the second number.")]
        [SerializeField, Min(0f)] private float softFrom = 22f;
        [SerializeField, Min(1f)] private float softFull = 170f;

        [Tooltip("Needles and ornaments between the camera and Momiq dissolve this far around him (units).")]
        [SerializeField, Min(0f)] private float seeThrough = 2.1f;

        private static readonly int SeeThroughId = Shader.PropertyToID("_SeeThrough"), FeetId = Shader.PropertyToID("_MomiqFeet");
        private DepthOfField focus;
        private FilmGrain grain;
        private ColorAdjustments colors;
        private float normalLight;

        private void Start()
        {
            // The volume's own copy (profile, not sharedProfile): playing must not change the asset.
            if (look == null || momiq == null || !look.profile.TryGet(out focus) || !look.profile.TryGet(out grain) || !look.profile.TryGet(out colors))
            {
                Debug.LogError("LensFocus: fill in Look (with Depth Of Field, Film Grain and Color Adjustments) and Momiq.", this);
                enabled = false;
                return;
            }
            normalLight = colors.postExposure.value;
            colors.postExposure.overrideState = true;
            PictureSettings.OnChanged += TakeChoices;
            TakeChoices();
        }

        private void OnDestroy() => PictureSettings.OnChanged -= TakeChoices;

        private void TakeChoices()
        {
            grain.active = PictureSettings.Current.grain;
            colors.postExposure.value = normalLight + PictureSettings.Current.brightness;
        }

        private void OnDisable() => Shader.SetGlobalVector(SeeThroughId, Vector4.zero);

        private void LateUpdate()
        {
            bool scene = Cutscene.Playing || TitleScene.Showing;
            Vector4 middle = momiq.position + Vector3.up * 0.9f;
            middle.w = scene ? 0f : seeThrough;
            Shader.SetGlobalVector(SeeThroughId, middle);
            Shader.SetGlobalFloat(FeetId, momiq.position.y);
            focus.active = !scene && PictureSettings.Current.blur;
            if (!focus.active) return;
            float distance = Vector3.Distance(transform.position, momiq.position);
            focus.gaussianStart.value = distance + softFrom;
            focus.gaussianEnd.value = distance + softFull;
        }
    }
}
