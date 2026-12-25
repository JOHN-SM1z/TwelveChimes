using System;
using System.Collections;
using System.Collections.Generic;
using TwelveChimes.Core;
using TwelveChimes.Player;
using TwelveChimes.Watchers;
using TwelveChimes.World;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TwelveChimes.UI
{
    /// <summary>
    /// The title and the pause menu, with their pages (settings, assists, keys, album). While a menu is open the game
    /// stands still: time and sound. Every page is a list of rows made from one template. The rows are named in English
    /// (for the code and the tests) and written in the player's language.
    /// </summary>
    // After the SaveSystem's Start (is there something to continue?), before the OpeningWish's.
    [DefaultExecutionOrder(10)]
    [RequireComponent(typeof(Canvas), typeof(CanvasGroup), typeof(CanvasScaler))]
    public class MenuUI : MonoBehaviour
    {
        private enum Page { Title, Pause, Settings, Picture, Size, Assists, Keys, Album, Credits, Question }

        [SerializeField] private MomiqInput input;
        [Tooltip("Drag Settings/MenuTuning here.")]
        [SerializeField] private MenuTuning tuning;
        [Tooltip("The name of the page.")]
        [SerializeField] private Text heading;
        [Tooltip("The name of the game, only on the title.")]
        [SerializeField] private GameObject logo;
        [Tooltip("The version, in the corner of the title.")]
        [SerializeField] private Text version;
        [Tooltip("Holds the rows. It begins this far below the top of the screen on the title, and on every other page.")]
        [SerializeField] private RectTransform column;
        [SerializeField] private float titleTop = 500f, pageTop = 212f;
        [Tooltip("The list of keys is long: its rows are this high.")]
        [SerializeField] private float keyRowHeight = 49f;
        [Tooltip("Darkens the game behind the menu.")]
        [SerializeField] private Image dim;
        [Range(0f, 1f)] [SerializeField] private float dimTitle = 0f, dimTitlePages = 0.6f, dimPause = 0.74f;
        [Tooltip("One line about the row that is lit.")]
        [SerializeField] private Text noteText;
        [Tooltip("The row every list is made from. Leave it switched OFF.")]
        [SerializeField] private MenuRow rowTemplate;
        [Tooltip("The album page every memory is made from. Leave it switched OFF.")]
        [SerializeField] private MenuRow photoTemplate;
        [Tooltip("The text of the page \"Credits\", above its row \"Back\".")]
        [SerializeField] private Text credits;
        [Tooltip("Shows a found memory again.")]
        [SerializeField] private MemoryCardUI memoryCard;
        [SerializeField] private MemoryTuning memoryTuning;

        [Header("The title's picture")]
        [SerializeField] private TitleScene titleScene;
        [Tooltip("The game's own HUD, hidden behind the title.")]
        [SerializeField] private Canvas hud;

        /// <summary>A menu is open and the game stands still.</summary>
        public static bool IsOpen { get; private set; }

        /// <summary>The next scene load goes straight into the game, without the title.</summary>
        public static bool SkipTitle { get; set; }

        // For measuring the finished app from a script: no title, and it goes on behind other windows.
        private static bool TestRun => TestTools.Benchmark || TestTools.On && Array.IndexOf(Environment.GetCommandLineArgs(), "-testrun") >= 0;

        private Canvas canvas;
        private CanvasGroup group;
        private readonly List<MenuRow> rows = new List<MenuRow>();
        private readonly Dictionary<Page, int> litRow = new Dictionary<Page, int>(); // coming back lights the same row again
        private Page page, root;
        private Action askYes, askNo; // no "askNo" = back to the first page
        private string askText, askNote;
        private bool gamepadKeys;
        private float timeScaleBefore = 1f;
        private bool away; // another window is in front
        private float nextGrace; // game time
        private (int, int, bool) shownScreen;
        private int handledFrame = -1; // Esc is both "back" for the menu and "pause" for the game: once per press

        /// <summary>For tests: what is on the page.</summary>
        public IReadOnlyList<MenuRow> Rows => rows;
        public string Heading { get; private set; } = "";

        private void Awake()
        {
            canvas = GetComponent<Canvas>();
            group = GetComponent<CanvasGroup>();
            // Keep the six-column album and long vertical lists inside the view when a window is resized.
            GetComponent<CanvasScaler>().screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            canvas.enabled = false;
            foreach (UnityEngine.Object field in new UnityEngine.Object[] { input, tuning, dim, heading, logo, version, column, noteText, rowTemplate, photoTemplate, memoryCard, memoryTuning, titleScene, hud, credits })
            {
                if (field != null) continue;
                Debug.LogError("MenuUI: fill in every field.", this);
                enabled = false;
                return;
            }
        }

        private void Start()
        {
            if (SkipTitle || TestRun) { SkipTitle = false; return; }
            titleScene.Show();
            Open(Page.Title);
        }

        private void OnEnable() => Words.Changed += HandleLanguage;

        private void OnDisable()
        {
            Words.Changed -= HandleLanguage;
            if (IsOpen) Close();
        }

        // Every row again, in the other language. The language can only be changed on a page.
        private void HandleLanguage() { if (IsOpen) Show(page); }

        private void Update()
        {
            // Also when he left during a memory and it has ended behind the other window.
            if (away && !IsOpen && !MemoryCardUI.IsOpen) { Open(Page.Pause); return; }
            // The screen changes a moment after the row was pressed (or with the window's own button).
            var screen = (Screen.width, Screen.height, Screen.fullScreen);
            if (IsOpen && shownScreen != screen) { shownScreen = screen; RefreshRows(); }
            if (IsOpen && page == Page.Title && SaveSystem.Instance != null && SaveSystem.Instance.ReadableAgain()) { SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex); return; }
            if (!input.PausePressed || handledFrame == Time.frameCount || MemoryCardUI.IsOpen || !group.interactable) return;
            if (IsOpen) Back();
            else Open(Page.Pause);
        }

        // Another window is in front: don't let him be caught meanwhile.
        private void OnApplicationFocus(bool focused) => away = !focused && !Application.isEditor && !TestRun;

        private void Open(Page first)
        {
            IsOpen = true;
            root = first;
            litRow.Clear();
            timeScaleBefore = Time.timeScale;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            input.MenuOpen = true;
            canvas.enabled = true;
            hud.enabled = false; // the clock and the hints would shine through the page
            Show(first);
        }

        private void Close()
        {
            IsOpen = false;
            away = false; // whoever chose "Resume" is here
            Time.timeScale = timeScaleBefore;
            AudioListener.pause = false;
            canvas.enabled = false;
            if (hud != null) hud.enabled = true;
            if (input != null) input.MenuOpen = false;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            if (root == Page.Title && titleScene != null) titleScene.Hide();
            // Holding "freeze" ends in a menu, and somebody may be looking right now.
            if (Time.time < nextGrace) return;
            nextGrace = Time.time + tuning.graceAgainAfter;
            foreach (Watcher w in Watcher.All) w.HoldOff(tuning.graceAfterMenu);
        }

        private void Back()
        {
            if (handledFrame == Time.frameCount) return;
            handledFrame = Time.frameCount;
            if (page == Page.Question && askNo != null) askNo();
            else if (page == Page.Keys || page == Page.Assists || page == Page.Picture) Show(Page.Settings);
            else if (page == Page.Size) Show(Page.Picture);
            else if (page != root) Show(root);
            else if (root == Page.Pause) Close();
        }

        // ---------------- The pages ----------------

        private void Show(Page next)
        {
            page = next;
            // Switched off first: destroyed objects stay until the end of the frame and would still take up space.
            foreach (MenuRow row in rows) { row.gameObject.SetActive(false); Destroy(row.gameObject); }
            rows.Clear();
            noteText.text = "";
            Color dark = dim.color;
            dark.a = page == Page.Title ? dimTitle : root == Page.Title ? dimTitlePages : dimPause;
            dim.color = dark;
            logo.SetActive(page == Page.Title);
            credits.gameObject.SetActive(page == Page.Credits);
            heading.gameObject.SetActive(page != Page.Title);
            column.anchoredPosition = new Vector2(column.anchoredPosition.x, -(page == Page.Title ? titleTop : pageTop));
            switch (page)
            {
                case Page.Title: TitlePage(); break;
                case Page.Pause: PausePage(); break;
                case Page.Settings: SettingsPage(); break;
                case Page.Picture: PicturePage(); break;
                case Page.Size: SizePage(); break;
                case Page.Assists: AssistsPage(); break;
                case Page.Keys: KeysPage(); break;
                case Page.Album: AlbumPage(); break;
                case Page.Credits: CreditsPage(); break;
                case Page.Question: QuestionPage(); break;
            }
            Light(page != Page.Question && litRow.TryGetValue(page, out int lit) ? lit : 0);
        }

        private void Light(int index)
        {
            if (rows.Count > 0) EventSystem.current.SetSelectedGameObject(rows[Mathf.Clamp(index, 0, rows.Count - 1)].gameObject);
        }

        private void TitlePage()
        {
            Heading = "Twelve Chimes"; // for the tests: the logo shows it, in every language
            version.text = Application.version;
            SaveSystem save = SaveSystem.Instance;
            bool started = save != null && save.Loaded != null;
            if (started) Do("Continue", StageClock.Instance.Describe(save.Loaded.checkpointOrder), Close);
            Do("New evening", T(save != null && save.Held ? SaveSystem.HeldNote : "New Year's Eve in Tashkent, 7:00 PM"), () =>
            {
                if (started) AskNewEvening(); else Close();
            });
            Common();
        }

        private void PausePage()
        {
            SetHeading("Paused");
            Do("Resume", StageClock.Instance.Describe(CheckpointManager.Instance.Current.Order), Close);
            bool toCheckpoint = CheckpointManager.Instance.HasNext;
            if (!Cutscene.Playing && (toCheckpoint || Finale.Instance != null && Finale.Instance.CanSkip))
            {
                string where = toCheckpoint ? "On to the next checkpoint" : "Straight to the star, on the twelfth chime";
                string note = toCheckpoint ? "On to the next checkpoint. The story goes on as usual." : "Straight to the star, on the twelfth chime. The story goes on as usual.";
                Do("Skip this climb", T(note), () =>
                    Ask("Skip this climb?", where, () => { Close(); StartCoroutine(SkipClimb()); }));
            }
            Do("New evening", T("Start again at 7:00 PM"), AskNewEvening);
            Common();
        }

        private void Common()
        {
            Do("Photo album", Words.Format("Grandma's album: {0} of {1} memories", FoundMemories(), MemoryOrnament.All.Count), () => Show(Page.Album));
            Do("Settings", T("Language, sound, picture, keys, and help with the climb"), () => Show(Page.Settings));
            if (root == Page.Title) Do("Credits", T("Who made this game"), () => Show(Page.Credits));
            Do("Quit", T("The game is saved at every checkpoint."), Quit);
        }

        private void SettingsPage()
        {
            SetHeading("Settings");
            GameSettings.Data s = GameSettings.Current;
            int steps = tuning.volumeSteps;
            // Readable in every language: whoever is in the wrong one must find the way back.
            Choose("Language / Til / Язык", "", Words.Languages.Length, () => Array.IndexOf(Words.Languages, Words.Language), i => s.language = Words.Languages[i], i => Words.LanguageNames[i]);
            Choose("Volume", "", steps + 1, () => Mathf.RoundToInt(s.volume * steps), i => s.volume = i / (float)steps, i => Percent(i / (float)steps));
            Choose("Subtitles", T("The size of spoken lines"), tuning.subtitleSize, () => s.subtitleSize, v => s.subtitleSize = v);
            int speeds = Mathf.RoundToInt((tuning.lookSpeedMax - tuning.lookSpeedMin) / tuning.lookSpeedStep) + 1;
            Choose("Look speed", T("Mouse and right stick"), speeds, () => Mathf.RoundToInt((s.lookSpeed - tuning.lookSpeedMin) / tuning.lookSpeedStep),
                i => s.lookSpeed = LookSpeed(i), i => Percent(LookSpeed(i)));
            Switch("Look up and down", "", () => s.lookUpDownReversed, on => s.lookUpDownReversed = on, "Normal", "Reversed");
            Do("Picture", T("Quality, full screen, brightness"), () => Show(Page.Picture));
            Do("Keys", T("Change keys and gamepad buttons"), () => Show(Page.Keys));
            Do("Help with the climb", T("Make the evening gentler. The story stays the same."), () => Show(Page.Assists));
            Do("Back", "", Back);
        }

        private float LookSpeed(int step) => tuning.lookSpeedMin + step * tuning.lookSpeedStep;

        private void PicturePage()
        {
            SetHeading("Picture");
            PictureSettings.Data p = PictureSettings.Current;
            string[] levels = PictureSettings.Levels;
            void Use() { PictureSettings.Apply(); RefreshRows(); } // the quality changes other rows, too
            Choose("Quality", T("If the picture is not smooth, choose a lower one"), levels.Length, () => Array.IndexOf(levels, p.quality), i => PictureSettings.Choose(levels[i]), i => T(levels[i]), Use);
            // In the Editor both would only change the Game view.
            if (!Application.isEditor)
            {
                Switch("Full screen", "", () => Screen.fullScreen, PictureSettings.FullScreen, "Off", "On", Use);
                // Read again and again: Unity changes the size only at the end of a frame.
                Add(rowTemplate, "Picture size", "", () => Show(Page.Size), null, () => $"{Screen.width} \u00d7 {Screen.height}");
            }
            const float least = 0.5f, step = 0.1f;
            Choose("Sharpness", T("Less is faster"), 6, () => Mathf.RoundToInt((p.sharpness - least) / step), i => p.sharpness = least + i * step, i => Percent(least + i * step), Use);
            Switch("VSync", T("Keeps step with the screen, so the picture doesn't tear"), () => p.vSync, on => p.vSync = on, "Off", "On", Use);
            int[] limits = PictureSettings.FrameLimits;
            Choose("Frame limit", T("Pictures per second. It counts only when VSync is off"), limits.Length, () => Array.IndexOf(limits, p.frameLimit), i => p.frameLimit = limits[i], i => limits[i] > 0 ? limits[i].ToString() : T("None"), Use);
            Switch("Background blur", T("The room behind Momiq goes soft"), () => p.blur, on => p.blur = on, "Off", "On", Use);
            Switch("Film grain", "", () => p.grain, on => p.grain = on, "Off", "On", Use);
            MenuTuning.Level[] light = tuning.brightness;
            Choose("Brightness", T("From 10 PM the room is dark. That is how it should be, but you should still see Momiq"), light.Length, () => Nearest(light, p.brightness), i => p.brightness = light[i].value, i => T(light[i].name), Use);
            Do("Back", "", Back);
            foreach (MenuRow row in rows) row.SetHeight(keyRowHeight);
        }

        private void SizePage()
        {
            SetHeading("Picture size");
            foreach (Vector2Int size in PictureSettings.Sizes())
            {
                Vector2Int to = size;
                Do($"{to.x} \u00d7 {to.y}", "", () => TrySize(to));
            }
            Do("Back", "", Back);
            foreach (MenuRow row in rows) row.SetHeight(keyRowHeight);
        }

        // A size the screen can't show would leave a black picture and no way back: so it goes back by itself.
        private void TrySize(Vector2Int to)
        {
            var before = new Vector2Int(Screen.width, Screen.height);
            if (to == before) { Show(Page.Picture); return; }
            Screen.SetResolution(to.x, to.y, Screen.fullScreenMode);
            Coroutine waiting = null;
            void Undo()
            {
                StopCoroutine(waiting);
                Screen.SetResolution(before.x, before.y, Screen.fullScreenMode);
                Show(Page.Picture);
            }
            Ask("Keep this size?", "", () => { StopCoroutine(waiting); Show(Page.Picture); }, Undo);
            waiting = StartCoroutine(CountDown(tuning.sizeQuestionTime, "The old size comes back in {0} s", Undo));
        }

        private IEnumerator CountDown(float seconds, string note, Action end)
        {
            for (float until = Time.unscaledTime + seconds; Time.unscaledTime < until;)
            {
                noteText.text = Words.Format(note, Mathf.CeilToInt(until - Time.unscaledTime));
                yield return null;
            }
            end();
        }

        private void CreditsPage()
        {
            SetHeading("Credits");
            credits.text = CreditsText.Write(ColorUtility.ToHtmlStringRGB(noteText.color));
            Do("Back", "", Back);
        }

        private void AssistsPage()
        {
            SetHeading("Help with the climb");
            GameSettings.Data s = GameSettings.Current;
            Choose("Suspicion", T("How fast people get suspicious when they see Momiq move"), tuning.suspicion, () => s.suspicion, v => s.suspicion = v);
            Choose("Losing grip", T("How fast Momiq's hands get tired"), tuning.gripLoss, () => s.gripLoss, v => s.gripLoss = v);
            Switch("Freeze", T("Hold the key, or press it once to freeze and once more to move"), () => s.freezeByPress, on => s.freezeByPress = on, "Hold", "Press");
            Do("Back", T("Too hard anyway? \"Skip this climb\" is in the pause menu."), Back);
        }

        private void KeysPage()
        {
            SetHeading("Keys");
            Switch("Controls", T("Left and right: the other list"), () => gamepadKeys, on => { gamepadKeys = on; Show(Page.Keys); }, "Keyboard and mouse", "Gamepad");
            foreach (KeyBindings.Key key in input.Keys.List(gamepadKeys))
                Add(rowTemplate, key.Name, T("Press to change"), () => StartCoroutine(ChangeKey(key)), null, () => input.Keys.Shown(key));
            Do("Back to normal", T("All keys and buttons as they were"), () => { input.Keys.Reset(); RefreshRows(); });
            Do("Back", "", Back);
            foreach (MenuRow row in rows) row.SetHeight(keyRowHeight);
        }

        private IEnumerator ChangeKey(KeyBindings.Key key)
        {
            group.interactable = false; // the new key must not also press a row
            noteText.text = Words.Format(gamepadKeys ? "{0}: press the new button ({1} or Esc: cancel)" : "{0}: press the new key ({1} or Esc: cancel)",
                T(key.Name), input.Keys.Hint("Pause", true));
            yield return input.Keys.Change(key, gamepadKeys);
            yield return null; // letting go of the mouse is a click, too
            group.interactable = true;
            RefreshRows();
            int row = rows.FindIndex(r => r.name == key.Name);
            Light(row);
            if (row >= 0) noteText.text = rows[row].Note;
        }

        private void AlbumPage()
        {
            SetHeading("Grandma's photo album");
            var memories = new List<MemoryOrnament>(MemoryOrnament.All);
            memories.Sort((a, b) => a.Story.year.CompareTo(b.Story.year));
            foreach (MemoryOrnament memory in memories)
            {
                MemoryStory story = memory.Story;
                if (memory.Found) Add(photoTemplate, story.year.ToString(), T(story.title), () => StartCoroutine(Replay(story)), null, null).ShowPrint(story.picture, story.paper, tuning.albumYearSize);
                else Add(photoTemplate, "?", T(story.hint), null, null, null);
            }
            Do("Back", "", Back);
        }

        private IEnumerator Replay(MemoryStory story)
        {
            int lit = litRow[page];
            group.interactable = false;
            memoryCard.Open(story, memoryTuning, null);
            hud.enabled = true; // the card is part of the HUD
            canvas.enabled = false;
            while (MemoryCardUI.IsOpen) yield return null;
            hud.enabled = false;
            canvas.enabled = true;
            group.interactable = true;
            Light(lit);
        }

        private void AskNewEvening() => Ask("Start again at 7:00 PM?", "The memories you found stay in the album.", () =>
        {
            if (!SaveSystem.Instance.StartNewEvening())
            {
                noteText.text = T(SaveSystem.SaveProblem);
                return;
            }
            SkipTitle = true;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        });

        private static IEnumerator SkipClimb()
        {
            CheckpointManager manager = CheckpointManager.Instance;
            while (manager.Respawning) yield return null; // just caught: the screen is black
            GameEvents.RaiseAssistUsed("skip_this_climb");
            if (!manager.SkipToNextCheckpoint() && Finale.Instance != null) Finale.Instance.SkipToTheStar();
        }

        private void Ask(string question, string yesNote, Action yes, Action no = null)
        {
            askText = question;
            askNote = yesNote;
            askYes = yes;
            askNo = no;
            Show(Page.Question);
        }

        private void QuestionPage()
        {
            SetHeading(askText);
            Do("No", "", Back);
            Do("Yes", T(askNote), () => askYes());
        }

        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ---------------- Rows ----------------
        // "text" is always English, notes and the names of the choices are already in the player's language.

        private static string T(string english) => Words.Get(english);

        private void SetHeading(string english)
        {
            Heading = english;
            heading.text = T(english);
        }

        private void Do(string text, string note, Action click) => Add(rowTemplate, text, note, click, null, null);

        private void Switch(string text, string note, Func<bool> get, Action<bool> set, string off, string on, Action apply = null) =>
            Choose(text, note, 2, () => get() ? 1 : 0, i => set(i == 1), i => T(i == 1 ? on : off), apply);

        private void Choose(string text, string note, MenuTuning.Level[] levels, Func<float> get, Action<float> set) =>
            Choose(text, note, levels.Length, () => Nearest(levels, get()), i => set(levels[i].value), i => T(levels[i].name));

        // "apply" uses and saves the choice; most of them belong to the GameSettings.
        private void Choose(string text, string note, int count, Func<int> get, Action<int> set, Func<int, string> name, Action apply = null)
        {
            void Step(int direction, bool startAgain)
            {
                int now = Mathf.Clamp(get(), 0, count - 1), next = now + direction;
                next = startAgain ? (next + count) % count : Mathf.Clamp(next, 0, count - 1);
                if (next == now) return;
                set(next);
                if (apply != null) apply(); else GameSettings.Apply();
            }
            Add(rowTemplate, text, note, null, Step, () => name(Mathf.Clamp(get(), 0, count - 1)));
        }

        private MenuRow Add(MenuRow template, string text, string note, Action click, Action<int, bool> step, Func<string> read)
        {
            MenuRow row = Instantiate(template, template.transform.parent);
            row.name = text;
            row.gameObject.SetActive(true);
            row.Fill(T(text), note, click, step, read, HandleLit, Back);
            rows.Add(row);
            return row;
        }

        private void HandleLit(MenuRow row)
        {
            litRow[page] = Mathf.Max(0, rows.IndexOf(row));
            noteText.text = row.Note;
        }

        private void RefreshRows() { foreach (MenuRow row in rows) row.Refresh(); }

        private static int Nearest(MenuTuning.Level[] levels, float value)
        {
            int best = 0;
            for (int i = 1; i < levels.Length; i++)
                if (Mathf.Abs(levels[i].value - value) < Mathf.Abs(levels[best].value - value)) best = i;
            return best;
        }

        private static string Percent(float part) => Mathf.RoundToInt(part * 100f) + "%";

        private static int FoundMemories()
        {
            int found = 0;
            foreach (MemoryOrnament memory in MemoryOrnament.All) if (memory.Found) found++;
            return found;
        }
    }
}
