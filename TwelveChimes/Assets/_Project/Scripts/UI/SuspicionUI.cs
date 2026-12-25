using System.Collections.Generic;
using TwelveChimes.Core;
using TwelveChimes.Watchers;
using UnityEngine;
using UnityEngine.UI;

namespace TwelveChimes.UI
{
    /// <summary>
    /// One eye icon per watcher. Closed eye = busy with something else. It opens and grows when the warning sounds
    /// (freeze now!) and stays open while the person looks; the plate behind it fills with suspicion. Yellow and pulsing =
    /// suspicious; red and big = caught. Shape, size and pulse change as well as colour, so it reads without colour
    /// vision, and the warning can be seen without hearing it.
    /// </summary>
    public class SuspicionUI : MonoBehaviour
    {
        [Tooltip("A hidden template icon (a plate with the child Images 'Eye' and 'Fill' and a child Text 'Label').")]
        [SerializeField] private RectTransform iconTemplate;
        [Tooltip("Sprite for an open eye.")]
        [SerializeField] private Sprite eyeOpen;
        [Tooltip("Sprite for a closed eye.")]
        [SerializeField] private Sprite eyeClosed;
        [Tooltip("Colours: calm/noticing, suspicious, caught.")]
        [SerializeField] private Color noticingColor = new Color(0.85f, 0.85f, 0.85f);
        [SerializeField] private Color suspiciousColor = new Color(1f, 0.85f, 0.1f);
        [SerializeField] private Color caughtColor = new Color(1f, 0.2f, 0.15f);
        [Tooltip("Suspicion (0–100) below which the eye counts as closed.")]
        [SerializeField] private float openThreshold = 1f;
        [Tooltip("Pulse speed (per second) and extra size while suspicious.")]
        [SerializeField] private float pulseHz = 2.5f;
        [SerializeField] private float pulseScale = 0.2f;
        [Tooltip("Extra size of the eye while a look is coming, and while the person looks.")]
        [SerializeField] private float warningScale = 0.4f;
        [SerializeField] private float lookingScale = 0.15f;
        [Tooltip("How quickly the eye grows and shrinks. Higher = faster.")]
        [SerializeField] private float growSharpness = 12f;

        private class Icon
        {
            public Watcher watcher;
            public RectTransform root;
            public Image eye;
            public Image fill;
            public Text label;
            public float size = 1f;
            public bool warned; // this look was announced, and began while the tree shook
        }

        private readonly List<Icon> icons = new List<Icon>();

        private void Awake()
        {
            if (iconTemplate == null || eyeOpen == null || eyeClosed == null)
            {
                Debug.LogError("SuspicionUI: fill in Icon Template, Eye Open and Eye Closed.", this);
                enabled = false;
                return;
            }
            iconTemplate.gameObject.SetActive(false);
        }

        private void OnEnable() => Words.Changed += WriteNames;
        private void OnDisable() => Words.Changed -= WriteNames;

        private void WriteNames()
        {
            foreach (Icon icon in icons)
                if (icon.label != null && icon.watcher != null) icon.label.text = Words.Get(icon.watcher.DisplayName);
        }

        // Watchers can arrive later (Mom comes in at 8 PM), so icons are matched up every frame.
        private void AddMissingIcons()
        {
            foreach (Watcher w in Watcher.All)
            {
                bool has = false;
                foreach (Icon icon in icons) if (icon.watcher == w) { has = true; break; }
                if (!has) AddIcon(w);
            }
        }

        private void AddIcon(Watcher w)
        {
            RectTransform root = Instantiate(iconTemplate, iconTemplate.parent);
            root.gameObject.SetActive(true);
            root.name = "Eye_" + w.DisplayName;
            var icon = new Icon
            {
                watcher = w,
                root = root,
                eye = root.Find("Eye").GetComponent<Image>(),
                fill = root.Find("Fill")?.GetComponent<Image>(),
                label = root.Find("Label")?.GetComponent<Text>()
            };
            icons.Add(icon);
            WriteNames();
        }

        private void Update()
        {
            AddMissingIcons();
            for (int i = icons.Count - 1; i >= 0; i--)
            {
                Icon icon = icons[i];
                if (icon.watcher == null) { Destroy(icon.root.gameObject); icons.RemoveAt(i); continue; }
                bool present = icon.watcher.isActiveAndEnabled && !Watcher.EveryoneAtTheTv && !Cutscene.Playing; // no eyes at all: nobody is looking
                if (icon.root.gameObject.activeSelf != present) icon.root.gameObject.SetActive(present);
                if (!present) continue;

                float s = icon.watcher.Suspicion;
                WatcherAlert alert = icon.watcher.Alert;
                bool hidden = World.TreeShake.HidesMovement; // the shaking tree hides him: eyes shut
                bool warns = icon.watcher.Warns; // also while it shakes: the look outlasts the shaking
                icon.warned = warns || icon.warned && hidden && icon.watcher.LooksNow;
                bool looks = icon.watcher.LooksNow && (!hidden || icon.warned); // never shut right after a warning
                bool open = warns || looks || s >= openThreshold && !hidden;

                icon.eye.sprite = open ? eyeOpen : eyeClosed;
                icon.eye.color = alert == WatcherAlert.Caught ? caughtColor
                               : alert == WatcherAlert.Suspicious ? suspiciousColor : noticingColor;
                if (icon.fill != null)
                {
                    icon.fill.fillAmount = icon.watcher.Suspicion01;
                    icon.fill.color = icon.eye.color;
                }

                float rest = warns ? 1f + warningScale : looks ? 1f + lookingScale : 1f;
                icon.size = Mathf.Lerp(icon.size, rest, 1f - Mathf.Exp(-growSharpness * Time.deltaTime));
                float scale = icon.size;
                if (alert == WatcherAlert.Suspicious) scale += pulseScale * (0.5f + 0.5f * Mathf.Sin(Time.time * pulseHz * Mathf.PI * 2f));
                else if (alert == WatcherAlert.Caught) scale += pulseScale * 2f;
                icon.root.localScale = Vector3.one * scale;
            }
        }
    }
}
