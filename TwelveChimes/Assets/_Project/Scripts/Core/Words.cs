using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace TwelveChimes.Core
{
    /// <summary>
    /// Everything the player reads, in English, Uzbek or Russian. The game itself speaks English (story files, code, logs);
    /// a text is looked up here at the moment it is written on the screen. The table is
    /// StreamingAssets/Languages/texts.csv. A text that is missing there is simply shown in English.
    /// </summary>
    public static class Words
    {
        public const string English = "en";
        /// <summary>As they are kept in settings.json, and what each language calls itself.</summary>
        public static readonly string[] Languages = { English, "uz", "ru" };
        public static readonly string[] LanguageNames = { "English", "O\u02bbzbekcha", "Русский" };
        // The heads of the columns in the table, in the same order.
        public static readonly string[] Columns = { "english", "uzbek", "russian" };

        private const string FileName = "texts.csv";

        public static string Language { get; private set; } = English;

        /// <summary>Another language was chosen: write everything that is on the screen again.</summary>
        public static event Action Changed;

        private static readonly Dictionary<string, string> table = new Dictionary<string, string>();
        private static readonly HashSet<string> reported = new HashSet<string>();

        /// <summary>The table that belongs to the game.</summary>
        public static string FilePath => Path.Combine(Application.streamingAssetsPath, "Languages", FileName);
        // For somebody who corrects translations without Unity: a copy next to settings.json is used instead.
        private static string OwnFilePath => Path.Combine(Application.persistentDataPath, FileName);

        /// <summary>Before the first scene. Empty = nobody has chosen yet: the computer's language, if we speak it.</summary>
        public static void Begin(string language)
        {
            Changed = null;
            reported.Clear();
            Language = Array.IndexOf(Languages, language) >= 0 ? language : ComputerLanguage();
            Load();
        }

        public static void Use(string language)
        {
            if (language == Language || Array.IndexOf(Languages, language) < 0) return;
            Language = language;
            Load();
            Changed?.Invoke();
        }

        /// <summary>The text in the player's language. <paramref name="mayBeMissing"/>: names of keys, which we can't all know.</summary>
        public static string Get(string english, bool mayBeMissing = false)
        {
            if (string.IsNullOrEmpty(english) || Language == English) return english;
            if (table.TryGetValue(english, out string found)) return found;
            if (!mayBeMissing && Debug.isDebugBuild && NeedsTranslation(english) && reported.Add(english))
                Debug.LogWarning($"Words: \"{english}\" has no {Language} text in {FileName}.");
            return english;
        }

        /// <summary>A text with {0}, {1} ... in it. The other language may put them in another order.</summary>
        public static string Format(string english, params object[] values)
        {
            string text = Get(english);
            if (text != english)
            {
                try { return string.Format(text, values); }
                catch (FormatException) { Debug.LogWarning($"Words: the {{0}} in the {Language} text for \"{english}\" are wrong, so it is shown in English."); }
            }
            return string.Format(english, values);
        }

        /// <summary>19, 0 → "7:00 PM", or "19:00" in Uzbek and Russian.</summary>
        public static string Time(int hour, int minute) => Language == English ? StageClock.FormatTime(hour, minute) : $"{hour:00}:{minute:00}";

        /// <summary>False for a year, a percentage, or a pattern that has only signs besides its {0}.</summary>
        public static bool NeedsTranslation(string english)
        {
            bool inside = false;
            foreach (char c in english)
            {
                if (c == '{') inside = true;
                else if (c == '}') inside = false;
                else if (!inside && char.IsLetter(c)) return true;
            }
            return false;
        }

        private static string ComputerLanguage()
        {
            if (Application.systemLanguage == SystemLanguage.Russian) return "ru";
            foreach (CultureInfo culture in new[] { CultureInfo.CurrentUICulture, CultureInfo.CurrentCulture }) // Unity itself doesn't know Uzbek
                if (culture.TwoLetterISOLanguageName == "uz") return "uz";
            return English;
        }

        private static void Load()
        {
            table.Clear();
            if (Language == English) return;
            string path = File.Exists(OwnFilePath) ? OwnFilePath : FilePath;
            try
            {
                List<string[]> rows = ReadTable(File.ReadAllText(path));
                int from = ColumnOf(rows, Columns[0]), to = ColumnOf(rows, Columns[Array.IndexOf(Languages, Language)]);
                for (int i = 1; i < rows.Count; i++)
                    if (rows[i].Length > Mathf.Max(from, to) && rows[i][from] != "" && !string.IsNullOrWhiteSpace(rows[i][to])) table[rows[i][from]] = rows[i][to];
            }
            catch (Exception e) { Debug.LogWarning($"Words: {path} can't be read, so the game stays English. {e.Message}"); }
        }

        /// <summary>Which column has this head. An error if there is none.</summary>
        public static int ColumnOf(List<string[]> rows, string head)
        {
            int column = rows.Count == 0 ? -1 : Array.FindIndex(rows[0], cell => cell.Trim().ToLowerInvariant() == head);
            return column >= 0 ? column : throw new FormatException($"There is no column \"{head}\".");
        }

        /// <summary>Reads a table with commas, semicolons or tabs (spreadsheets differ). A line break inside a text is written \n.</summary>
        public static List<string[]> ReadTable(string text)
        {
            text = text.TrimStart('\ufeff');
            string head = text.Split('\n')[0];
            char between = head.Contains('\t') ? '\t' : head.Contains(';') ? ';' : ',';
            var rows = new List<string[]>();
            var row = new List<string>();
            var cell = new StringBuilder();
            bool quoted = false;
            void EndCell() { row.Add(cell.ToString().Replace("\\n", "\n")); cell.Clear(); }
            void EndRow()
            {
                EndCell();
                if (row.Count > 1 || row[0] != "") rows.Add(row.ToArray());
                row.Clear();
            }
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (quoted)
                {
                    if (c != '"') cell.Append(c);
                    else if (i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; } // two quotes = one that is meant
                    else quoted = false;
                }
                else if (c == '"') quoted = true;
                else if (c == between) EndCell();
                else if (c == '\n') EndRow();
                else if (c != '\r') cell.Append(c);
            }
            if (cell.Length > 0 || row.Count > 0) EndRow();
            return rows;
        }
    }
}
