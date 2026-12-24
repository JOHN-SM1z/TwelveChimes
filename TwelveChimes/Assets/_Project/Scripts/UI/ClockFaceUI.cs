using UnityEngine;

namespace TwelveChimes.UI
{
    /// <summary>The small clock next to the time. When the evening goes on, its hands turn to the new hour.</summary>
    public class ClockFaceUI : MonoBehaviour
    {
        [SerializeField] private RectTransform hourHand, minuteHand;
        [Tooltip("How long the hands take to the new time (s).")]
        [SerializeField, Min(0.01f)] private float turnTime = 1.6f;

        private const float HalfDay = 720f; // minutes
        private float from, to, turned = 1f;
        private bool set;

        public void Show(int hour, int minute)
        {
            float time = (hour % 12) * 60f + minute;
            from = set ? Now : time;
            if (time < from % HalfDay) time += HalfDay; // never backwards
            from %= HalfDay;
            to = time;
            turned = set ? 0f : 1f;
            set = true;
            Turn();
        }

        private float Now => Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, turned));

        private void Update()
        {
            if (turned >= 1f) return;
            turned = Mathf.Min(1f, turned + Time.deltaTime / turnTime);
            Turn();
        }

        private void Turn()
        {
            if (hourHand == null || minuteHand == null) return;
            hourHand.localRotation = Quaternion.Euler(0f, 0f, -Now / HalfDay * 360f);
            minuteHand.localRotation = Quaternion.Euler(0f, 0f, -Now / 60f * 360f);
        }
    }
}
