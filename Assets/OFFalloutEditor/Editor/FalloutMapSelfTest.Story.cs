using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Self tests for endings, deaths and holodisks: reading, writing back, new ones, and what is refused.</summary>
    public static partial class FalloutMapSelfTest
    {
        private const string StorySlides = "#\r\n# gvar, value, art, narrator, direction\r\n5, 1, 327, nar_10\r\n  # Arroyo\r\n5,2, 328,nar_11 , -1 # moved\r\n\r\n# end", StoryDeaths = "# deaths\r\n-1, 0, -1, 4, 0, 50, nar_4\r\n";
        private const string StoryDisks = "# disks\r\n7, 300, 1000\r\n8, 301, 1010\r\n",
            StoryPip = "{200}{}{Back}\r\n{300}{}{Old disk}\r\n{301}{}{Second}\r\n{1000}{}{LOG ONE}\r\n{1001}{}{**END-PAR**}\r\n{1002}{}{The water is bad.}\r\n{1003}{}{**END-DISK**}\r\n{1010}{}{Hi.}\r\n{1011}{}{**END-DISK**}\r\n";

        private static string StoryGame()
        {
            string dir = Path.Combine(Path.GetTempPath(), "of_story_" + Guid.NewGuid().ToString("N"));
            return TinyGame(dir, StoryBook.SlideList, StorySlides, StoryBook.DeathList, StoryDeaths, StoryBook.DiskList, StoryDisks,
                StoryBook.DiskTexts, StoryPip, StoryBook.TextOf("nar_10"), "1:The village lives.\r\n2:It grows.\r\nno colon\r\n", StoryBook.TextOf("nar_4"), "1:You die.\r\n");
        }

        private static void TestStory()
        {
            string dir = StoryGame();
            try
            {
                using (GameFileSystem fs = GameFileSystem.Open(dir))
                {
                    StoryBook b = StoryBook.Load(fs);
                    bool slides = b.Slides.Count == 2 && b.Slides[0].Words == "The village lives.\nIt grows." && b.Slides[1].Direction == -1 && b.Slides[1].Voice == "nar_11";
                    slides &= b.Deaths.Count == 1 && b.Deaths[0].NotKnown == 4;
                    Check(slides && b.Disks.Count == 2 && b.Disks[0].Name == "Old disk" && b.Disks[0].Words == "LOG ONE\n\nThe water is bad.", "Story: endings, deaths and holodisks are read with their texts");
                    Check(b.Files(fs).Count == 0, "Story: nothing is written when nothing changed (" + string.Join(", ", b.Files(fs).Keys) + ")");
                    TestStoryChanges(fs, b);
                }
                using (GameFileSystem fs = GameFileSystem.Open(dir)) { TestStoryProblems(fs); TestEndingPictures(fs); }
                TestStoryScreen(dir);
                using (GameFileSystem fs = GameFileSystem.Open(dir)) TestStoryKeeps(fs);
                TestStoryNames(dir);
            }
            finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
        }

        private static void TestStoryChanges(GameFileSystem fs, StoryBook b)
        {
            string Text(string rel) { return GameText.Read(fs.ReadFile(rel)); }
            string longLine = string.Join(" ", Enumerable.Repeat("radiation", 30));
            b.Slides[0].Words = "The village burns.\n" + longLine;
            b.Slides.Insert(1, new EndingSlide { Gvar = 9, Value = 3, Art = 330, Voice = b.FreeVoice(fs, "NEWEND"), Words = "A new town stands." });
            b.Disks[0].Words += "\n" + string.Join("\n", Enumerable.Range(1, 8).Select(i => "Day " + i)) + "\n" + longLine;
            b.Disks[1].Name = "Second disk";
            b.Disks.Add(new Holodisk { Gvar = 11, Name = "My diary", Words = "Dear diary.\n\nI went out." });
            List<string> written = b.Save(fs);
            string slides = Text(StoryBook.SlideList);
            Check(slides == StorySlides.Replace("  # Arroyo", "9, 3, 330, NEWEND1\r\n  # Arroyo") && written.Contains(StoryBook.TextOf("NEWEND1")) && !written.Contains(StoryBook.DeathList),
                "Story: a new ending gets its line, and every other line and note stays letter for letter");
            string[] told = Text(StoryBook.TextOf("nar_10")).Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries);
            string joined = string.Join(" ", told.Skip(1).Select(l => l.Substring(2)));
            Check(told[0] == "0:The village burns." && told.Length == 3 && told.All(l => l.Length < 256) && joined == longLine, "Story: a line that is too long for the game is cut between two words");
            StoryBook again = StoryBook.Load(fs);
            Holodisk grown = again.Disks[0], mine = again.Disks[2];
            string pip = Text(StoryBook.DiskTexts);
            bool room = grown.TextId == 1100 && mine.TextId == 1200 && again.Disks[1].TextId == 1010;
            room &= !pip.Contains("{1002}") && pip.Contains("{200}{}{Back}\r\n") && pip.Contains("{301}{}{Second disk}");
            bool words = mine.Name == "My diary" && mine.Words == "Dear diary.\n\nI went out." && grown.Words.StartsWith("LOG ONE\n\nThe water is bad.\nDay 1") && again.Disks[1].Words == "Hi.";
            bool narrow = StoryTexts.DiskLines(grown.Words).All(l => l == StoryTexts.DiskGap || DialogueFit.Width(l) <= 350);
            Check(room && words && narrow && again.Files(fs).Count == 0, "Story: a holodisk that grew moves to a free place, a new one follows it, and long lines fit the Pip-Boy (" + room + words + narrow + ")");
            again.Disks[2].Words = "Short.";
            again.Save(fs);
            Check(StoryBook.Load(fs).Disks[2].TextId == 1200 && !Text(StoryBook.DiskTexts).Contains("I went out"), "Story: a holodisk that got shorter keeps its place and leaves nothing behind");
        }

        private static void TestStoryProblems(GameFileSystem fs)
        {
            StoryBook b = StoryBook.Load(fs);
            int before = b.Problems(20, null).Count;
            b.Slides[0].Gvar = 99; b.Slides[1].Words = "Привет";
            b.Deaths[0].Words = "He said: no."; b.Deaths[0].Chance = 200;
            b.Disks[0].Name = " ";
            List<string> found = b.Problems(20, null);
            bool taken = ModFile.KindOf(StoryBook.SlideList) == ModKind.List && ModFile.KindOf(StoryBook.TextOf("x")) == ModKind.Text;
            Check(before == 0 && found.Count == 5 && taken,
                "Story: a missing variable, letter and name, a colon and a wrong chance are found, and a mod takes the files along (" + string.Join("; ", found) + ")");
        }

        private static void TestEndingPictures(GameFileSystem fs)
        {
            string art = Path.Combine(fs.WriteFolder, "art", "intrface");
            Directory.CreateDirectory(art);
            var pal = new byte[768];
            for (int i = 0; i < 768; i++) pal[i] = (byte)(i / 12);
            File.WriteAllBytes(Path.Combine(fs.WriteFolder, "color.pal"), pal);
            File.WriteAllBytes(Path.Combine(art, "small.frm"), FrmPicture.Pack(new byte[100], 10, 10, 0, 0, 0, 0));
            File.WriteAllText(Path.Combine(art, "intrface.lst"), "small.frm\r\nnone.frm");
            var pictures = new EndingPictures(fs);
            uint[] halves = Enumerable.Range(0, 640 * 480).Select(i => i % 640 < 320 ? 0xFFF0F0F0u : 0xFF101010u).ToArray();
            var big = new SheetPicture { Width = 640, Height = 480, Pixels = halves };
            uint[] colours = Enumerable.Range(0, 256).Select(i => 0xFF000000u | (uint)(i << 16 | i << 8 | i)).ToArray();
            bool Refused(string name, SheetPicture p) { try { pictures.Add(name, p, colours); return false; } catch (InvalidDataException) { return true; } }
            bool refused = Refused("small", big) && Refused("Big One", big) && Refused("tiny", new SheetPicture { Width = 10, Height = 10, Pixels = new uint[100] });
            int n = pictures.Add("mine", big, colours);
            uint[] seen = new EndingPictures(fs).Small(n, 4, out int w, out int h);
            string list = File.ReadAllText(Path.Combine(art, "intrface.lst"));
            bool coloured = File.ReadAllBytes(Path.Combine(art, "mine.pal")).SequenceEqual(pal);
            Check(refused && n == 2 && list == "small.frm\r\nnone.frm\r\nmine.frm\r\n" && coloured && pictures.Fitting().SequenceEqual(new[] { 2 }),
                "Story: a picture of 640 x 480 goes into the game with its colours, and only pictures of that size can be chosen");
            bool told = pictures.Problem(0).Contains("10 x 10") && pictures.Problem(7) != null;
            Check(w == 160 && h == 120 && (seen[0] & 255) > 200 && (seen[100] & 255) < 40 && told, "Story: the picture is shown in its own colours, and a wrong one says why");
        }

        /// <summary>The screen itself: a new ending and holodisk with new variables, unsaved work, and the save.</summary>
        private static void TestStoryScreen(string dir)
        {
            using (GameFileSystem fs = GameFileSystem.Open(dir))
            using (EditorHand hand = EmptyEditor(fs, null, null))
            {
                hand.Call("OpenStory");
                bool open = hand.Get<bool>("storyOpen");
                hand.Call("NewStoryRow");
                hand.Set("storySide", 2);
                hand.Call("NewStoryRow");
                var book = hand.Get<StoryBook>("story");
                book.Slides.Last().Art = 2;
                book.SetWords(book.Slides.Last(), "All is well.");
                book.Disks.Last().Words = "A note.";
                bool listed = OpenWork.Names((List<OpenWork>)hand.Call("get_OtherWork"), true).Contains("the endings and holodisks");
                hand.Call("SaveStory");
                string said = hand.Get<string>("pendingModalMessage") ?? "", gam = GameText.Read(fs.ReadFile("data/vault13.gam") ?? new byte[0]);
                StoryBook now = hand.Get<StoryBook>("story");
                bool variables = gam.Contains("GVAR_NEW_ENDING_1") && gam.Contains("GVAR_NEW_DISK_1");
                Check(open && listed && !hand.Get<bool>("storyDirty") && said.Contains("endgame.txt") && variables && now.Slides.Last().Words == "All is well." && now.Disks.Last().Words == "A note.",
                    "Story: the screen makes an ending and a holodisk with new variables, warns while they are not saved, and saves them (" + said + ")");
            }
        }
    }
}
