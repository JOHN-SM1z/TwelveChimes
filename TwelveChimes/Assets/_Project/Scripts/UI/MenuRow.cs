using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TwelveChimes.UI
{
    /// <summary>
    /// One line of a menu: an action ("Resume") or a choice ("Volume  70%"). Works the same with mouse, keyboard and
    /// gamepad: point or move to it, then click / Enter / A. A choice also changes with left and right.
    /// The MenuUI copies it from a template and fills it.
    /// </summary>
    public class MenuRow : Selectable, ISubmitHandler, IPointerClickHandler, IPointerMoveHandler, ICancelHandler
    {
        [SerializeField] private Text label;
        [Tooltip("The current choice, on the right. Can stay empty for rows without one.")]
        [SerializeField] private Text value;
        [Tooltip("The small star in front of the lit row (a list), or the frame around the lit page (the album).")]
        [SerializeField] private Graphic mark;
        [SerializeField] private LayoutElement room;
        [Tooltip("The photo album only: the small photograph above the year. Off until there is one.")]
        [SerializeField] private RawImage photograph;

        private Action click, back;
        private Action<int, bool> step; // direction, start again after the last choice
        private Func<string> read;
        private Action<MenuRow> selected;
        private bool lit;

        public string Note { get; private set; }
        public string Text => label.text + (read != null ? ": " + read() : "");

        public void Fill(string text, string note, Action onClick, Action<int, bool> onStep, Func<string> readValue, Action<MenuRow> onSelected, Action onBack)
        {
            label.text = text;
            Note = note;
            click = onClick;
            step = onStep;
            read = readValue;
            selected = onSelected;
            back = onBack;
            Refresh();
        }

        /// <summary>Turns the row into a page of the album: the photograph without its paper, and the year under it.</summary>
        public void ShowPrint(Sprite picture, float paper, int yearSize)
        {
            if (photograph == null || picture == null) return;
            photograph.texture = picture.texture;
            float across = paper / picture.texture.width, up = paper / picture.texture.height;
            photograph.uvRect = new Rect(across, up, 1f - 2f * across, 1f - 2f * up);
            photograph.gameObject.SetActive(true);
            label.fontSize = yearSize;
            label.alignment = TextAnchor.LowerCenter;
        }

        /// <summary>A lower row, for long lists.</summary>
        public void SetHeight(float height) => room.preferredHeight = height;

        // The arrows say that left and right change it.
        public void Refresh() { if (value != null) value.text = read == null ? "" : lit && step != null ? $"\u2039  {read()}  \u203a" : read(); }

        public void Press()
        {
            if (!IsActive() || !IsInteractable()) return;
            if (step != null) step(1, true);
            click?.Invoke();
            Refresh();
        }

        public void OnSubmit(BaseEventData e) => Press();
        // Off while a memory plays or a new key is being chosen: then Esc, B and the arrows are not for the menu.
        public void OnCancel(BaseEventData e) { if (IsInteractable()) back?.Invoke(); }

        public void OnPointerClick(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left) Press();
        }

        // Mouse and keyboard share one lit row. Only a mouse that moves lights one: a menu that opens under a
        // still mouse must start on its first row.
        public override void OnPointerEnter(PointerEventData e) { }
        public override void OnPointerExit(PointerEventData e) { }

        public void OnPointerMove(PointerEventData e)
        {
            if (IsInteractable() && EventSystem.current.currentSelectedGameObject != gameObject) Select();
        }

        public override void OnMove(AxisEventData e)
        {
            if (!IsInteractable()) return;
            bool left = e.moveDir == MoveDirection.Left, right = e.moveDir == MoveDirection.Right;
            if (step == null || !left && !right) { base.OnMove(e); return; }
            step(right ? 1 : -1, false);
            Refresh();
        }

        public override void OnSelect(BaseEventData e)
        {
            base.OnSelect(e);
            Light(true); // a sign, not only another colour
            selected?.Invoke(this);
        }

        public override void OnDeselect(BaseEventData e)
        {
            base.OnDeselect(e);
            Light(false);
        }

        private void Light(bool on)
        {
            lit = on;
            mark.enabled = on;
            Refresh();
        }
    }
}
