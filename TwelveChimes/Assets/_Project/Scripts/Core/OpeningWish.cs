using System.Collections;
using TwelveChimes.Watchers;
using TwelveChimes.UI;
using TwelveChimes.World;
using UnityEngine;

namespace TwelveChimes.Core
{
    /// <summary>
    /// 7 PM: Laylo kneels by the tree and whispers her wish to Momiq. Then Mom calls her, she runs off, and the
    /// climb begins. Only on a new evening: once heard, the save remembers it.
    /// </summary>
    // After the SaveSystem's Start, which knows whether this is a new evening.
    [DefaultExecutionOrder(20)]
    public class OpeningWish : Cutscene
    {
        [Header("The wish")]
        [Tooltip("What is said: Settings/Dialogue/LayloWish. The last two lines (Mom calls, Laylo answers) are said while she gets up.")]
        [SerializeField] private StoryDialogue wish;
        [Tooltip("Laylo in this scene. Not the Laylo who runs round the tree later. Leave her switched OFF in the scene.")]
        [SerializeField] private StoryActor laylo;
        [Tooltip("Where she kneels, and where she runs to (out of the room, by way of the first one).")]
        [SerializeField] private Transform kneelSpot;
        [SerializeField] private Transform[] wayOut;
        [SerializeField] private float runSpeed = 110f;
        [Tooltip("The camera stands here.")]
        [SerializeField] private Transform shot;
        [Tooltip("Another place for the camera, line by line. Empty = the one above.")]
        [SerializeField] private Transform[] shotOfLine;
        [Tooltip("The star she talks about: from down here it has to lean toward us, or we would only see its edge.")]
        [SerializeField] private StarGlow star;
        [Tooltip("Light on Laylo's face, only in this scene.")]
        [SerializeField] private GameObject lights;

        [Header("The first card")]
        [SerializeField] private string cardBig = "New Year's Eve";
        [SerializeField] private string cardSmall = "Tashkent, 7:00 PM";
        [SerializeField] private float cardTime = 3f;
        [SerializeField] private float fadeTime = 1f;

        private const int LinesWhileLeaving = 2;

        protected override void Awake()
        {
            base.Awake();
            if (!enabled || wish != null && wish.lines.Length > LinesWhileLeaving && laylo != null && kneelSpot != null && shot != null
                && wayOut != null && wayOut.Length > 0) return;
            Debug.LogError("OpeningWish: fill in every field, and give the wish at least three lines.", this);
            enabled = false;
        }

        private IEnumerator Start()
        {
            var save = SaveSystem.Instance;
            var manager = CheckpointManager.Instance;
            bool newEvening = (save == null || save.Loaded == null && !save.HasHeard(wish.saveId)) && (manager == null || manager.Current == null || manager.Current.Order == 0);
            if (!newEvening) yield break;
            while (MenuUI.IsOpen) yield return null; // the title
            screen.Cover(); // from the very first frame
            yield return Play();
        }

        private void Update()
        {
            // Grandma may look at the tree meanwhile, but the player can't freeze: it doesn't count.
            if (Playing) foreach (Watcher w in Watcher.All) w.HoldOff(0.5f);
        }

        private IEnumerator Play()
        {
            TakeOver();
            screen.Show(() => (Words.Get(cardBig), Words.Get(cardSmall), ""));
            laylo.gameObject.SetActive(true);
            laylo.StandAt(kneelSpot.position, momiq.transform.position);
            // The ornament looks at the child who talks to him.
            Quaternion stood = momiq.transform.rotation;
            momiq.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(laylo.transform.position - momiq.transform.position, Vector3.up));
            if (lights != null) lights.SetActive(true);
            if (star != null) star.FromBelow = true;
            Shot(shot);
            yield return Pause(cardTime);
            yield return screen.Fade(0f, fadeTime);
            screen.Clear();
            GameEvents.RaiseDialogueStarted(this);

            int quiet = wish.lines.Length - LinesWhileLeaving;
            for (int i = 0; i < wish.lines.Length; i++)
            {
                if (i == quiet) StartCoroutine(RunOut());
                Shot(shotOfLine != null && i < shotOfLine.Length && shotOfLine[i] != null ? shotOfLine[i] : shot);
                yield return Say(wish, i, 1);
            }

            if (SaveSystem.Instance != null) SaveSystem.Instance.MarkHeard(wish.saveId);
            if (lights != null) lights.SetActive(false);
            if (star != null) star.FromBelow = false;
            momiq.transform.rotation = stood;
            GiveBack();
            Watcher.ResetAll(); // if Grandma is looking right now, her warning came while nobody could act on it
            GameEvents.RaiseDialogueFinished(this);
            GameEvents.RaiseWishMade();
        }

        private IEnumerator RunOut()
        {
            foreach (Transform point in wayOut)
            {
                laylo.WalkTo(new Vector3(point.position.x, 0f, point.position.z), runSpeed, point.position);
                while (!laylo.Arrived) yield return null;
            }
            laylo.gameObject.SetActive(false);
        }
    }
}
