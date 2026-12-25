using System;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Self tests for the tools that go by names or files of a game in another language.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestFrenchTools(string dir)
        {
            void Put(string file, byte[] data)
            {
                string p = Path.Combine(dir, "Master.dat", file.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(p));
                File.WriteAllBytes(p, data);
            }
            TinyGame(dir, "proto/walls/walls.lst", "00000001.pro\r\n", "text/english/game/pro_scen.msg", "{100}{}{Table}\r\n{200}{}{Chair}\r\n{300}{}{Bed}\r\n",
                 "text/english/game/pro_wall.msg", "{100}{}{Doorway}\r\n{101}{}{A way in.}\r\n", "text/french/game/pro_wall.msg", "{100}{}{Encadrement}\r\n",
                "text/english/dialog/abel.msg", "{100}{}{Hello}\r\n", "text/english/game/quests.msg", "{100}{}{Find it}\r\n", "text/french/game/quests.msg", "{100}{}{Trouve-le}\r\n");
            byte[] pro = TownProto(ObjectType.Wall, 0, 0x24);
            FrmPicture.Be(pro, 4, 100, 4);
            Put("proto/walls/00000001.pro", pro);
            byte[] scenery = TownProto(ObjectType.Scenery, 0, 0x31);
            FrmPicture.Be(scenery, 4, 100, 4);
            Put("proto/scenery/00000001.pro", scenery);
            // The translation of the texts of things is loose in the data folder, as many are.
            File.Delete(Path.Combine(dir, "Master.dat", "text", "french", "game", "pro_wall.msg"));
            WriteTestText(Path.Combine(dir, "data", "text", "french", "game", "pro_wall.msg"), "{100}{}{Encadrement}\r\n");
            File.WriteAllText(Path.Combine(dir, "fallout2.cfg"), "[system]\r\nlanguage=french\r\n");
            using (GameFileSystem fs = GameFileSystem.Open(dir))
            {
                ProtoDatabase.Load(fs);
                // The second time it comes from the cache.
                ProtoInfo wall = ProtoDatabase.Load(fs).ByPid[0x03000001];
                Check(wall.Name == "Encadrement" && wall.EnglishName == "Doorway" && !WallBlockers.WantsBlockers(wall), "Languages: a doorway is known by its English name, so no blocker goes into it");
                Check(SolidShapes.StaysOpen(false, wall.KindName) && !SolidShapes.StaysOpen(false, wall.Name), "Languages: things to walk through are known by their English names too");
                TestFrenchOriginal(fs, dir);
                bool original = GameText.Read(fs.ReadUnderData("text/english/game/pro_wall.msg")).Contains("Doorway");
                bool places = fs.PlaceOf("text/english/dialog/abel.msg") == "text/english/dialog/abel.msg" && fs.PlaceOf(QuestBook.TextPath) == "text/french/game/quests.msg";
                Check(original && places, "Languages: what is not translated is found in English, for the original of a thing and for Check my mod (" + original + places + ")");
                GameText.Use(LetterSet.Cyrillic, "russian");
                var book = new QuestBook();
                book.Quests.Add(new Quest { DescriptionId = 100, Gvar = 1, Comment = "Моя заметка" });
                byte[] list = GameText.Bytes(GameText.Plain(book.WriteList(), "the note of a quest"));
                var again = new QuestBook();
                again.ReadList(GameText.Read(list));
                Check(again.Quests.Count == 1 && again.Quests[0].Comment == "Моя заметка", "Languages: the note of a quest can have the letters of the game");
                GameText.Use(LetterSet.Western, "french");
            }
        }

        /// <summary>A translation that stands only in the data folder is the original too: the English texts below it must not take its place.</summary>
        private static void TestFrenchOriginal(GameFileSystem fs, string dir)
        {
            string mine = Path.Combine(dir, "data", "text", "french", "game", "pro_scen.msg");
            var table = new ProtoInfo { Pid = 0x02000001, FileName = "00000001.pro" };
            string Name() { return ProtoWriter.Original(fs, table).Name; }
            string english = Name();
            // The translation, then a name the user changed in it.
            WriteTestText(mine, "{100}{}{La table}\r\n{200}{}{La chaise}\r\n{300}{}{Le lit}\r\n");
            string french = Name();
            SafeFile.Write(mine, System.Text.Encoding.ASCII.GetBytes("{100}{}{Ma table}\r\n{200}{}{La chaise}\r\n{300}{}{Le lit}\r\n"), true);
            string changed = Name();
            // A file the editor made from the English one, because there was no translation.
            File.Delete(mine + ".bak");
            WriteTestText(mine, "{100}{}{Ma table}\r\n{200}{}{Chair}\r\n{300}{}{Bed}\r\n");
            string made = Name();
            Check(english == "Table" && french == "La table" && changed == "La table" && made == "Table",
                "Languages: Restore the original brings back the translated name, and the English one where there is no translation (" + string.Join(", ", english, french, changed, made) + ")");
            var window = new ProtoInfo { Pid = 0x02000001, FileName = "00000001.pro", Name = "Vitre", EnglishName = "Window", MessageId = 100 };
            var twin = new ProtoInfo { Pid = 0x02000002, FileName = "00000002.pro", Name = "Vitre", EnglishName = "Window", MessageId = 100 };
            var both = new ProtoDatabase();
            foreach (ProtoInfo p in new[] { window, twin }) { both.ByPid[p.Pid] = p; both.Catalog.Add(p); }
            ProtoRecord was = ProtoWriter.Load(fs, table), now = was.Clone();
            was.Name = now.Name = "Vitre";
            int quiet = ProtoCheck.Notes(both, window, now, was, false).Count(n => n.Contains("no longer as a window"));
            now.Description = "Sale.";
            Check(quiet == 0 && ProtoCheck.Notes(both, window, now, was, false).Count(n => n.Contains("no longer as a window")) == 1, "Languages: a window that gets a text of its own, and no English name, is told about");
        }
    }
}
