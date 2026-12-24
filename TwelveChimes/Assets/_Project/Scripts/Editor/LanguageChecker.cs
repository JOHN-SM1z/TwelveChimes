using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using TwelveChimes.Core;
using TwelveChimes.UI;
using TwelveChimes.Watchers;
using TwelveChimes.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace TwelveChimes.EditorTools
{
    /// <summary>
    /// Compares every English text of the game with the table of translations (StreamingAssets/Languages/texts.csv):
    /// what is missing, what nobody uses any more, wrong {0}, letters the font doesn't know, lines too long for their place.
    /// An English sentence is the key to its translations, so correcting one loses them: run this before every release.
    /// Menu: Tools > Twelve Chimes > Check Translations (with the Stage 1 scene open).
    /// </summary>
    public static class LanguageChecker
    {
        [MenuItem("Tools/Twelve Chimes/Check Translations")]
        private static void RunFromMenu()
        {
            string report = Run();
            Debug.Log(report);
            EditorUtility.DisplayDialog("Translations", report.Length < 1500 ? report : report.Substring(0, 1500) + "\n... (all of it is in the Console)", "OK");
        }

        // A text on the screen, where it comes from, and the place it has to fit into (null: grows with it, or is looked at in the menu).
        private class Entry { public string from; public Text place; }

        public static string Run()
        {
            List<string[]> rows;
            try { rows = Words.ReadTable(File.ReadAllText(Words.FilePath)); }
            catch (IOException e) { return "The table can't be read: " + e.Message; }
            Dictionary<string, Entry> used = Collect(out string trouble);
            if (trouble != null) return trouble;

            var problems = new StringBuilder();
            int count = 0;
            void Problem(string what) { problems.AppendLine("- " + what); count++; }

            int english = Words.ColumnOf(rows, Words.Columns[0]);
            var table = new Dictionary<string, string[]>();
            foreach (string[] row in rows.Skip(1))
            {
                if (row.Length <= english || row[english] == "") continue;
                if (table.ContainsKey(row[english])) Problem($"twice in the table: {Short(row[english])}");
                table[row[english]] = row;
            }
            foreach (var text in used)
                if (!table.ContainsKey(text.Key)) Problem($"not in the table: {Short(text.Key)} ({text.Value.from})");
            string source = string.Join("\n", Directory.GetFiles(Application.dataPath + "/_Project/Scripts", "*.cs", SearchOption.AllDirectories).Select(File.ReadAllText));
            foreach (string[] row in table.Values)
                if (!used.ContainsKey(row[english]) && !IsKeyName(row) && !source.Contains("\"" + Escape(row[english]) + "\"")) Problem($"nobody uses it any more: {Short(row[english])}");

            var summary = new StringBuilder();
            for (int l = 1; l < Words.Languages.Length; l++)
            {
                int column = Words.ColumnOf(rows, Words.Columns[l]), done = 0, checkedRows = 0;
                int checkedBy = System.Array.FindIndex(rows[0], h => h.StartsWith(Words.Columns[l] + " checked"));
                foreach (var text in table)
                {
                    string translated = column < text.Value.Length ? text.Value[column] : "";
                    if (string.IsNullOrWhiteSpace(translated)) { Problem($"no {Words.Columns[l]} text: {Short(text.Key)}"); continue; }
                    done++;
                    if (checkedBy >= 0 && checkedBy < text.Value.Length && !string.IsNullOrWhiteSpace(text.Value[checkedBy])) checkedRows++;
                    if (Holes(text.Key) != Holes(translated)) Problem($"{Words.Columns[l]}: other {{0}} than in English: {Short(text.Key)}");
                    if (used.TryGetValue(text.Key, out Entry entry) && entry.place != null) CheckPlace(entry.place, translated, Words.Columns[l], Problem);
                }
                summary.AppendLine($"{Words.LanguageNames[l]}: {done} of {table.Count} texts, {checkedRows} of them checked by a person.");
            }
            Font font = Object.FindObjectsByType<SubtitleUI>(FindObjectsInactive.Include, FindObjectsSortMode.None).First().GetComponent<Text>().font;
            string unknown = new string(table.Values.SelectMany(r => r.Skip(english).Take(Words.Languages.Length)).SelectMany(t => t).Distinct().Where(c => c > ' ' && !font.HasCharacter(c)).ToArray());
            if (unknown != "") Problem("letters the font doesn't know: " + unknown);
            return (count == 0 ? "All translations are in order.\n" : $"{count} things to look at:\n{problems}") + summary;
        }

        // ---------------- Which texts there are ----------------

        private static Dictionary<string, Entry> Collect(out string trouble)
        {
            var found = new Dictionary<string, Entry>();
            void Add(string text, string from, Text place = null)
            {
                if (!string.IsNullOrWhiteSpace(text) && Words.NeedsTranslation(text) && !found.ContainsKey(text)) found[text] = new Entry { from = from, place = place };
            }

            trouble = null;
            var clock = Find<StageClock>();
            var message = Find<HudMessageUI>();
            var hints = Find<ControlHintsUI>();
            var story = Find<StoryScreenUI>();
            var menu = Find<MenuUI>();
            if (clock == null || message == null || hints == null || story == null || menu == null)
            {
                trouble = "Open the scene Stage1_UnderTree first (Tools > Twelve Chimes > Build Stage 1 Grey Box).";
                return found;
            }

            foreach (var dialogue in Assets<StoryDialogue>())
            {
                foreach (StoryDialogue.Line line in dialogue.lines) { Add(line.speaker, dialogue.name); Add(line.text, dialogue.name); }
                if (dialogue is MemoryStory memory) { Add(memory.title, memory.name); Add(memory.hint, memory.name, Place(menu, "noteText")); }
            }
            foreach (var dialogue in Assets<OrnamentDialogue>())
            {
                Add(dialogue.speaker, dialogue.name);
                foreach (string line in dialogue.lines) Add(line, dialogue.name);
            }
            foreach (var tuning in Assets<MenuTuning>())
                foreach (MenuTuning.Level level in tuning.suspicion.Concat(tuning.gripLoss).Concat(tuning.subtitleSize).Concat(tuning.brightness)) Add(level.name, tuning.name);
            foreach (string level in PictureSettings.Levels) Add(level, "PictureSettings");
            foreach (CreditsText.Line line in CreditsText.Lines) Add(line.what, "CreditsText"); // names stay as they are
            foreach (Watcher watcher in Object.FindObjectsByType<Watcher>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Add(watcher.DisplayName, "Watcher");

            // The texts that stand in the fields of a component.
            foreach (string text in Fields(clock, "stages")) Add(text, "StageClock");
            foreach (string text in Fields(message, null)) Add(text, "HudMessageUI", Place(message, "text"));
            foreach (string text in Fields(hints, null)) Add(text, "ControlHintsUI", Place(hints, "text"));
            foreach (string text in Fields(Find<MemoryCardUI>(), null)) Add(text, "MemoryCardUI", Place(Find<MemoryCardUI>(), "hintText"));
            foreach (string text in Fields(Find<OpeningWish>(), null)) Add(text, "OpeningWish", Place(story, "smallText"));
            foreach (string text in Fields(Find<Ending>(), null)) if (text != Application.productName && text != "Twelve Chimes") Add(text, "Ending", Place(story, "smallText"));

            // And those that are written in the code, wherever it calls one of these.
            var calls = new Regex(@"\b(T|Do|Ask|Switch|Choose|CountDown|SetHeading|Words\.Get|Words\.Format)\(");
            var notText = new Regex(@"\b(Part|Hint)\([^()]*\)"); // names of actions
            var literal = new Regex("(?<!\\$)\"((?:[^\"\\\\]|\\\\.)*)\""); // not one that is put together ($"...")
            foreach (string path in Directory.GetFiles(Application.dataPath + "/_Project/Scripts/UI", "*.cs").Concat(new[] { Application.dataPath + "/_Project/Scripts/Core/Ending.cs" }))
                foreach (string line in File.ReadAllLines(path))
                    if (calls.IsMatch(line) || line.Contains("string where =") || line.Contains("string note ="))
                        foreach (Match m in literal.Matches(notText.Replace(line, "")))
                            if (m.Groups[1].Value != "Twelve Chimes") Add(Regex.Unescape(m.Groups[1].Value), Path.GetFileName(path), line.Contains("string note =") ? Place(menu, "noteText") : null);
            return found;
        }

        private static T Find<T>() where T : Object => Object.FindAnyObjectByType<T>(FindObjectsInactive.Include);

        private static IEnumerable<T> Assets<T>() where T : Object =>
            AssetDatabase.FindAssets("t:" + typeof(T).Name).Select(guid => AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid)));

        private static Text Place(Object owner, string field) => new SerializedObject(owner).FindProperty(field).objectReferenceValue as Text;

        // Every written text in a component (or in one of its fields). Names of objects don't count.
        private static IEnumerable<string> Fields(Object owner, string inside)
        {
            if (owner == null) yield break;
            SerializedProperty property = new SerializedObject(owner).GetIterator();
            while (property.NextVisible(true))
                if (property.propertyType == SerializedPropertyType.String && (inside == null || property.propertyPath.StartsWith(inside)))
                    yield return property.stringValue;
        }

        // Names of keys come from the Input System, and "second key" is put together in KeyBindings.
        private static bool IsKeyName(string[] row) => row[0].StartsWith("Name of a") || row[0] == "Menu, keys";

        // ---------------- Does it fit? ----------------

        private const string LongKey = "Left Shift"; // what usually stands in a {0}

        private static void CheckPlace(Text place, string text, string language, System.Action<string> problem)
        {
            string filled = Regex.Replace(text, @"\{\d\}", m => m.Value == "{8}" ? "x" : LongKey);
            Vector2 room = place.rectTransform.rect.size;
            var settings = new TextGenerationSettings
            {
                font = place.font, fontSize = place.fontSize, fontStyle = place.fontStyle, lineSpacing = 1f, richText = true, scaleFactor = 1f, color = Color.white,
                textAnchor = TextAnchor.MiddleLeft, horizontalOverflow = HorizontalWrapMode.Overflow, verticalOverflow = VerticalWrapMode.Overflow, generationExtents = room, pivot = Vector2.zero
            };
            var ruler = new TextGenerator();
            foreach (string line in filled.Split('\n'))
            {
                float width = ruler.GetPreferredWidth(line, settings);
                if (width > room.x) problem($"{language}: too long by {width - room.x:0} for {place.name}: {Short(line)}");
            }
        }

        private static string Holes(string text) => string.Join(" ", Regex.Matches(text, @"\{\d\}").Cast<Match>().Select(m => m.Value).Distinct().OrderBy(v => v));

        private static string Escape(string text) => text.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n");

        private static string Short(string text)
        {
            text = text.Replace("\n", " / ");
            return text.Length <= 90 ? text : text.Substring(0, 90) + "...";
        }
    }
}
