using UnityEngine;
using UnityEngine.UI;

namespace TwelveChimes.UI
{
    /// <summary>
    /// The soft dark plate behind a line of text, so it can be read in front of snow, lamps and gifts. It is always as
    /// big as the words, fades with them, and is gone when there are none.
    /// </summary>
    [RequireComponent(typeof(Image))]
    [DefaultExecutionOrder(600)] // after everybody who writes or fades the text
    public class TextPlate : MonoBehaviour
    {
        [SerializeField] private Text text;
        [Tooltip("How far the plate reaches past the words, to the sides and up and down (pixels at 1080p).")]
        [SerializeField] private Vector2 margin = new Vector2(52f, 22f);

        private Image plate;
        private RectTransform rect;
        private string measured;
        private int measuredSize;
        private Vector2 size;

        private void Awake()
        {
            plate = GetComponent<Image>();
            rect = (RectTransform)transform;
            if (text != null) return;
            Debug.LogError("TextPlate: fill in Text.", this);
            enabled = false;
        }

        private void LateUpdate()
        {
            float alpha = string.IsNullOrEmpty(text.text) || !text.isActiveAndEnabled ? 0f : text.color.a * text.canvasRenderer.GetAlpha();
            plate.canvasRenderer.SetAlpha(alpha);
            if (alpha <= 0f) return;
            Rect area = text.rectTransform.rect;
            if (measured != text.text || measuredSize != text.fontSize)
            {
                measured = text.text;
                measuredSize = text.fontSize;
                size = new Vector2(Mathf.Min(text.preferredWidth, area.width), text.preferredHeight);
            }
            rect.sizeDelta = size + margin * 2f;
            int row = (int)text.alignment / 3; // 0 = the words stand at the top of their area, 1 = in the middle, 2 = at the bottom
            float y = row == 0 ? area.yMax - size.y / 2f : row == 1 ? area.center.y : area.yMin + size.y / 2f;
            rect.position = text.rectTransform.TransformPoint(new Vector3(area.center.x, y, 0f));
        }
    }
}
