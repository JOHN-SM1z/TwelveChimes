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
        private RectTransform canvasRect;
        private float normalWidth;
        private string measured;
        private int measuredSize;
        private float measuredWidth;
        private float measuredScale;
        private Vector2 size;

        private void Awake()
        {
            plate = GetComponent<Image>();
            rect = (RectTransform)transform;
            if (text != null)
            {
                canvasRect = (RectTransform)plate.canvas.rootCanvas.transform;
                normalWidth = text.rectTransform.rect.width;
                return;
            }
            Debug.LogError("TextPlate: fill in Text.", this);
            enabled = false;
        }

        private void LateUpdate()
        {
            float alpha = string.IsNullOrEmpty(text.text) || !text.isActiveAndEnabled ? 0f : text.color.a * text.canvasRenderer.GetAlpha();
            plate.canvasRenderer.SetAlpha(alpha);
            if (alpha <= 0f) return;
            RectTransform words = text.rectTransform;
            float width = Mathf.Clamp(canvasRect.rect.width - margin.x * 2f, 1f, normalWidth);
            if (!Mathf.Approximately(words.rect.width, width))
                words.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            Rect area = words.rect;
            float scale = text.pixelsPerUnit;
            if (measured != text.text || measuredSize != text.fontSize || !Mathf.Approximately(measuredWidth, width) ||
                !Mathf.Approximately(measuredScale, scale))
            {
                measured = text.text;
                measuredSize = text.fontSize;
                measuredWidth = width;
                measuredScale = scale;
                size = new Vector2(Mathf.Min(text.preferredWidth, area.width), text.preferredHeight);
            }
            rect.sizeDelta = size + margin * 2f;
            int row = (int)text.alignment / 3; // 0 = the words stand at the top of their area, 1 = in the middle, 2 = at the bottom
            float y = row == 0 ? area.yMax - size.y / 2f : row == 1 ? area.center.y : area.yMin + size.y / 2f;
            rect.position = words.TransformPoint(new Vector3(area.center.x, y, 0f));
        }
    }
}
