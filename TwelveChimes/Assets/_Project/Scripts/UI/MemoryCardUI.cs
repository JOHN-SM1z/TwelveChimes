using System;
using System.Collections;
using TwelveChimes.Core;
using TwelveChimes.Player;
using TwelveChimes.Watchers;
using TwelveChimes.World;
using UnityEngine;
using UnityEngine.UI;

namespace TwelveChimes.UI
{
    /// <summary>
    /// The memory card: pauses the game (time and sounds) and shows a year and its lines, one by one.
    /// Jump skips it. Everything here runs on real time, because game time stands still.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class MemoryCardUI : MonoBehaviour
    {
        [Tooltip("Reads Jump, which skips the memory.")]
        [SerializeField] private MomiqInput input;
        [SerializeField] private Text yearText;
        [SerializeField] private Text titleText;
        [Tooltip("The current line, under the picture.")]
        [SerializeField] private Text lineText;
        [Tooltip("Says which key skips.")]
        [SerializeField] private Text hintText;
        [Tooltip("{0} = the key and the button for Jump.")]
        [SerializeField] private string skipHint = "{0}: skip";
        [Tooltip("The photograph. Hidden while a memory has none.")]
        [SerializeField] private Image picture;
        [Tooltip("Holds the page, the line and the hint. Made smaller on very wide screens, where the page would be cut off at the top.")]
        [SerializeField] private RectTransform content;
        [Tooltip("The height that the page, the line and the hint need together.")]
        [SerializeField] private float contentHeight = 1000f;
        [Tooltip("Plays the chime and the short voice sounds. A 2D AudioSource on this object.")]
        [SerializeField] private AudioSource voice;

        // A long frame (switching to another window) must not swallow a whole line.
        private const float MaxStep = 0.1f;

        /// <summary>True while a card is on screen and the game is paused.</summary>
        public static bool IsOpen { get; private set; }

        private CanvasGroup group;
        private AudioClip chimeClip, voiceClip;
        private float timeScaleBefore = 1f, openTime;
        private bool skipped, silentBefore;
        private MemoryTuning tuning;

        public string CurrentLine => IsOpen ? lineText.text : "";

        private void Awake()
        {
            group = GetComponent<CanvasGroup>();
            group.alpha = 0f;
            if (input == null || yearText == null || titleText == null || lineText == null || hintText == null || picture == null || content == null || voice == null)
            {
                Debug.LogError("MemoryCardUI: fill in every field.", this);
                enabled = false;
                return;
            }
            voice.ignoreListenerPause = true; // the only sound while the game is paused
            chimeClip = MakePlaceholderChime();
            voiceClip = StoryCall.MakePlaceholderVoice(0.3f, 170f, 5f);
        }

        private void OnDisable()
        {
            if (!IsOpen) return;
            voice.Stop();
            Resume();
        }

        public void Open(MemoryStory story, MemoryTuning memoryTuning, Action onClosed)
        {
            if (IsOpen || !isActiveAndEnabled) return;
            tuning = memoryTuning;
            StartCoroutine(Show(story, onClosed));
        }

        private IEnumerator Show(MemoryStory story, Action onClosed)
        {
            IsOpen = true;
            skipped = false;
            openTime = 0f;
            timeScaleBefore = Time.timeScale; // already 0 when the photo album opened it
            silentBefore = AudioListener.pause;
            Time.timeScale = 0f;
            AudioListener.pause = true;

            yearText.text = story.year.ToString();
            titleText.text = story.title;
            lineText.text = "";
            hintText.text = string.Format(skipHint, input.Keys.Hint("Jump"));
            content.localScale = Vector3.one * Mathf.Min(1f, ((RectTransform)transform).rect.height / contentHeight);
            picture.sprite = story.picture;
            picture.enabled = story.picture != null;
            voice.pitch = 1f;
            voice.PlayOneShot(chimeClip, tuning.chimeVolume);

            yield return Fade(1f);
            yield return Wait(tuning.leadIn);
            foreach (StoryDialogue.Line line in story.lines)
            {
                if (skipped) break;
                if (string.IsNullOrWhiteSpace(line.text)) continue;
                line.PlayVoice(voice, voiceClip, tuning.voiceVolume);
                lineText.text = string.IsNullOrWhiteSpace(line.speaker) ? line.text
                    : $"<color=#{ColorUtility.ToHtmlStringRGB(line.color)}><b>{line.speaker}:</b></color> {line.text}";
                yield return Wait(story.LineTime(line));
                if (line.recording != null) voice.Stop();
                lineText.text = "";
                yield return Wait(story.gapBetweenLines);
            }
            yield return Fade(0f);

            Resume();
            foreach (Watcher w in Watcher.All) w.HoldOff(tuning.graceAfter);
            onClosed?.Invoke();
        }

        private void Resume()
        {
            IsOpen = false;
            group.alpha = 0f;
            Time.timeScale = timeScaleBefore;
            AudioListener.pause = silentBefore;
        }

        private IEnumerator Fade(float target)
        {
            while (!Mathf.Approximately(group.alpha, target))
            {
                float step = Tick();
                group.alpha = Mathf.MoveTowards(group.alpha, target, step / tuning.fadeTime);
                yield return null;
            }
        }

        private IEnumerator Wait(float seconds)
        {
            for (float t = 0f; t < seconds && !skipped; t += Tick()) yield return null;
        }

        private float Tick()
        {
            float step = Mathf.Min(Time.unscaledDeltaTime, MaxStep);
            openTime += step;
            if (openTime >= tuning.skipAfter && input.SkipPressed) skipped = true;
            return step;
        }

        // Four music-box notes. Replace with a real sound later.
        private static AudioClip MakePlaceholderChime()
        {
            const int rate = 44100;
            const float noteGap = 0.22f, ring = 1.2f;
            float[] notes = { 1046.5f, 1318.5f, 1568f, 2093f };
            var data = new float[(int)(rate * (noteGap * notes.Length + ring))];
            for (int n = 0; n < notes.Length; n++)
            {
                int start = (int)(rate * noteGap * n);
                for (int i = 0; start + i < data.Length; i++)
                {
                    float t = i / (float)rate;
                    data[start + i] += Mathf.Sin(2f * Mathf.PI * notes[n] * t) * Mathf.Min(1f, t * 400f) * Mathf.Exp(-t * 4f) * 0.2f;
                }
            }
            AudioClip clip = AudioClip.Create("PlaceholderChime", data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
