using TwelveChimes.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TwelveChimes.Player
{
    /// <summary>
    /// Reads the MomiqControls actions once per frame and exposes them as simple values.
    /// Keeping input in one place means the controller never knows about keys or sticks,
    /// so rebinding and gamepad support never touch movement code.
    /// </summary>
    [DefaultExecutionOrder(-100)] // read input before MomiqController.Update uses it
    public class MomiqInput : MonoBehaviour
    {
        private const string MapName = "Player";

        [Tooltip("Drag Settings/MomiqControls here.")]
        [SerializeField] private InputActionAsset controls;
        [Tooltip("Hide and lock the mouse while playing. A menu frees it, clicking the game locks it again.")]
        [SerializeField] private bool lockCursor = true;

        private InputAction move, look, run, jump, grab, freeze, mirror, pause;

        public Vector2 Move { get; private set; }
        public Vector2 Look { get; private set; }
        public bool RunHeld { get; private set; }
        public bool JumpPressed { get; private set; }
        public bool GrabPressed { get; private set; }
        public bool GrabHeld { get; private set; }
        public bool FreezeHeld { get; private set; }
        /// <summary>Held to look into a nearby glass bauble (mirror view).</summary>
        public bool MirrorHeld { get; private set; }
        public bool PausePressed { get; private set; }
        /// <summary>A story scene is on: everything reads as "not pressed" except Pause and Skip.</summary>
        public bool Blocked { get; set; }
        /// <summary>Jump, also while Blocked or in a menu: story scenes and memories go on with it.</summary>
        public bool SkipPressed { get; private set; }

        /// <summary>A menu is open: Momiq doesn't move, and the mouse is free.</summary>
        public bool MenuOpen
        {
            get => menuOpen;
            set
            {
                if (menuOpen && !value) menuClosedFrame = Time.frameCount;
                menuOpen = value;
                SetCursorLocked(!value && lockCursor);
            }
        }
        /// <summary>Also true in the frame it closes: the press that chose "Resume" must not make Momiq jump.</summary>
        public bool InMenu => menuOpen || menuClosedFrame == Time.frameCount;

        /// <summary>Which keys are set, and changing them.</summary>
        public KeyBindings Keys { get; private set; }

        private bool menuOpen;
        private int menuClosedFrame = -1;
        private bool freezeOn; // for "press once" instead of "hold"

        private void Awake()
        {
            if (controls == null)
            {
                Debug.LogError("MomiqInput: the Controls field is empty. Drag Settings/MomiqControls into it.", this);
                enabled = false;
                return;
            }

            InputActionMap map = controls.FindActionMap(MapName, throwIfNotFound: true);
            move = map.FindAction("Move", true);
            look = map.FindAction("Look", true);
            run = map.FindAction("Run", true);
            jump = map.FindAction("Jump", true);
            grab = map.FindAction("Grab", true);
            freeze = map.FindAction("Freeze", true);
            mirror = map.FindAction("Mirror", true);
            pause = map.FindAction("Pause", true);
            Keys = new KeyBindings(map);
        }

        private void OnEnable()
        {
            controls?.FindActionMap(MapName)?.Enable();
            SetCursorLocked(lockCursor);
            GameEvents.OnRespawned += LetGoOfFreeze;
        }

        private void OnDisable()
        {
            controls?.FindActionMap(MapName)?.Disable();
            SetCursorLocked(false);
            GameEvents.OnRespawned -= LetGoOfFreeze;
        }

        private void LetGoOfFreeze() => freezeOn = false;

        private void Update()
        {
            Move = Vector2.ClampMagnitude(move.ReadValue<Vector2>(), 1f);
            Look = look.ReadValue<Vector2>();
            RunHeld = run.IsPressed();
            JumpPressed = jump.WasPressedThisFrame();
            GrabPressed = grab.WasPressedThisFrame();
            GrabHeld = grab.IsPressed();
            bool byPress = GameSettings.Current.freezeByPress;
            // Nothing is remembered while "hold" is set: switching to "press" must not freeze him by itself.
            if (!byPress || Blocked) freezeOn = false;
            else if (freeze.WasPressedThisFrame() && !InMenu) freezeOn = !freezeOn;
            FreezeHeld = byPress ? freezeOn : freeze.IsPressed();
            MirrorHeld = mirror.IsPressed();
            PausePressed = pause.WasPressedThisFrame();
            SkipPressed = JumpPressed;
            if (Blocked || InMenu)
            {
                Move = Look = Vector2.zero;
                RunHeld = JumpPressed = GrabPressed = GrabHeld = FreezeHeld = MirrorHeld = false;
            }

            if (!lockCursor || menuOpen) return;
            if (Cursor.lockState != CursorLockMode.Locked && Mouse.current != null
                     && Mouse.current.leftButton.wasPressedThisFrame) SetCursorLocked(true);
        }

        private static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
