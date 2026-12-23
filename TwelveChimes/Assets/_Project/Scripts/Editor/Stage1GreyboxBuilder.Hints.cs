using TwelveChimes.Player;
using TwelveChimes.UI;
using TwelveChimes.Watchers;
using TwelveChimes.World;
using UnityEngine;
using UnityEngine.UI;

namespace TwelveChimes.EditorTools
{
    // The hint line: which key does what, shown while the player needs it (ControlHintsUI).
    public static partial class Stage1GreyboxBuilder
    {
        private static readonly Vector2 HintSize = new Vector2(1240f, 96f);
        private const float HintHeight = 58f; // its middle, above the bottom edge; messages are at 120, subtitles from 185
        private const int HintFontSize = 28;

        private static void BuildControlHints(Transform hud, MomiqController momiq, Transform tree, Sprite white)
        {
            RectTransform root = UiNode("ControlHints", hud, HintSize);
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0f);
            root.anchoredPosition = new Vector2(0f, HintHeight);
            var strip = root.gameObject.AddComponent<Image>();
            strip.sprite = white;
            strip.color = new Color(0.06f, 0.05f, 0.08f, 0.62f);
            strip.raycastTarget = false;
            var group = root.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;

            var text = UiNode("Text", root, Vector2.zero).gameObject.AddComponent<Text>();
            Stretch(text.rectTransform);
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = HintFontSize;
            text.lineSpacing = 1.1f;
            text.supportRichText = true;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.raycastTarget = false;

            var hints = root.gameObject.AddComponent<ControlHintsUI>();
            SetRef(hints, "momiq", momiq);
            SetRef(hints, "input", momiq.GetComponent<MomiqInput>());
            SetRef(hints, "grandma", Object.FindAnyObjectByType<GrandmaBehaviour>());
            SetRef(hints, "text", text);
            SetRef(hints, "group", group);
            SetRef(hints, "branchesEnd", Object.FindAnyObjectByType<BranchesEndHint>());
            SetRef(hints, "swingFrom", tree.Find($"Branch_{BaubleGapBranch - 1}"));
        }
    }
}
