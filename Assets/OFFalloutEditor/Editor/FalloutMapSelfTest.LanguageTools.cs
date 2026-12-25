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
            TinyGame(dir, "proto/walls/walls.lst", "00000001.pro\r\n", "text/english/game/pro_wall.msg", "{100}{}{Doorway}\r\n{101}{}{A way in.}\r\n", "text/french/game/pro_wall.msg", "{100}{}{Encadrement}\r\n",
                "text/english/dialog/abel.msg", "{100}{}{Hello}\r\n", "text/english/game/quests.msg", "{100}{}{Find it}\r\n", "text/french/game/quests.msg", "{100}{}{Trouve-le}\r\n");
            byte[] pro = TownProto(ObjectType.Wall, 0, 0x24);
            FrmPicture.Be(pro, 4, 100, 4);
            Put("proto/walls/00000001.pro", pro);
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
    }
}
