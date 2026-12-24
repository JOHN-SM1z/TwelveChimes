using TwelveChimes.Player;
using TwelveChimes.UI;
using TwelveChimes.World;
using Unity.Cinemachine;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace TwelveChimes.EditorTools
{
    /// <summary>
    /// Phase 7: the title and pause menu, on a canvas of its own above the HUD. Called from Build in Stage1GreyboxBuilder.cs.
    /// </summary>
    public static partial class Stage1GreyboxBuilder
    {
        private const float MenuRowWidth = 760f, MenuRowHeight = 58f, PhotoWidth = 230f, PhotoHeight = 196f, PrintMargin = 9f;

        private static void BuildMenu(MomiqInput input, CinemachineBrain brain, Canvas hud, MemoryCardUI card, MemoryTuning memoryTuning)
        {
            var events = new GameObject("EventSystem").AddComponent<EventSystem>();
            var module = events.gameObject.AddComponent<InputSystemUIInputModule>(); // takes the Input System's normal menu keys by itself
            module.deselectOnBackgroundClick = false; // a click beside the list must not leave the keyboard without a lit row

            var root = new GameObject("Menu") { layer = LayerMask.NameToLayer("UI") };
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10; // above the HUD
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f; // long lists must fit from top to bottom on every screen
            root.AddComponent<GraphicRaycaster>();
            root.AddComponent<CanvasGroup>();

            Image dim = UiNode("Dim", root.transform, Vector2.zero).gameObject.AddComponent<Image>();
            Stretch(dim.rectTransform);
            dim.color = new Color(0.03f, 0.04f, 0.08f, 1f); // MenuUI sets how dark

            Text heading = MenuText("Heading", root.transform, new Vector2(1500f, 130f), 76, new Color(1f, 0.93f, 0.75f));
            Pin(heading.rectTransform, new Vector2(0f, 1f), new Vector2(120f, -70f));
            Text note = MenuText("Note", root.transform, new Vector2(1500f, 60f), 30, new Color(0.8f, 0.8f, 0.8f));
            Pin(note.rectTransform, new Vector2(0f, 0f), new Vector2(120f, 40f));

            // Album pages stand above the rows ("Back" comes last), so both live in one column.
            RectTransform column = UiNode("Column", root.transform, new Vector2(1500f, 800f));
            Pin(column, new Vector2(0f, 1f), new Vector2(120f, -200f));
            var list = column.gameObject.AddComponent<VerticalLayoutGroup>();
            list.spacing = 6f;
            list.childControlWidth = false;
            list.childControlHeight = true; // the photos take as much room as they need
            list.childForceExpandWidth = list.childForceExpandHeight = false;

            RectTransform photos = UiNode("Photos", column, new Vector2(1500f, 0f));
            var grid = photos.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(PhotoWidth, PhotoHeight);
            grid.spacing = new Vector2(16f, 16f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 6;

            MenuRow row = MakeRow("Row", column, new Vector2(MenuRowWidth, MenuRowHeight), 36, TextAnchor.MiddleLeft, true);
            MenuRow photo = MakeRow("Photo", photos, new Vector2(PhotoWidth, PhotoHeight), 60, TextAnchor.MiddleCenter, false);

            // A photograph of 3 : 2 at the top, the year below it.
            RectTransform print = UiNode("Print", photo.transform, Vector2.zero);
            print.SetAsFirstSibling();
            print.anchorMin = new Vector2(0f, 1f);
            print.anchorMax = Vector2.one;
            print.pivot = new Vector2(0.5f, 1f);
            print.sizeDelta = new Vector2(-2f * PrintMargin, (PhotoWidth - 2f * PrintMargin) / 1.5f);
            print.anchoredPosition = new Vector2(0f, -PrintMargin);
            var small = print.gameObject.AddComponent<RawImage>();
            small.raycastTarget = false;
            print.gameObject.SetActive(false);
            SetRef(photo, "photograph", small);

            var shot = new GameObject("Shot_Title").transform;
            // From the floor beside the tree, up along the spiral: how high it is, seen by someone 3 cm tall.
            shot.position = new Vector3(26f, 3f, 34f);
            shot.rotation = Quaternion.LookRotation(new Vector3(10f, 100f, -22f) - shot.position);

            var menu = root.AddComponent<MenuUI>();
            SetRef(menu, "input", input);
            SetRef(menu, "tuning", LoadOrCreate<MenuTuning>(SettingsDir + "/MenuTuning.asset"));
            SetRef(menu, "dim", dim);
            SetRef(menu, "heading", heading);
            SetRef(menu, "noteText", note);
            SetRef(menu, "rowTemplate", row);
            SetRef(menu, "photoTemplate", photo);
            SetRef(menu, "memoryCard", card);
            SetRef(menu, "memoryTuning", memoryTuning);
            SetRef(menu, "cameraBrain", brain);
            SetRef(menu, "titleShot", shot);
            SetRef(menu, "hud", hud);
        }

        private static MenuRow MakeRow(string name, Transform parent, Vector2 size, int fontSize, TextAnchor align, bool withValue)
        {
            var node = UiNode(name, parent, size);
            var back = node.gameObject.AddComponent<Image>();
            back.color = Color.white; // the row's own colours are multiplied with this
            var row = node.gameObject.AddComponent<MenuRow>();
            row.targetGraphic = back;
            ColorBlock colors = row.colors;
            colors.normalColor = new Color(1f, 1f, 1f, 0.06f);
            colors.highlightedColor = colors.selectedColor = new Color(1f, 0.85f, 0.45f, 0.35f);
            colors.pressedColor = new Color(1f, 0.85f, 0.45f, 0.6f);
            colors.disabledColor = new Color(1f, 1f, 1f, 0.06f);
            colors.fadeDuration = 0.05f;
            row.colors = colors;

            Text label = MenuText("Label", node, Vector2.zero, fontSize, Color.white);
            label.alignment = align;
            Stretch(label.rectTransform);
            label.rectTransform.offsetMin = new Vector2(20f, 0f);
            label.rectTransform.offsetMax = new Vector2(-20f, 0f);
            SetRef(row, "label", label);
            if (withValue)
            {
                Text value = MenuText("Value", node, Vector2.zero, fontSize, new Color(1f, 0.85f, 0.45f));
                value.alignment = TextAnchor.MiddleRight;
                Stretch(value.rectTransform);
                value.rectTransform.offsetMax = new Vector2(-20f, 0f);
                SetRef(row, "value", value);
                row.navigation = new Navigation { mode = Navigation.Mode.Vertical, wrapAround = true }; // down from the last row is the first one
            }
            node.gameObject.AddComponent<LayoutElement>().preferredHeight = size.y;
            node.gameObject.SetActive(false);
            return row;
        }

        private static Text MenuText(string name, Transform parent, Vector2 size, int fontSize, Color color)
        {
            var text = UiNode(name, parent, size).gameObject.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = fontSize;
            text.alignment = TextAnchor.MiddleLeft;
            text.color = color;
            text.raycastTarget = false;
            return text;
        }

        // Fastened to a corner of the screen, so wide and narrow screens both show it.
        private static void Pin(RectTransform node, Vector2 corner, Vector2 offset)
        {
            node.anchorMin = node.anchorMax = node.pivot = corner;
            node.anchoredPosition = offset;
        }
    }
}
