using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>Self tests for unsaved work beside the map (another game folder, autosave) and for the letters of the game's texts.</summary>
    public static partial class FalloutMapSelfTest
    {
        /// <summary>False, with a line in the report, when the real game is not on this computer.</summary>
        private static bool HasGame(string root, string what)
        {
            if (!string.IsNullOrEmpty(root) && Directory.Exists(root)) return true;
            Lines.Add("SKIP " + what + ": game folder not found: " + root);
            return false;
        }

        /// <summary>A game folder with nothing but a few small text files, made for one test.</summary>
        private static string TinyGame(string dir, params string[] namesAndText)
        {
            WriteTestText(Path.Combine(dir, "Master.dat", "ART", "x.txt"), "A");
            WriteTestText(Path.Combine(dir, "data", "scripts", "x.txt"), "A");
            WriteTestText(Path.Combine(dir, "Master.dat", "data", "maps.txt"), "");
            for (int i = 0; i + 1 < namesAndText.Length; i += 2)
                WriteTestText(Path.Combine(dir, "Master.dat", namesAndText[i].Replace('/', Path.DirectorySeparatorChar)), namesAndText[i + 1]);
            return dir;
        }

        private static void TestOpenWork()
        {
            TestGameLetters();
            string temp = Path.Combine(Path.GetTempPath(), "of_openwork_" + Guid.NewGuid().ToString("N")), kept = EditorFolder("AutosaveDir");
            string own = TinyGame(Path.Combine(temp, "own")), other = TinyGame(Path.Combine(temp, "other")), map = Path.Combine(other, "data", "maps", "far.map");
            Directory.CreateDirectory(Path.GetDirectoryName(map));
            File.WriteAllBytes(map, FalloutMapIO.WriteBytes(FalloutMap.CreateNew("FAR.MAP", FalloutGame.Fallout2)));
            if (Directory.Exists(kept)) Directory.Delete(kept, true);
            try
            {
                using (GameFileSystem fs = GameFileSystem.Open(own))
                using (EditorHand hand = EmptyEditor(fs, null, null))
                {
                    var book = new QuestBook();
                    book.Quests.Add(new Quest { DescriptionId = 100, Description = "Find the sister", Display = 1, Completed = 2 });
                    hand.Set("questBook", book); hand.Set("questsDirty", true);
                    hand.Call("TryLoadMapFile", map);
                    bool asked = (hand.Get<string>("pendingModalMessage") ?? "").Contains("the quests") && hand.Get<bool>("questsDirty") && hand.Map.Name == "NEWMAP.MAP";
                    hand.Get<Action>("pendingModalYes")?.Invoke();
                    Check(asked && !hand.Get<bool>("questsDirty") && hand.Map.Name == "FAR.MAP" && GameFileSystem.SameFolder(hand.Get<string>("gameFolder"), other),
                        "Unsaved work: a map of another game folder asks before unsaved quests are lost, and opens after a yes (" + hand.Map.Name + ")");
                    hand.Set("pendingModalYes", null);
                    hand.Set("questBook", book); hand.Set("questsDirty", true);
                    hand.Call("OpenFolderDialog");
                    hand.Get<Action<string>>("pendingPickerAccept")(own);
                    bool folder = hand.Get<bool>("questsDirty") && hand.Get<Action>("pendingModalYes") != null;
                    hand.Get<Action>("pendingModalYes")?.Invoke();
                    Check(folder && !hand.Get<bool>("questsDirty"), "Unsaved work: choosing another game folder asks too");
                    TestKeptOther(hand, kept);
                    hand.Get<GameFileSystem>("gameFs")?.Dispose();
                    foreach (MapTab t in hand.Get<List<MapTab>>("mapTabs")) t.Dirty = false;
                }
            }
            finally
            {
                if (Directory.Exists(kept)) Directory.Delete(kept, true);
                try { Directory.Delete(temp, true); } catch (IOException) { }
            }
        }

        /// <summary>Random encounters, text lines and an item are kept by autosave too, and one that fails does not stop the others.</summary>
        private static void TestKeptOther(EditorHand hand, string kept)
        {
            EncounterBook book = EncounterBook.Read("[Encounter: SAND]\r\nposition=Player\r\n\r\n[Encounter Table 0]\r\nlookup_name=Sand_T\r\nenc_00=Chance:50%,Enc:(1-2) SAND AMBUSH Player\r\n");
            hand.Set("encounters", book); hand.Set("encounterDirty", true);
            var doc = DialogueDocument.CreateNew("OWN.MSG");
            doc.Entries.Add(new DialogueEntry { Id = 100, Text = "Привет" });
            hand.Set("dialogueDoc", doc); hand.Set("textLinesSaved", "");
            var item = new ProtoRecord { Type = 0, Subtype = 5, Raw = new byte[] { 1, 2, 3 }, Name = "My stone" };
            hand.Set("protoDraft", item); hand.Set("protoSaved", new ProtoRecord { Raw = new byte[] { 1, 2, 4 } });
            hand.Call("AutosaveNow");
            string Text(string name) { return File.Exists(Path.Combine(kept, name)) ? File.ReadAllText(Path.Combine(kept, name), Encoding.UTF8) : ""; }
            bool all = Text("worldmap.txt").Contains("SAND") && Text("text_lines.msg").Contains("OWN.MSG") && Text("text_lines.msg").Contains("Привет")
                && Text("item.txt").Contains("My stone") && File.ReadAllBytes(Path.Combine(kept, "item.pro")).Length == 3;
            hand.Set("encounterDirty", false); hand.Set("dialogueDoc", null); hand.Set("protoDraft", null);
            hand.Call("AutosaveNow");
            Check(all && Directory.GetFiles(kept).Length == 0, "Autosave: random encounters, text lines and an item are kept too, and go when they are saved");
            OpenWork broken = new OpenWork("broken", () => true).Copy("a.txt", () => throw new InvalidOperationException("no"));
            var works = new[] { broken, new OpenWork("good", () => true).Copy("b.txt", () => new byte[] { 65 }) };
            Check(OpenWork.Keep(works, kept).Count == 1 && Text("b.txt") == "A", "Autosave: work that cannot be written does not stop the rest");
        }

        private static void TestGameLetters()
        {
            GameText.UseFont(null);
            byte[] every = Enumerable.Range(0, 256).Select(i => (byte)i).ToArray();
            Check(GameText.Bytes(GameText.Read(every)).SequenceEqual(every), "Letters: every byte of a text file comes back as it was");
            var doc = DialogueDocument.CreateNew("T.MSG");
            doc.Entries.Add(new DialogueEntry { Id = 100, Text = "c\u0153ur \u2014 l\u2019\u00E9t\u00E9\u2026" });
            string said = GameText.Read(doc.WriteBytes()).Trim(), told = string.Join(" ", doc.Validate());
            Check(said == "{100}{}{coeur - l'\u00E9t\u00E9...}" && told.Contains("\u0153 to oe") && told.Contains("\u2026 to ..."), "Letters: one the game does not have becomes a plain one, and you are told (" + said + "; " + told + ")");
            doc.Entries[0].Text = "Привет";
            bool refused = false;
            try { doc.WriteBytes(); } catch (InvalidOperationException ex) { refused = ex.Message.Contains("message 100"); }
            Check(refused && doc.Validate()[0].Contains("П"), "Letters: a text with letters the game cannot store is refused, not changed");
            var graph = DialogueGraph.CreateNew("TSTLET");
            graph.Nodes[0].NpcText = "Привет";
            Check(graph.Validate().Any(p => p.Contains("no letter")), "Letters: the dialogue designer does not export them either");
            var old = DialogueDocument.Read("OLD.MSG", new byte[] { 123, 49, 125, 123, 125, 123, 0x92, 0x81, 125 });
            Check(old.WriteBytes()[6] == 0x92 && old.Validate().Count == 0, "Letters: a line of the game that did not change keeps its odd letters");
            var font = new bool[256];
            for (int i = 32; i < 256; i++) font[i] = i != 0x92;
            GameText.UseFont(font);
            string drawn = GameText.Plain("\u0153\u2019");
            GameText.UseFont(null);
            Check(drawn == "\u0153'", "Letters: the game's own font tells which letters it has (" + drawn + ")");
        }
    }
}
