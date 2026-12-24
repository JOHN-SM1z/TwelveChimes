using TwelveChimes.Player;
using Unity.Cinemachine;
using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>
    /// The picture behind the title: the dark room, every light on the tree lit, and Momiq in front of it, looking up at
    /// the star. While the title is open the game stands still, so everything here runs on the real clock. Hide puts the
    /// room back as it was. Only a picture: the real Momiq waits where the evening goes on.
    /// </summary>
    [DefaultExecutionOrder(500)] // after the lens, the star and everybody else who sets a light
    public class TitleScene : MonoBehaviour
    {
        [Header("The camera")]
        [Tooltip("The Cinemachine Brain on the Main Camera. Off while the title shows.")]
        [SerializeField] private CinemachineBrain cameraBrain;
        [Tooltip("The camera stands here and looks along its blue arrow.")]
        [SerializeField] private Transform shot;
        [Tooltip("How much of the room it sees from top to bottom (degrees).")]
        [Range(20f, 90f)] [SerializeField] private float lens = 56f;
        [Tooltip("It sways this far to the side and up (units), once in this many seconds.")]
        [SerializeField] private Vector2 sway = new Vector2(0.35f, 0.12f);
        [SerializeField, Min(1f)] private float swayTime = 34f;

        [Header("The lights on the tree")]
        [Tooltip("All the bulbs and lights that only burn for the title.")]
        [SerializeField] private GameObject lights;
        [Tooltip("The strings of bulbs. They grow brighter and darker in turns.")]
        [SerializeField] private Renderer[] strings;
        [SerializeField] private Color[] colors;
        [SerializeField, Min(0f)] private float brightness = 11f;
        [Tooltip("How much darker a string gets, and how long that takes and back (s). Slow: never a flash.")]
        [Range(0f, 1f)] [SerializeField] private float dimming = 0.55f;
        [SerializeField, Min(2f)] private float dimmingTime = 7f;
        [SerializeField] private StarGlow star;
        [Range(0f, 1f)] [SerializeField] private float starBrightness = 1f;

        [Header("Momiq")]
        [Tooltip("His model and his moves, the same as on the MomiqAnimator. Empty = nobody stands there.")]
        [SerializeField] private GameObject modelPrefab;
        [SerializeField] private RuntimeAnimatorController moves;
        [Tooltip("Where he stands, and which way he faces.")]
        [SerializeField] private Transform momiqSpot;
        [SerializeField, Min(0.01f)] private float modelScale = 1f;
        [Tooltip("How far he leans his head back to see the star (degrees).")]
        [SerializeField] private float lookUp = 26f;

        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor"), ClockId = Shader.PropertyToID("_TitleTime");

        /// <summary>The title is on the screen.</summary>
        public static bool Showing { get; private set; }

        private MaterialPropertyBlock block;
        private Transform eye, head, neck;
        private GameObject model;
        private Vector3 lookAt;
        private float lensBefore, clock;

        private void Awake()
        {
            Showing = false;
            Shader.SetGlobalFloat(ClockId, 0f);
            if (cameraBrain != null && shot != null && lights != null && star != null && momiqSpot != null && strings.Length > 0 && strings.Length == colors.Length)
            {
                lights.SetActive(false);
                block = new MaterialPropertyBlock();
                return;
            }
            Debug.LogError("TitleScene: fill in every field, with one colour for each string.", this);
            enabled = false;
        }

        public void Show()
        {
            if (!enabled || Showing) return;
            Showing = true;
            clock = 0f;
            cameraBrain.enabled = false;
            Camera cam = cameraBrain.GetComponent<Camera>();
            lensBefore = cam.fieldOfView;
            cam.fieldOfView = lens;
            eye = cam.transform;
            lookAt = shot.position + shot.forward * 150f;
            lights.SetActive(true);
            star.Shine(starBrightness);
            if (RoomLight.Instance != null) RoomLight.Instance.SetTitle(true);
            if (modelPrefab != null && moves != null) PutMomiq();
            LateUpdate();
        }

        public void Hide()
        {
            if (!Showing) return;
            Showing = false;
            Shader.SetGlobalFloat(ClockId, 0f);
            if (!gameObject.scene.isLoaded) return; // the game is being closed: there is no room left to put back
            if (lights != null) lights.SetActive(false);
            if (star != null) star.Shine(-1f);
            if (RoomLight.Instance != null) RoomLight.Instance.SetTitle(false);
            if (model != null) Destroy(model);
            if (cameraBrain == null) return;
            cameraBrain.GetComponent<Camera>().fieldOfView = lensBefore;
            cameraBrain.enabled = true;
        }

        private void OnDisable() => Hide();

        private void PutMomiq()
        {
            model = Instantiate(modelPrefab, momiqSpot, false);
            model.transform.localScale *= modelScale;
            foreach (Transform t in model.GetComponentsInChildren<Transform>()) t.gameObject.layer = momiqSpot.gameObject.layer;
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>()) r.renderingLayerMask |= RoomLight.OnlyMomiq;
            var animator = model.GetComponent<Animator>();
            animator.runtimeAnimatorController = moves;
            animator.applyRootMotion = false;
            animator.updateMode = AnimatorUpdateMode.UnscaledTime; // he breathes although the game stands still
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            head = animator.GetBoneTransform(HumanBodyBones.Head);
            neck = animator.GetBoneTransform(HumanBodyBones.Neck);
        }

        private void LateUpdate()
        {
            if (!Showing) return;
            clock += Time.unscaledDeltaTime;
            Shader.SetGlobalFloat(ClockId, clock); // the snow outside goes on falling

            float turn = clock / swayTime * 2f * Mathf.PI;
            eye.position = shot.position + shot.right * (Mathf.Sin(turn) * sway.x) + Vector3.up * ((1f - Mathf.Cos(turn * 0.7f)) * sway.y);
            eye.rotation = Quaternion.LookRotation(lookAt - eye.position);

            for (int i = 0; i < strings.Length; i++)
            {
                float wave = 0.5f + 0.5f * Mathf.Cos((clock / dimmingTime + i / (float)strings.Length) * 2f * Mathf.PI);
                block.SetColor(EmissionId, colors[i] * (brightness * Mathf.Lerp(1f - dimming, 1f, wave)));
                strings[i].SetPropertyBlock(block);
            }

            if (head == null) return;
            // Half in the neck, half in the head, or his beard goes through his chest.
            Quaternion back = Quaternion.AngleAxis(-lookUp * 0.5f, momiqSpot.right);
            if (neck != null) neck.rotation = back * neck.rotation;
            head.rotation = (neck != null ? back : back * back) * head.rotation;
        }
    }
}
