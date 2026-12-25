using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>
    /// The texts of endings, deaths and holodisks in the forms the game reads. A text of the narrator is a file with "1:words" on every line. A
    /// holodisk is a row of messages in pipboy.msg, one for each line on the screen, with signs for an empty line and for the end.
    /// </summary>
    public static class StoryTexts
    {
        public const string DiskEnd = "**END-DISK**", DiskGap = "**END-PAR**";
        /// <summary>How many lines the Pip-Boy shows on a page.</summary>
        public const int DiskPage = 35;
        /// <summary>The Pip-Boy has room for 374 dots in a line, and does not break one that is longer.</summary>
        private const int DiskWidth = 350;
        /// <summary>The game reads at most 255 letters of a line.</summary>
        private const int LongestLine = 200;

        /// <summary>The words of a narrator file, a line for each of its lines. Lines without a colon are not shown by the game.</summary>
        public static string ReadNarrator(byte[] file)
        {
            if (file == null) return "";
            string[] lines = GameText.Read(file).Replace("\r", "").Split('\n');
            return string.Join("\n", lines.Where(l => l.IndexOf(':') >= 0).Select(l => l.Substring(l.IndexOf(':') + 1).Trim()));
        }

        /// <summary>Each line of an ending is shown on its own, so a long one is cut between two words.</summary>
        public static List<string> SlideLines(string words)
        {
            var list = new List<string>();
            foreach (string line in Rows(words).Where(l => l.Trim().Length > 0)) list.AddRange(Wrap(line.Trim(), s => s.Length <= LongestLine));
            return list;
        }

        /// <summary>The number has one digit: the game takes exactly one letter away before the colon in the text of a death.</summary>
        public static byte[] WriteNarrator(string words, string where)
        {
            var sb = new StringBuilder();
            int n = 0;
            foreach (string line in SlideLines(words)) sb.Append(n++ % 10).Append(':').Append(line).Append("\r\n");
            return GameText.Bytes(GameText.Plain(sb.ToString(), where));
        }

        /// <summary>
        /// The room the text of a death takes in the game, with the zero at its end. The game has a fixed place for it and does not look whether it
        /// fits.
        /// </summary>
        public static int DeathBytes(string words) { return WriteNarrator(words, "the text of a death").Length + 1; }

        /// <summary>The words of a holodisk that starts at a message, or null when it has no end. count is how many messages it takes, with the end.</summary>
        public static string ReadDisk(DialogueDocument texts, int first, out int count)
        {
            var byId = new Dictionary<int, string>();
            foreach (DialogueEntry e in texts.Entries) byId[e.Id] = e.Text;
            var lines = new List<string>();
            for (count = 0; count < 500; count++)
            {
                if (!byId.TryGetValue(first + count, out string text)) return null;
                if (text.Trim() == DiskEnd) { count++; return string.Join("\n", lines); }
                lines.Add(text.Trim() == DiskGap ? "" : text.TrimEnd());
            }
            return null;
        }

        /// <summary>The messages of a holodisk, without the end.</summary>
        public static List<string> DiskLines(string words)
        {
            var list = new List<string>();
            foreach (string line in Rows(words.TrimEnd()))
                if (line.Trim().Length == 0) list.Add(DiskGap); else list.AddRange(Wrap(line.TrimEnd(), s => DialogueFit.Width(s) <= DiskWidth));
            return list;
        }

        private static string[] Rows(string words) { return (words ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'); }

        /// <summary>Breaks a line between words until every part fits. A word that is too long on its own stays whole.</summary>
        private static IEnumerable<string> Wrap(string line, Func<string, bool> fits)
        {
            while (!fits(line))
            {
                int cut = -1;
                for (int i = line.IndexOf(' ', Leading(line)); i > 0 && (cut < 0 || fits(line.Substring(0, i))); i = line.IndexOf(' ', i + 1)) cut = i;
                if (cut < 0) break;
                yield return line.Substring(0, cut).TrimEnd();
                line = line.Substring(cut).TrimStart();
            }
            yield return line;
        }

        private static int Leading(string s) { return s.Length - s.TrimStart().Length; }
    }
}
