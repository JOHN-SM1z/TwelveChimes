using TwelveChimes.Core;
using UnityEngine;
using UnityEngine.UI;

namespace TwelveChimes.UI
{
    /// <summary>Goes on every Text that shows spoken lines: the size follows the subtitle setting.</summary>
    [RequireComponent(typeof(Text))]
    public class SubtitleSize : MonoBehaviour
    {
        private Text text;
        private int normalSize;

        private void Awake()
        {
            text = GetComponent<Text>();
            normalSize = text.fontSize;
        }

        private void OnEnable()
        {
            GameSettings.OnChanged += Apply;
            Apply();
        }

        private void OnDisable() => GameSettings.OnChanged -= Apply;

        private void Apply() => text.fontSize = Mathf.RoundToInt(normalSize * GameSettings.Current.subtitleSize);
    }
}
