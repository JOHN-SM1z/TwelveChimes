using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace TwelveChimes.UI
{
    /// <summary>
    /// The black screen of the story scenes (the wish at 7 PM, the ending): it fades in and out, and can show
    /// a big and a small line ("12:07 AM") and a hint about the button.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class StoryScreenUI : MonoBehaviour
    {
        [SerializeField] private Text bigText;
        [SerializeField] private Text smallText;
        [Tooltip("The line with a star between them.")]
        [SerializeField] private Graphic divider;
        [Tooltip("At the bottom: which button goes on. Only shown while the game waits for it.")]
        [SerializeField] private Text hintText;

        private CanvasGroup group;

        public string CurrentText => group != null && group.alpha > 0f ? $"{bigText.text} | {smallText.text} | {hintText.text}" : "";

        private void Awake()
        {
            group = GetComponent<CanvasGroup>();
            if (bigText == null || smallText == null || hintText == null || divider == null)
            {
                Debug.LogError("StoryScreenUI: fill in Big Text, Small Text, Hint Text and Divider.", this);
                enabled = false;
                return;
            }
            group.alpha = 0f;
            Show("", "");
        }

        /// <summary>Black at once.</summary>
        public void Cover() => group.alpha = 1f;

        public void Show(string big, string small, string hint = "")
        {
            bigText.text = big;
            smallText.text = small;
            hintText.text = hint;
            divider.enabled = big != "";
        }

        /// <summary>1 = black, 0 = the game is visible.</summary>
        public IEnumerator Fade(float target, float seconds)
        {
            while (!Mathf.Approximately(group.alpha, target))
            {
                group.alpha = Mathf.MoveTowards(group.alpha, target, Time.deltaTime / Mathf.Max(0.01f, seconds));
                yield return null;
            }
        }
    }
}
