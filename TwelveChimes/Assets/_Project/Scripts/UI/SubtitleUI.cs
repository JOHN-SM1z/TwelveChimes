using TwelveChimes.Core;
using UnityEngine;
using UnityEngine.UI;

namespace TwelveChimes.UI
{
    /// <summary>
    /// One subtitle line near the bottom of the screen ("Kosmonavt: ..."), above the short HUD
    /// messages. Fades in and out quickly so lines don't pop.
    /// </summary>
    [RequireComponent(typeof(Text))]
    public class SubtitleUI : MonoBehaviour
    {
        [Tooltip("Fade in / out time (s).")]
        [SerializeField] private float fadeTime = 0.15f;

        private Text text;
        private float target, alpha;
        private Object owner; // whoever showed the current line; only they can hide it
        private string line = "", speakerColor = "";

        public string CurrentText => target > 0f ? text.text : "";

        // For the faces: whoever is talking moves the mouth for about as long as the line takes to say.
        private const float LettersPerSecond = 15f;
        private const string All = "Everyone";
        private static string speaking = "";
        private static float speaksUntil;

        /// <summary>True while this person (the name in the subtitles) says the line on the screen.</summary>
        public static bool Speaks(string speaker) => Time.time < speaksUntil && speaking.Length > 0 && (speaking == speaker || speaking == All);

        private void Awake()
        {
            speaking = "";
            text = GetComponent<Text>();
            text.supportRichText = true;
            SetAlpha(0f);
        }

        private void OnEnable() => Words.Changed += Write;
        private void OnDisable() => Words.Changed -= Write;

        /// <summary>Shows a line, in the player's language. <paramref name="by"/> = who is talking (used by Hide).</summary>
        public void Show(Object by, string speaker, Color color, string englishLine)
        {
            speaking = speaker;
            line = englishLine;
            speakerColor = ColorUtility.ToHtmlStringRGB(color);
            Write();
            target = 1f;
            owner = by;
            speaksUntil = Time.time + Words.Get(line).Length / LettersPerSecond;
        }

        // The name stays English in "speaking": the faces know each other by it.
        private void Write() { if (speaking != "") text.text = $"<color=#{speakerColor}><b>{Words.Get(speaking)}:</b></color> {Words.Get(line)}"; }

        /// <summary>Hides the line. Pass yourself, so one ornament can't hide another's line.</summary>
        public void Hide(Object by = null)
        {
            if (owner != null && by != owner) return;
            target = 0f;
            speaking = "";
        }

        private void Update()
        {
            alpha = Mathf.MoveTowards(alpha, target, Time.deltaTime / Mathf.Max(fadeTime, 0.01f));
            SetAlpha(alpha);
        }

        // Fade the whole drawn line, not text.color: the speaker's <color> tag sets its own
        // alpha, so fading text.color left the name ("Kosmonavt:") on screen after the line.
        private void SetAlpha(float a) => text.canvasRenderer.SetAlpha(a);
    }
}
