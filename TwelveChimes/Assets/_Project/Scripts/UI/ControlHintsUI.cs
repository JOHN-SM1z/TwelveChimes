using System.Collections.Generic;
using TwelveChimes.Core;
using TwelveChimes.Player;
using TwelveChimes.Watchers;
using TwelveChimes.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TwelveChimes.UI
{
    /// <summary>
    /// One line at the bottom that says which key does what, only while the player needs it and until he has done it
    /// once: the first jump, the first freeze, hanging, and the two places where the way on is not the next branch.
    /// Names the keys that are really set, for the keyboard or the gamepad, whichever was used last.
    /// </summary>
    public class ControlHintsUI : MonoBehaviour
    {
        [SerializeField] private MomiqController momiq;
        [SerializeField] private MomiqInput input;
        [SerializeField] private GrandmaBehaviour grandma;
        [Tooltip("The line, and the dark strip behind it.")]
        [SerializeField] private Text text;
        [SerializeField] private CanvasGroup group;

        [Header("Where the way on is not the next branch")]
        [Tooltip("Knows whether he stands where the branches stop. Empty = the branches never stop.")]
        [SerializeField] private BranchesEndHint branchesEnd;
        [Tooltip("The branch below the gap that only a swing on the glass bauble crosses.")]
        [SerializeField] private Transform swingFrom;

        [Header("Texts. {0} walk, {1} look, {2} Jump, {3} Freeze, {4} Grab, {5} climb up, {6} along, {7} run, {8} what Grandma's hands have just stopped doing")]
        [TextArea] [SerializeField] private string jumpText = "{0} walk    {1} look around    {2} jump\nGo to the red gift and jump at it: Momiq catches the edge and climbs up.";
        [TextArea] [SerializeField] private string freezeText = "{8}\nHold {3} to freeze. Nobody notices an ornament that keeps still.";
        [Tooltip("The same, when the settings say that Freeze is pressed once instead of held.")]
        [TextArea] [SerializeField] private string freezePressText = "{8}\nPress {3} to freeze, and again to move on. Nobody notices an ornament that keeps still.";
        [TextArea] [SerializeField] private string hangText = "{5} climb up    {6} move along    {4} let go\nHanging tires his hands: watch the ring.";
        [TextArea] [SerializeField] private string branchesEndText = "No more branches here. Walk out along this branch onto the silver tinsel:\nit leads across the room.";
        [TextArea] [SerializeField] private string swingText = "Too high for a jump. From the middle of this branch, jump to the gold cap of the glass bauble.\nSwing with {0} toward the next branch and press {2}: Momiq leaps at the right moment.";

        [Header("When")]
        [Tooltip("Hanging this long (s) without doing anything shows the hanging keys.")]
        [SerializeField] private float hangAfter = 1f;
        [Tooltip("After this many climbs from a rest on a branch he knows how it goes.")]
        [SerializeField] private int hangLessons = 3;
        [Tooltip("Kept still this long (s) while Grandma looked: he knows how to freeze.")]
        [SerializeField] private float freezeLearned = 1f;
        [Tooltip("From above this checkpoint (order) on he has climbed before, also when he skipped ahead: no more talk of the first gift. Checkpoint 1 is on top of the biggest gift.")]
        [SerializeField] private int climbedFromOrder = 0;
        [Tooltip("Whoever continues above this checkpoint (order) has met Grandma's look before. At checkpoint 1 he may not have.")]
        [SerializeField] private int frozeFromOrder = 1;
        [SerializeField] private string knittingStopped = "The clicking stopped: Grandma looks up!", clappingStopped = "The clapping stopped: Grandma looks up!";
        [Tooltip("Standing this long (s) below the swing gap shows how to cross it.")]
        [SerializeField] private float swingAfter = 1.5f;
        [SerializeField] private float fadeTime = 0.25f;

        private bool climbed, froze, onBauble, swung, crossed, gamepad, clapping;
        private int hangsLearned;
        private float hangTime, frozenWhileLooking, belowSwing;
        private string shown;

        private void Awake()
        {
            if (momiq != null && input != null && grandma != null && text != null && group != null) { group.alpha = 0f; return; }
            Debug.LogError("ControlHintsUI: fill in Momiq, Input, Grandma, Text and Group.", this);
            enabled = false;
        }

        private void OnEnable() { if (momiq != null) momiq.StateChanged += HandleState; }
        private void OnDisable() { if (momiq != null) momiq.StateChanged -= HandleState; }

        private void Start()
        {
            // Whoever continues further up has done all this before.
            int order = SaveSystem.Instance != null && SaveSystem.Instance.Loaded != null ? SaveSystem.Instance.Loaded.checkpointOrder : -1;
            climbed = order > climbedFromOrder;
            froze = order > frozeFromOrder;
        }

        private void HandleState(MomiqState state)
        {
            if (state != MomiqState.Climbing) return;
            climbed = true;
            if (hangTime >= hangAfter) hangsLearned++;
        }

        private void Update()
        {
            WhichDevice();
            if (MenuUI.IsOpen) shown = null; // the keys or the language may be others afterwards
            Watch(Time.deltaTime);
            string next = Cutscene.Playing || MenuUI.IsOpen || MemoryCardUI.IsOpen ? null : Needed();
            if (next != null && next != shown) { shown = next; text.text = Fill(next); }
            group.alpha = Mathf.MoveTowards(group.alpha, next != null ? 1f : 0f, Time.unscaledDeltaTime / Mathf.Max(fadeTime, 0.01f));
        }

        private void Watch(float dt)
        {
            hangTime = momiq.State == MomiqState.Hanging ? hangTime + dt : momiq.State == MomiqState.Climbing ? hangTime : 0f;
            Checkpoint reached = CheckpointManager.Instance != null ? CheckpointManager.Instance.Current : null;
            climbed |= reached != null && reached.Order > climbedFromOrder;
            if (grandma.Phase == GrandmaPhase.Clapping || grandma.Phase == GrandmaPhase.Knitting) SetClapping(grandma.Phase == GrandmaPhase.Clapping);
            if (grandma.Phase == GrandmaPhase.Looking && momiq.IsFrozen) frozenWhileLooking += dt;
            if (frozenWhileLooking >= freezeLearned) froze = true;
            onBauble = momiq.CurrentHold != null && momiq.CurrentHold.Swing != null;
            swung |= onBauble;
            if (momiq.State != MomiqState.Grounded || momiq.GroundCollider == null) return;
            bool below = swingFrom != null && momiq.GroundCollider.transform.IsChildOf(swingFrom);
            if (swung && !below) crossed = true;
            belowSwing = below ? belowSwing + dt : 0f;
        }

        // The most urgent one first.
        private string Needed()
        {
            bool sheLooks = grandma.Phase == GrandmaPhase.GlanceWarning || grandma.Phase == GrandmaPhase.Looking;
            if (!froze && sheLooks && !Watcher.Blind && !Watcher.EveryoneAtTheTv) return GameSettings.Current.freezeByPress ? freezePressText : freezeText;
            if (hangTime >= hangAfter && hangsLearned < hangLessons && !onBauble) return hangText;
            if (!climbed) return jumpText;
            if (branchesEnd != null && branchesEnd.Waiting) return branchesEndText;
            return !crossed && (onBauble || belowSwing >= swingAfter) ? swingText : null;
        }

        // Whichever was really used last. Some gamepads report all the time, also when nobody touches them.
        private void WhichDevice()
        {
            Gamepad pad = Gamepad.current;
            if (pad == null) { SetDevice(false); return; }
            if (Used(pad)) SetDevice(true);
            else if ((Keyboard.current != null && Keyboard.current.anyKey.isPressed) || (Mouse.current != null && (Mouse.current.delta.ReadValue().sqrMagnitude > MouseMoved || Mouse.current.leftButton.isPressed || Mouse.current.rightButton.isPressed))) SetDevice(false);
        }

        private const float MouseMoved = 4f, StickMoved = 0.1f; // squared: pixels in one picture, and share of the way

        private static bool Used(Gamepad pad) =>
            pad.leftStick.ReadValue().sqrMagnitude > StickMoved || pad.rightStick.ReadValue().sqrMagnitude > StickMoved || pad.dpad.ReadValue().sqrMagnitude > StickMoved
            || pad.buttonSouth.isPressed || pad.buttonEast.isPressed || pad.buttonWest.isPressed || pad.buttonNorth.isPressed || pad.leftShoulder.isPressed || pad.rightShoulder.isPressed
            || pad.leftTrigger.isPressed || pad.rightTrigger.isPressed || pad.leftStickButton.isPressed || pad.rightStickButton.isPressed || pad.startButton.isPressed || pad.selectButton.isPressed;

        private void SetClapping(bool now)
        {
            if (now == clapping) return;
            clapping = now;
            shown = null;
        }

        private void SetDevice(bool pad)
        {
            if (pad == gamepad) return;
            gamepad = pad;
            shown = null; // written again with the other names
        }

        private string Fill(string line)
        {
            KeyBindings keys = input.Keys;
            string up = gamepad ? Words.Get("Stick up") : keys.Part("Move", "up");
            string along = gamepad ? Words.Get("Stick left / right") : $"{keys.Part("Move", "left")} / {keys.Part("Move", "right")}";
            string walk = gamepad ? Words.Get("Left stick") : $"{keys.Part("Move", "up")} {keys.Part("Move", "left")} {keys.Part("Move", "down")} {keys.Part("Move", "right")}";
            var names = new List<object> { walk, Words.Get(gamepad ? "Right stick" : "Mouse"), keys.Hint("Jump", gamepad), keys.Hint("Freeze", gamepad), keys.Hint("Grab", gamepad), up, along, keys.Hint("Run", gamepad) };
            for (int i = 0; i < names.Count; i++) names[i] = $"<b><color=#FFD98A>{names[i]}</color></b>";
            names.Add(Words.Get(clapping ? clappingStopped : knittingStopped));
            return Words.Format(line, names.ToArray());
        }
    }
}
