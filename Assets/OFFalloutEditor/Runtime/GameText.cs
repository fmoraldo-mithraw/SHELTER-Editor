using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>
    /// The letters of the game's text files. The game keeps one byte for a letter and draws it with its own font, so many letters that can be
    /// typed are not there. Those get a plain form (a curly quote becomes a straight one), and a letter without one is refused: a text must
    /// never change without a word.
    /// </summary>
    public static class GameText
    {
        private static readonly Dictionary<char, string> PlainForms = new Dictionary<char, string>
        {
            ['\u2018'] = "'", ['\u2019'] = "'", ['\u201A'] = "'", ['\u201B'] = "'", ['\u2032'] = "'", ['\u02BC'] = "'",
            ['\u201C'] = "\"", ['\u201D'] = "\"", ['\u201E'] = "\"", ['\u201F'] = "\"", ['\u2033'] = "\"", ['\u00AB'] = "\"", ['\u00BB'] = "\"",
            ['\u2039'] = "'", ['\u203A'] = "'", ['\u2010'] = "-", ['\u2011'] = "-", ['\u2012'] = "-", ['\u2013'] = "-", ['\u2014'] = "-", ['\u2015'] = "-",
            ['\u2212'] = "-", ['\u2026'] = "...", ['\u2022'] = "*", ['\u2122'] = "(TM)", ['\u0152'] = "OE", ['\u0153'] = "oe", ['\u00C6'] = "AE", ['\u00E6'] = "ae",
            ['\u00DF'] = "ss", ['\u00D8'] = "O", ['\u00F8'] = "o", ['\u0141'] = "L", ['\u0142'] = "l", ['\u0110'] = "D", ['\u0111'] = "d", ['\u0131'] = "i",
            ['\u00A0'] = " ", ['\u2002'] = " ", ['\u2003'] = " ", ['\u2009'] = " ", ['\u202F'] = " ", ['\u200B'] = "", ['\uFEFF'] = "",
            ['\uFB01'] = "fi", ['\uFB02'] = "fl"
        };

        /// <summary>The letter of each byte from 128 on.</summary>
        private static string upper = LetterSets.Upper(LetterSet.Western);
        private static Dictionary<char, byte> bytes = Turned(upper);
        /// <summary>Whether the game's font draws a byte. Null when no font was read.</summary>
        private static bool[] drawn;

        /// <summary>The folder below text\\ that exported dialogues go into. The game's files know their own; see GameFileSystem.Language.</summary>
        public static string Folder { get; private set; } = GameFileSystem.English;

        /// <summary>The set of letters that texts are read and written with now.</summary>
        public static LetterSet Letters { get; private set; }

        public static void Use(LetterSet set, string folder = GameFileSystem.English)
        {
            Folder = folder;
            Letters = set;
            upper = LetterSets.Upper(set);
            bytes = Turned(upper);
        }

        private static Dictionary<char, byte> Turned(string letters)
        {
            var d = new Dictionary<char, byte>();
            for (int i = 0; i < letters.Length; i++) d[letters[i]] = (byte)(128 + i);
            return d;
        }

        /// <summary>Tells which bytes the game's font can draw; null forgets the font. Then only the usual letters of the page count.</summary>
        public static void UseFont(bool[] glyphs) { drawn = glyphs; }

        /// <summary>The byte of a letter, or -1.</summary>
        public static int ByteOf(char c)
        {
            if (c < 128) return c;
            return bytes.TryGetValue(c, out byte b) ? b : -1;
        }

        public static string Read(byte[] data)
        {
            if (data == null) return "";
            var letters = new char[data.Length];
            for (int i = 0; i < data.Length; i++) letters[i] = data[i] < 128 ? (char)data[i] : upper[data[i] - 128];
            return new string(letters);
        }

        public static bool CanWrite(string text) { return (text ?? "").All(c => ByteOf(c) >= 0); }

        /// <summary>The text as the game stores it. Give it plain text: a letter without a byte is refused.</summary>
        public static byte[] Bytes(string text)
        {
            var data = new byte[text.Length];
            for (int i = 0; i < text.Length; i++)
            {
                int b = ByteOf(text[i]);
                if (b < 0) throw new InvalidOperationException(NoLetter(text[i].ToString(), null));
                data[i] = (byte)b;
            }
            return data;
        }

        /// <summary>
        /// True when the game stores the letter and its font draws it. A letter it only stores can come from the game's own files, so it is never refused.
        /// </summary>
        private static bool Has(char c)
        {
            int b = ByteOf(c);
            if (b < 128) return b >= 0;
            // Without the font: the places from 128 to 159 hold signs in Western texts, and letters in the others.
            return drawn != null ? drawn[b] : b >= 0xA0 || Letters != LetterSet.Western && char.IsLetter(c);
        }

        /// <summary>The letters to write for one the game does not have: a plain sign, or the letter without its accent. Null when there is none.</summary>
        private static string PlainForm(char c)
        {
            if (PlainForms.TryGetValue(c, out string known) && known.All(Has)) return known;
            if (char.IsSurrogate(c)) return null;
            bool Letter(char x) { return CharUnicodeInfo.GetUnicodeCategory(x) != UnicodeCategory.NonSpacingMark; }
            string bare = new string(c.ToString().Normalize(NormalizationForm.FormD).Where(Letter).ToArray());
            return bare.Length > 0 && bare != c.ToString() && bare.All(Has) ? bare : null;
        }

        /// <summary>
        /// The text with a plain form for every letter the game does not have. With "where" (such as "message 100"), a letter without a plain form is
        /// refused; without it, that letter stays.
        /// </summary>
        public static string Plain(string text, string where = null)
        {
            if (string.IsNullOrEmpty(text) || text.All(Has)) return text ?? "";
            string missing = Missing(text);
            if (missing.Length > 0 && where != null) throw new InvalidOperationException(NoLetter(missing, where));
            return string.Concat(text.Select(c => Has(c) ? c.ToString() : PlainForm(c) ?? c.ToString()));
        }

        /// <summary>For the game's lists, which are read as Latin letters whatever the language is. Other letters become plain ones, or are refused.</summary>
        public static string Latin(string text)
        {
            if (text.All(c => c < 256)) return text;
            string missing = new string(text.Where(c => c > 255 && PlainForm(c) == null).Distinct().ToArray());
            if (missing.Length > 0) throw new InvalidOperationException(NoLetter(missing, null));
            return string.Concat(text.Select(c => c < 256 ? c.ToString() : PlainForm(c)));
        }

        /// <summary>The letters of the text that cannot be written in any form, each once.</summary>
        public static string Missing(string text)
        {
            return new string((text ?? "").Where(c => ByteOf(c) < 0 && PlainForm(c) == null).Distinct().ToArray());
        }

        /// <summary>What Plain changes in these texts, as "œ to oe, ’ to '". Empty when nothing changes.</summary>
        public static string Changes(IEnumerable<string> texts)
        {
            var said = new List<string>();
            foreach (char c in texts.SelectMany(t => t ?? "").Where(c => !Has(c)).Distinct())
                if (PlainForm(c) is string form) said.Add(char.IsWhiteSpace(c) ? "special spaces to plain ones" : c + " to " + (form.Length == 0 ? "nothing" : form));
            return string.Join(", ", said.Distinct().Take(8));
        }

        public static string NoLetter(string letters, string where)
        {
            string shown = letters.Length > 12 ? letters.Substring(0, 12) + "..." : letters;
            return "The game has no letter " + string.Join(" ", shown.ToCharArray()) + (where == null ? "" : " (" + where + ")") + ". Change that text.";
        }
    }
}
