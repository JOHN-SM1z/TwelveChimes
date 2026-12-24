using TwelveChimes.Player;
using TwelveChimes.UI;
using TwelveChimes.World;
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
        private const float MenuLeft = 120f, RowIndent = 54f;
        private const float MenuRowWidth = 760f, MenuRowHeight = 58f, PhotoWidth = 230f, PhotoHeight = 196f, PrintMargin = 9f;

        private static void BuildMenu(MomiqInput input, Canvas hud, MemoryCardUI card, MemoryTuning memoryTuning)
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
            dim.color = Night; // MenuUI sets how dark
            Image side = Picture("Side", root.transform, new Vector2(1180f, 0f), SideSprite(), new Color(Night.r, Night.g, Night.b, 0.86f));
            side.rectTransform.anchorMin = Vector2.zero;
            side.rectTransform.anchorMax = new Vector2(0f, 1f);
            side.rectTransform.pivot = new Vector2(0f, 0.5f);

            Text heading = MenuText("Heading", root.transform, new Vector2(1500f, 110f), 74, new Color(1f, 0.93f, 0.75f));
            Pin(heading.rectTransform, new Vector2(0f, 1f), new Vector2(MenuLeft, -72f));
            Shade(heading);
            Text note = MenuText("Note", root.transform, new Vector2(1500f, 60f), 30, Faded, Letters.Italic);
            Pin(note.rectTransform, new Vector2(0f, 0f), new Vector2(MenuLeft, 48f));
            Shade(note);
            Text version = MenuText("Version", root.transform, new Vector2(300f, 40f), 22, new Color(1f, 1f, 1f, 0.35f));
            version.alignment = TextAnchor.MiddleRight;
            RectTransform logo = BuildLogo(root.transform, version);

            // Album pages stand above the rows ("Back" comes last), so both live in one column.
            RectTransform column = UiNode("Column", root.transform, new Vector2(1500f, 800f));
            Pin(column, new Vector2(0f, 1f), new Vector2(MenuLeft, -212f));
            var list = column.gameObject.AddComponent<VerticalLayoutGroup>();
            list.spacing = 5f;
            list.childControlWidth = false;
            list.childControlHeight = true; // the photos take as much room as they need
            list.childForceExpandWidth = list.childForceExpandHeight = false;

            RectTransform photos = UiNode("Photos", column, new Vector2(1500f, 0f));
            var grid = photos.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(PhotoWidth, PhotoHeight);
            grid.spacing = new Vector2(16f, 16f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 6;

            Text credits = MenuText("Credits", column, new Vector2(1500f, 0f), 27, Cream);
            credits.alignment = TextAnchor.UpperLeft;
            credits.lineSpacing = 1.08f;
            Shade(credits);
            credits.gameObject.SetActive(false);

            MenuRow row = MakeRow("Row", column, new Vector2(MenuRowWidth, MenuRowHeight), 36, TextAnchor.MiddleLeft, true);
            MenuRow photo = MakeRow("Photo", photos, new Vector2(PhotoWidth, PhotoHeight), 60, TextAnchor.MiddleCenter, false);
            MakeAlbumPage(photo);

            // A photograph of 3 : 2 at the top, the year below it.
            RectTransform print = UiNode("Print", photo.transform, Vector2.zero);
            print.SetSiblingIndex(1); // on the page, under its paper corners
            print.anchorMin = new Vector2(0f, 1f);
            print.anchorMax = Vector2.one;
            print.pivot = new Vector2(0.5f, 1f);
            print.sizeDelta = new Vector2(-2f * PrintMargin, (PhotoWidth - 2f * PrintMargin) / 1.5f);
            print.anchoredPosition = new Vector2(0f, -PrintMargin);
            var small = print.gameObject.AddComponent<RawImage>();
            small.raycastTarget = false;
            print.gameObject.SetActive(false);
            SetRef(photo, "photograph", small);

            var menu = root.AddComponent<MenuUI>();
            SetRef(menu, "input", input);
            SetRef(menu, "tuning", LoadOrCreate<MenuTuning>(SettingsDir + "/MenuTuning.asset"));
            SetRef(menu, "dim", dim);
            SetRef(menu, "heading", heading);
            SetRef(menu, "logo", logo.gameObject);
            SetRef(menu, "version", version);
            SetRef(menu, "column", column);
            SetRef(menu, "noteText", note);
            SetRef(menu, "rowTemplate", row);
            SetRef(menu, "photoTemplate", photo);
            SetRef(menu, "memoryCard", card);
            SetRef(menu, "memoryTuning", memoryTuning);
            SetRef(menu, "hud", hud);
            SetRef(menu, "credits", credits);
        }

        private static MenuRow MakeRow(string name, Transform parent, Vector2 size, int fontSize, TextAnchor align, bool withValue)
        {
            var node = UiNode(name, parent, size);
            var back = node.gameObject.AddComponent<Image>();
            back.sprite = BandSprite();
            back.color = Color.white; // the row's own colours are multiplied with this
            var row = node.gameObject.AddComponent<MenuRow>();
            row.targetGraphic = back;
            ColorBlock colors = row.colors;
            colors.normalColor = colors.disabledColor = new Color(Gold.r, Gold.g, Gold.b, 0f); // only words, until it is lit
            colors.highlightedColor = colors.selectedColor = new Color(Gold.r, Gold.g, Gold.b, 0.3f);
            colors.pressedColor = new Color(Gold.r, Gold.g, Gold.b, 0.6f);
            colors.fadeDuration = 0.08f;
            row.colors = colors;

            Text label = MenuText("Label", node, Vector2.zero, fontSize, Cream);
            Shade(label);
            label.alignment = align;
            Stretch(label.rectTransform);
            label.rectTransform.offsetMin = new Vector2(withValue ? RowIndent : 0f, 0f);
            label.rectTransform.offsetMax = Vector2.zero;
            SetRef(row, "label", label);
            if (withValue)
            {
                Image star = Picture("Star", node, new Vector2(26f, 26f), Drawn("UI_Star", 128, 128, StarAlpha), Gold);
                star.rectTransform.anchorMin = star.rectTransform.anchorMax = new Vector2(0f, 0.5f);
                star.rectTransform.anchoredPosition = new Vector2(RowIndent * 0.48f, 1f);
                star.enabled = false;
                SetRef(row, "mark", star);

                Text value = MenuText("Value", node, Vector2.zero, fontSize, Gold);
                Shade(value);
                value.alignment = TextAnchor.MiddleRight;
                Stretch(value.rectTransform);
                value.rectTransform.offsetMax = new Vector2(-20f, 0f);
                SetRef(row, "value", value);
                row.navigation = new Navigation { mode = Navigation.Mode.Vertical, wrapAround = true }; // down from the last row is the first one
            }
            var room = node.gameObject.AddComponent<LayoutElement>();
            room.preferredHeight = size.y;
            SetRef(row, "room", room);
            node.gameObject.SetActive(false);
            return row;
        }

        // The name of the game: a clock at five to twelve, big letters, a line with a star, and where and when it is.
        private static RectTransform BuildLogo(Transform root, Text version)
        {
            RectTransform logo = UiNode("Logo", root, Vector2.zero);
            Stretch(logo);
            Image face = Picture("Clock", logo, new Vector2(104f, 104f), ClockSprite(), Gold);
            Pin(face.rectTransform, new Vector2(0f, 1f), new Vector2(MenuLeft, -96f));
            foreach (var (size, minutes) in new[] { (new Vector2(9f, 64f), 11f * 60f + 55f), (new Vector2(7f, 88f), 55f * 12f) })
                Picture("Hand", face.transform, size, HandSprite(), Gold).rectTransform.localRotation = Quaternion.Euler(0f, 0f, -minutes / 720f * 360f);
            Text name = MenuText("Name", logo, new Vector2(1100f, 170f), 132, new Color(1f, 0.94f, 0.8f));
            Pin(name.rectTransform, new Vector2(0f, 1f), new Vector2(MenuLeft - 6f, -206f));
            name.text = "Twelve Chimes";
            Shade(name);
            Image line = Picture("Line", logo, new Vector2(640f, 40f), DividerSprite(), Gold);
            Pin(line.rectTransform, new Vector2(0f, 1f), new Vector2(MenuLeft + 90f, -376f));
            version.transform.SetParent(logo, false);
            Pin(version.rectTransform, new Vector2(1f, 0f), new Vector2(-40f, 30f));
            return logo;
        }

        // A page of the album: dark card, and four paper corners. The lit one gets a golden frame of light.
        private static void MakeAlbumPage(MenuRow photo)
        {
            var back = photo.GetComponent<Image>();
            back.sprite = null;
            ColorBlock colors = photo.colors;
            colors.normalColor = colors.disabledColor = new Color(0.17f, 0.125f, 0.105f, 0.94f);
            colors.highlightedColor = colors.selectedColor = new Color(0.36f, 0.265f, 0.17f, 1f);
            colors.pressedColor = new Color(0.5f, 0.38f, 0.22f, 1f);
            photo.colors = colors;
            Image light = Picture("Light", photo.transform, Vector2.zero, PlateSprite(), new Color(Gold.r, Gold.g, Gold.b, 0.16f));
            Stretch(light.rectTransform);
            light.transform.SetAsFirstSibling();
            light.enabled = false;
            SetRef(photo, "mark", light);
            Image corners = Picture("Corners", photo.transform, Vector2.zero, CornersSprite(), new Color(0.78f, 0.69f, 0.54f, 0.85f));
            Stretch(corners.rectTransform);
            corners.rectTransform.offsetMin = new Vector2(3f, 3f);
            corners.rectTransform.offsetMax = new Vector2(-3f, -3f);
            photo.transform.Find("Label").GetComponent<Text>().color = new Color(0.9f, 0.82f, 0.68f, 0.8f);
        }

        private static Text MenuText(string name, Transform parent, Vector2 size, int fontSize, Color color, Letters letters = Letters.Regular)
        {
            var text = UiNode(name, parent, size).gameObject.AddComponent<Text>();
            text.font = Letter(letters);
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
