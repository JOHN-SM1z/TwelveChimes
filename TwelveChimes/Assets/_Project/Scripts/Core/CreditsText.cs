using System.Text;

namespace TwelveChimes.Core
{
    /// <summary>
    /// Who made the game, and what is in it that others made. The page "Credits" in the menu shows it. The names stay as
    /// they are in every language; everything else is in the table of translations.
    /// </summary>
    public static class CreditsText
    {
        /// <summary>A line of the page: what somebody did, and who. An empty "who" is a sentence of its own.</summary>
        public readonly struct Line
        {
            public readonly string what, who;
            public Line(string what, string who) { this.what = what; this.who = who; }
        }

        public static readonly Line[] Lines =
        {
            new Line("Idea, design and character", "Abduraim Rahmonqulov"),
            new Line("Development", "Jahonshoh Qo\u02bbshaboyev, Abduraim Rahmonqulov"),
            new Line("Program, shapes, sounds, texts and translations made with the help of AI", "Claude (Anthropic), Codex (OpenAI)"),
            new Line("Momiq's movements", "Mixamo (Adobe)"),
            new Line("Letters", "Lora \u00a9 The Lora Project Authors, SIL Open Font License 1.1"),
            new Line("Made with Unity", "Unity is a trademark of Unity Technologies."),
            new Line("Thank you for playing.", ""),
        };

        /// <summary>The whole page, in the player's language. <paramref name="soft"/>: the colour of "what", as RRGGBB.</summary>
        public static string Write(string soft)
        {
            var page = new StringBuilder();
            foreach (Line line in Lines)
            {
                if (page.Length > 0) page.Append("\n<size=10>\n</size>"); // a little room between two entries
                if (line.who == "") page.Append("<i>").Append(Words.Get(line.what)).Append("</i>");
                else page.Append("<color=#").Append(soft).Append('>').Append(Words.Get(line.what)).Append("</color>\n").Append(line.who);
            }
            return page.ToString();
        }
    }
}
