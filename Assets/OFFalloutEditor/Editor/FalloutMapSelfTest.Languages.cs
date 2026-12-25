using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Self tests for games in another language: the folder of the texts, and the letters of three alphabets.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestLanguages()
        {
            byte[] every = Enumerable.Range(0, 256).Select(i => (byte)i).ToArray();
            var words = new Dictionary<LetterSet, string> { [LetterSet.Western] = "Où est l'été ?", [LetterSet.CentralEuropean] = "Zażółć gęślą jaźń", [LetterSet.Cyrillic] = "Война не меняется" };
            var wrong = new List<string>();
            try
            {
                foreach (var w in words)
                {
                    GameText.Use(w.Key);
                    bool all = GameText.Bytes(GameText.Read(every)).SequenceEqual(every) && LetterSets.Upper(w.Key).Distinct().Count() == 128;
                    byte[] said = GameText.Bytes(GameText.Plain(w.Value, "test"));
                    if (!all || said.Length != w.Value.Length || GameText.Read(said) != w.Value) wrong.Add(w.Key.ToString());
                }
                GameText.Use(LetterSet.Cyrillic);
                byte[] russian = GameText.Bytes("Привет");
                Check(wrong.Count == 0 && russian.SequenceEqual(new byte[] { 0xCF, 0xF0, 0xE8, 0xE2, 0xE5, 0xF2 }) && GameText.Plain("é") == "e",
                    "Languages: three alphabets are read and written, and every byte comes back " + string.Join(", ", wrong));
            }
            finally { GameText.Use(LetterSet.Western); }
            Check(LetterSets.For("russian") == LetterSet.Cyrillic && LetterSets.For("Polish") == LetterSet.CentralEuropean && LetterSets.For("french") == LetterSet.Western, "Languages: each has its usual letters");
            string dir = Path.Combine(Path.GetTempPath(), "of_language_" + Guid.NewGuid().ToString("N"));
            try { TestFrenchGame(dir); TestFrenchTools(dir + "_tools"); }
            finally
            {
                GameText.Use(LetterSet.Western);
                foreach (string d in new[] { dir, dir + "_tools" }) try { Directory.Delete(d, true); } catch (IOException) { }
            }
        }

        private static void TestFrenchGame(string dir)
        {
            TinyGame(dir, "text/english/game/quests.msg", "{100}{}{Find it}\r\n", "text/english/game/perk.msg", "{101}{}{Only English}\r\n", "text/french/game/quests.msg", "{100}{}{Trouve-le}\r\n",
                "text/english/dialog/abel.msg", "{100}{}{Hello}\r\n", "text/french/dialog/bruno.msg", "{100}{}{Bonjour}\r\n", "data/quests.txt", "1500, 100, 1, 1, 2\r\n", "scripts/scripts.lst", "a.int\r\n");
            File.WriteAllText(Path.Combine(dir, "fallout2.cfg"), "[system]\r\nlanguage=french\r\n");
            string Words(GameFileSystem g, string file) { return GameText.Read(g.ReadFile(file)); }
            using (GameFileSystem fs = GameFileSystem.Open(dir))
            {
                bool read = fs.Language == "french" && Words(fs, QuestBook.TextPath).Contains("Trouve-le") && Words(fs, "text/english/game/perk.msg").Contains("Only English");
                bool lists = string.Join(" ", fs.Languages()) == "english french" && string.Join(" ", fs.ListDialogueNames()) == "ABEL.MSG BRUNO.MSG";
                GameList.SetTexts(fs, QuestBook.TextPath, new Dictionary<int, string> { [100] = "Trouvé" });
                string mine = Path.Combine(dir, "data", "text", "french", "game", "quests.msg");
                bool wrote = File.Exists(mine) && File.ReadAllBytes(mine).Contains((byte)0xE9)
                    && !Directory.Exists(Path.Combine(dir, "data", "text", "english")) && Words(fs, QuestBook.TextPath).Contains("Trouvé");
                Check(read && lists && wrote, "Languages: a French game is read and written in its own folder, and texts without a translation are read in English (" + read + lists + wrote + ")");
                string french = fs.Fingerprint();
                fs.UseLanguage("english");
                bool chosen = Words(fs, QuestBook.TextPath).Contains("Find it") && fs.Fingerprint() != french;
                fs.UseLanguage(null);
                Check(chosen && fs.Language == "french", "Languages: another one can be chosen, and names kept in the cache do not mix");
            }
            using (GameFileSystem fs = GameFileSystem.Open(dir))
            using (EditorHand hand = EmptyEditor(fs, null, null))
            {
                hand.Call("TryLoadGameFolder", dir, false);
                DialogueGraph g = TalkGraph(out _, out _, out _);
                DialogueExport.Export(g, dir, "", null, out _, Path.Combine(dir, "data"));
                bool exported = GameText.Folder == "french" && File.Exists(Path.Combine(dir, "data", "text", "french", "dialog", "TSTTALK.MSG"));
                hand.Set("graphDirty", true);
                bool changed = false;
                hand.Call("AskTexts", (Action)(() => changed = true));
                bool kept = !changed && hand.Get<string>("pendingModalTitle").Contains("Save your dialogue");
                Check(exported && kept, "Languages: a dialogue is exported into the folder of the language, and unsaved words stop a change (" + exported + kept + ")");
                hand.Set("graphDirty", false);
                hand.Set("graph", g); hand.Set("graphPath", Path.Combine(dir, "guard.json"));
                hand.Call("AskTexts", (Action)(() => { }));
                Check(hand.Get<DialogueGraph>("graph") == null && hand.Get<string>("graphPath") == "", "Languages: a dialogue that is closed takes its file name along, so the next one is not saved over it");
                hand.Get<GameFileSystem>("gameFs").Dispose();
            }
            File.WriteAllText(Path.Combine(dir, "fallout2.cfg"), "[system]\r\nlanguage=german\r\n");
            using (GameFileSystem fs = GameFileSystem.Open(dir)) Check(fs.Language == "english", "Languages: a game set to a language it has no texts in is read in English");
        }
    }
}
