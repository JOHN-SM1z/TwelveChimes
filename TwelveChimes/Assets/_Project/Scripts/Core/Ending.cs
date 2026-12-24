using System.Collections;
using TwelveChimes.Watchers;
using TwelveChimes.World;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TwelveChimes.Core
{
    /// <summary>
    /// After the star: 12:07 AM, the doorbell, Dad. In the joy nobody looks at the tree, where Momiq stands next to the
    /// star. The next morning Laylo finds him there, and Grandma smiles. Then a new evening can begin.
    /// Whether the wish brought Dad home is never said (the spec: the player decides).
    /// </summary>
    public class Ending : Cutscene
    {
        [Header("On the tree")]
        [Tooltip("Next to the star, on top of the trunk. Momiq stands here from 12:07 AM on.")]
        [SerializeField] private Transform topSpot;
        [Tooltip("The star (it turns its flat side to the camera), and the camera in front of Momiq when he has touched it.")]
        [SerializeField] private Transform star;
        [SerializeField] private Transform starShot;

        [Header("12:07 AM")]
        [Tooltip("Line 1: said when the star is touched. Line 2: before the door opens. Line 3: when Dad stands in it. Then the rest.")]
        [SerializeField] private StoryDialogue atTheDoor;
        [Tooltip("Dad. Leave him switched OFF in the scene.")]
        [SerializeField] private StoryActor dad;
        [Tooltip("The light from the hall. Off until the door opens.")]
        [SerializeField] private Light hallLight;
        [SerializeField] private Dancer mom;
        [SerializeField] private Dancer laylo;
        [SerializeField] private Dancer guest;
        [SerializeField] private GrandmaBehaviour grandma;
        [Tooltip("Where Dad comes from, where he stops, and where Mom and Laylo meet him.")]
        [SerializeField] private Transform dadHall;
        [SerializeField] private Transform dadDoor;
        [SerializeField] private Transform momDoor;
        [SerializeField] private Transform layloDoor;
        [Tooltip("Units per second.")]
        [SerializeField] private float dadSpeed = 45f;
        [SerializeField] private float layloSpeed = 150f;
        [Tooltip("The camera, behind Momiq and the star.")]
        [SerializeField] private Transform doorShot;

        [Header("The next morning")]
        [Tooltip("The last line is Grandma's.")]
        [SerializeField] private StoryDialogue morning;
        [Tooltip("The camera: the family under the tree, then Momiq next to the star, then Grandma.")]
        [SerializeField] private Transform familyShot;
        [SerializeField] private Transform momiqShot;
        [SerializeField] private Transform grandmaShot;
        [SerializeField] private Transform layloMorning;
        [SerializeField] private Transform momMorning;
        [SerializeField] private Transform dadMorning;
        [SerializeField] private Television television;

        [Tooltip("In the picture with the family the star is this many times bigger, to be seen at all.")]
        [SerializeField, Min(1f)] private float starFromAfar = 2f;

        [Header("Pacing (s)")]
        [Tooltip("He holds on to the star this long before the picture changes.")]
        [SerializeField] private float touchTime = 0.9f;
        [SerializeField] private float starTime = 3.5f;
        [SerializeField] private float fadeTime = 1.2f;
        [SerializeField] private float cardTime = 2.5f;
        [SerializeField] private float quietMoment = 2.5f;

        [Header("The last card")]
        [Tooltip("The name of the game. It is the same in every language, like the logo.")]
        [SerializeField] private string title = "Twelve Chimes";
        [Tooltip("{0} = memories found, {1} = memories in the game.")]
        [SerializeField] private string memoriesLine = "Memories found: {0} of {1}";
        [Tooltip("{0} = the key and the button for Jump.")]
        [SerializeField] private string againHint = "{0}: back to the title";
        [Tooltip("When the finished evening can't be saved. {0} = the key and the button for Jump.")]
        [SerializeField] private string withoutSavingHint = "{0}: go on without saving";

        [Header("Sound")]
        [Tooltip("Empty = the generated ding-dong of the 9 PM guest.")]
        [SerializeField] private AudioClip doorbellClip;
        [Range(0f, 1f)] [SerializeField] private float doorbellVolume = 0.8f;

        private Vector3 starAt;
        private const float FaceHeight = 90f; // where grown-ups look at each other

        /// <summary>For tests: which part is on.</summary>
        public string Part { get; private set; } = "";

        protected override void Awake()
        {
            base.Awake();
            if (!enabled) return;
            foreach (Object field in new Object[] { topSpot, star, starShot, atTheDoor, dad, hallLight, mom, laylo, guest, grandma, dadHall, dadDoor, momDoor, layloDoor, doorShot,
                         morning, familyShot, momiqShot, grandmaShot, layloMorning, momMorning, dadMorning, television })
            {
                if (field != null) continue;
                Debug.LogError("Ending: fill in every field except Doorbell Clip.", this);
                enabled = false;
                return;
            }
            if (doorbellClip == null) doorbellClip = GuestBehaviour.MakePlaceholderDoorbell();
            hallLight.enabled = false;
            starAt = star.position;
        }

        private void OnEnable() => GameEvents.OnGoalReached += HandleGoal;

        protected override void OnDisable()
        {
            GameEvents.OnGoalReached -= HandleGoal;
            base.OnDisable();
        }

        private void HandleGoal() => StartCoroutine(Play());

        private IEnumerator Play()
        {
            TakeOver();
            Part = "star";
            momiq.enabled = false; // he holds on to the star: no falling now
            yield return new WaitForSeconds(touchTime);
            momiq.enabled = true;
            momiq.Teleport(topSpot.position, topSpot.rotation);
            ShowStar(starShot);
            Shot(starShot);
            yield return Say(atTheDoor, 0, 1);
            yield return Pause(starTime);
            yield return screen.Fade(1f, fadeTime);

            Part = "door";
            StageClock.Instance.ShowTime(0, 7);
            screen.Show(() => (Words.Time(0, 7), "", ""));
            yield return Pause(cardTime);
            voice.pitch = 1f;
            voice.PlayOneShot(doorbellClip, doorbellVolume);
            yield return Pause(cardTime);
            yield return AtTheDoor();
            yield return screen.Fade(1f, fadeTime);

            Part = "morning";
            SetMorning();
            screen.Show(() => (Words.Get("The next morning"), "", ""));
            yield return Pause(cardTime);
            yield return NextMorning();
            yield return screen.Fade(1f, fadeTime);

            Part = "end";
            int found = 0;
            foreach (MemoryOrnament memory in MemoryOrnament.All) if (memory.Found) found++;
            // Saved here, not earlier: whoever quits during the ending may see it again.
            var save = SaveSystem.Instance;
            if (save != null)
            {
                save.FinishEvening();
                if (save.EndingSavePending)
                {
                    // It goes on by itself once there is room, or without saving: then the title offers this evening once more.
                    screen.Show(() => (title, Words.Get(SaveSystem.SaveProblem), Words.Format(withoutSavingHint, input.Keys.Hint("Jump"))));
                    yield return null; // see below
                    while (save.EndingSavePending && !GoesOn) yield return null;
                }
            }
            screen.Show(() => (title, Words.Format(memoriesLine, found, MemoryOrnament.All.Count), Words.Format(againHint, input.Keys.Hint("Jump"))));
            yield return null; // the press that ended Grandma's line must not also start the new evening
            while (!GoesOn) yield return null;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        private IEnumerator AtTheDoor()
        {
            Vector3 face = dadDoor.position + Vector3.up * FaceHeight;
            mom.Watch(mom.transform.position, face, false);
            laylo.Watch(laylo.transform.position, face, false);
            guest.Watch(guest.transform.position, face, false);
            grandma.Watch(face);
            Shot(doorShot);
            screen.Clear();
            yield return screen.Fade(0f, fadeTime);
            yield return Say(atTheDoor, 1, 1);

            if (Garland.Instance != null) Garland.Instance.LampOn(); // somebody switches the lamp on to open the door
            hallLight.enabled = true;
            dad.gameObject.SetActive(true);
            dad.StandAt(dadHall.position, face);
            dad.WalkTo(dadDoor.position, dadSpeed, laylo.transform.position + Vector3.up * FaceHeight * 0.7f);
            StartCoroutine(Meet(mom, momDoor.position, face, 0f));
            while (!dad.Arrived) yield return null;
            StartCoroutine(Meet(laylo, layloDoor.position, face, layloSpeed));
            yield return Say(atTheDoor, 2, 1);
            dad.WalkTo(dadDoor.position, dadSpeed, layloDoor.position + Vector3.up * FaceHeight * 0.6f);
            yield return Say(atTheDoor, 3);
            yield return Pause(quietMoment);
        }

        private static IEnumerator Meet(Dancer person, Vector3 spot, Vector3 face, float speed)
        {
            person.WalkTo(spot, speed);
            // The phase changes when the next morning begins before she has arrived.
            while (person.Phase == DancerPhase.Walking && !person.Arrived) yield return null;
            if (person.Phase == DancerPhase.Walking) person.Watch(spot, face, false);
        }

        // The star is flat: from the side it would be only a line. From across the room it is shown bigger, or nobody would see
        // where Momiq is. It grows from its foot, so he stays beside it.
        private void ShowStar(Transform shot, float size = 1f)
        {
            star.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(shot.position - star.position, Vector3.up));
            star.localScale = Vector3.one * size;
            star.position = starAt + Vector3.up * (starAt.y - topSpot.position.y) * (size - 1f);
        }

        // Behind the black screen: daylight, the guest has gone home, the family stands under the tree.
        private void SetMorning()
        {
            StageClock.Instance.ShowTime(9, 0);
            if (Garland.Instance != null) Garland.Instance.SwitchOffForGood();
            television.SwitchOff();
            hallLight.enabled = false;
            guest.gameObject.SetActive(false);
            Vector3 top = topSpot.position;
            laylo.Watch(layloMorning.position, top, true);
            mom.Watch(momMorning.position, top, true);
            dad.StandAt(dadMorning.position, top);
            if (dad.TryGetComponent(out PersonLook look)) look.ChangeClothes();
            grandma.Watch(layloMorning.position + Vector3.up * FaceHeight * 0.7f);
        }

        private IEnumerator NextMorning()
        {
            ShowStar(familyShot, starFromAfar);
            Shot(familyShot);
            screen.Clear();
            yield return screen.Fade(0f, fadeTime);
            yield return Say(morning, 0, morning.lines.Length - 1);
            ShowStar(momiqShot);
            Shot(momiqShot);
            yield return Pause(quietMoment);
            Shot(grandmaShot);
            grandma.Watch(topSpot.position);
            yield return Pause(quietMoment * 0.6f);
            yield return Say(morning, morning.lines.Length - 1);
            yield return Pause(quietMoment);
        }
    }
}
