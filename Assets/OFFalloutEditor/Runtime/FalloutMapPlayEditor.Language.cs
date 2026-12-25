using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The language of the game's texts: which folder below text\\ is read and written, and which letters its bytes stand for.</summary>
    public sealed partial class FalloutMapPlayEditor
    {
        private const string PrefLanguage = "OFFalloutEditor.Play.Language.", PrefLetters = "OFFalloutEditor.Play.Letters.";

        private static string KeyFor(string pref, string folder) { return pref + Path.GetFullPath(folder).TrimEnd('\\', '/').ToLowerInvariant(); }

        /// <summary>Takes the choice made for this game folder, or what the game's settings say.</summary>
        private static void UseTextsOf(GameFileSystem fs)
        {
            string chosen = PlayerPrefs.GetString(KeyFor(PrefLanguage, fs.GameRoot), "");
            // A language whose files are gone would show English and write into a folder the game does not read.
            fs.UseLanguage(fs.Languages().Contains(chosen) ? chosen : null);
            int letters = PlayerPrefs.GetInt(KeyFor(PrefLetters, fs.GameRoot), -1);
            GameText.Use(letters >= 0 && letters < LetterSets.Names.Length ? (LetterSet)letters : LetterSets.For(fs.Language), fs.Language);
        }

        /// <summary>In Options: the language and the letters.</summary>
        private void DrawLanguage()
        {
            GUILayout.Space(8);
            Section("Language of the game's texts");
            if (gameFs == null) { Mini("Choose the game folder first."); return; }
            List<string> all = gameFs.Languages();
            if (!all.Contains(GameFileSystem.English)) all.Insert(0, GameFileSystem.English);
            string chosen = PlayerPrefs.GetString(KeyFor(PrefLanguage, gameFs.GameRoot), "");
            string[] names = new[] { "As the game is set (" + gameFs.GameLanguage + ")" }.Concat(all).ToArray();
            int was = Math.Max(0, all.IndexOf(chosen) + 1), now = Pick("textlanguage", was, names, 0);
            if (now != was) AskTexts(() => PlayerPrefs.SetString(KeyFor(PrefLanguage, gameFs.GameRoot), now == 0 ? "" : all[now - 1]));
            Wrap("The editor reads and writes the texts in text\\" + gameFs.Language + ". A text that is missing there is read in English. The game itself is set in its .cfg file, at language.");
            int set = Pick("textletters", (int)GameText.Letters, LetterSets.Names, 0);
            if (set != (int)GameText.Letters) AskTexts(() => PlayerPrefs.SetInt(KeyFor(PrefLetters, gameFs.GameRoot), set));
            Wrap("Change this when names and dialogues show wrong letters. Some translations keep their texts in the English folder.");
        }

        /// <summary>Everything that was read is read again, so nothing may be unsaved in the old letters.</summary>
        private void AskTexts(Action change)
        {
            if (graphDirty || TextLinesUnsaved()) { ShowMessage("Save your dialogue first", "The texts are read again in another language or with other letters. Save the dialogue or the text lines first."); return; }
            WhenGameEditsMayGo(() =>
            {
                change();
                dialogueDoc = null;
                textLinesSaved = "";
                CloseGraph();
                TryLoadGameFolder(gameFolder, false);
                statusMessage = "Texts are read and written in " + gameFs.Language + ", with letters for " + LetterSets.Names[(int)GameText.Letters] + ".";
            });
        }
    }
}
