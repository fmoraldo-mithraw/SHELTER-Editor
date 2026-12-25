using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// The language of the game's texts. The game keeps every language in a folder of its own, text\\english, text\\french and so on, and its settings
    /// say which one it uses. The rest of the editor asks for "text/english/..." whatever the language is, and gets the right folder here.
    /// </summary>
    public sealed partial class GameFileSystem
    {
        public const string English = "english";
        internal const string TextRoot = "text/", EnglishRoot = TextRoot + English + "/";

        /// <summary>The folder below text\\ that is read and written.</summary>
        public string Language { get; private set; } = English;
        /// <summary>The language in the game's own settings.</summary>
        public string GameLanguage { get; private set; } = English;

        /// <summary>Reads and writes the texts of this language from now on. Null: the one of the game's settings.</summary>
        public void UseLanguage(string language)
        {
            string wanted = CleanLanguage(language);
            Language = wanted.Length > 0 ? wanted : GameLanguage;
        }

        /// <summary>The language of the settings counts when the game has texts in it. Many translations are put in the English folder.</summary>
        private void FindLanguage(Dictionary<string, string> settings)
        {
            string set = CleanLanguage(CfgValue(settings, "language", English));
            GameLanguage = set.Length > 0 && Languages().Contains(set) ? set : English;
            Language = GameLanguage;
        }

        private static string CleanLanguage(string language)
        {
            string s = (language ?? "").Trim().ToLowerInvariant();
            return s.All(c => char.IsLetterOrDigit(c) || c == '_' || c == '-') ? s : "";
        }

        /// <summary>The languages the game and its mods have texts in.</summary>
        public List<string> Languages()
        {
            var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string dir in looseDirs.Select(d => System.IO.Path.Combine(d, "text")).Where(Directory.Exists))
                found.UnionWith(Directory.GetDirectories(dir).Select(d => System.IO.Path.GetFileName(d).ToLowerInvariant()));
            foreach (IArchive archive in archives)
                foreach (string key in archive.Keys)
                {
                    if (!key.StartsWith(TextRoot, StringComparison.OrdinalIgnoreCase)) continue;
                    int end = key.IndexOf('/', TextRoot.Length);
                    if (end > 0) found.Add(key.Substring(TextRoot.Length, end - TextRoot.Length).ToLowerInvariant());
                }
            return found.OrderBy(l => l, StringComparer.Ordinal).ToList();
        }

        /// <summary>The real place of a file: a text goes to the folder of the language, everything else stays as it is.</summary>
        public string Localized(string relative)
        {
            string rel = (relative ?? "").Replace('\\', '/').TrimStart('/');
            bool text = Language != English && rel.StartsWith(EnglishRoot, StringComparison.OrdinalIgnoreCase);
            return text ? TextRoot + Language + "/" + rel.Substring(EnglishRoot.Length) : rel;
        }
    }
}
