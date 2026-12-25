using System;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Self tests for what must not get lost in the lists of endings, deaths and holodisks.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestStoryKeeps(GameFileSystem fs)
        {
            string List(StoryBook b) { return b.Files(fs).TryGetValue(StoryBook.SlideList, out byte[] data) ? GameText.Read(data) : ""; }
            fs.NeedVisible(StoryBook.SlideList);
            GameList.Write(fs, StoryBook.SlideList, System.Text.Encoding.ASCII.GetBytes(StorySlides), false, false);
            StoryBook turned = StoryBook.Load(fs);
            turned.Slides[1].Direction = 1;
            Check(List(turned).Contains("5, 2, 328, nar_11\r\n"), "Story: a picture that moves the other way again is saved");

            StoryBook deleted = StoryBook.Load(fs), moved = StoryBook.Load(fs);
            StoryBook.Delete(deleted.Slides, 0, ref deleted.SlidesEnd);
            StoryBook.Move(moved.Slides, 0, 1);
            string head = StorySlides.Substring(0, StorySlides.IndexOf("5, 1", StringComparison.Ordinal));
            bool notes = List(deleted) == StorySlides.Replace("5, 1, 327, nar_10\r\n", "") && List(moved).StartsWith(head + "5,2, 328,nar_11", StringComparison.Ordinal);
            StoryBook.Delete(deleted.Slides, 0, ref deleted.SlidesEnd);
            Check(notes && List(deleted).StartsWith(head, StringComparison.Ordinal) && List(deleted).EndsWith("# end", StringComparison.Ordinal), "Story: the notes of a list stay when an ending is deleted or moved");

            StoryBook old = StoryBook.Load(fs), now = StoryBook.Load(fs);
            old.Slides[1].Gvar = now.Slides[1].Gvar = 99;
            StoryBook.Move(now.Slides, 0, 1);
            int same = now.NewProblems(old, 20, null).Count;
            now.Slides[1].Gvar = 98;
            int more = now.NewProblems(old, 20, null).Count;
            now.Slides[0].Value = 7; now.Slides[1].Gvar = 5; now.Slides[0].Voice = old.Slides[1].Voice = "nar_town10";
            Check(same == 0 && more == 1 && now.NewProblems(old, 20, null).Count == 0, "Story: a problem the game had already does not stop a save when its line moves");

            now = StoryBook.Load(fs);
            now.Deaths[0].Words = string.Join("\n", Enumerable.Repeat(new string('a', 49), 10));
            bool tooLong = now.Problems(0, null).Any(p => p.StartsWith("Death 1: the text is too long by 19", StringComparison.Ordinal));
            now.Deaths[0].Words = new string('a', 100) + " " + new string('b', 100);
            Check(tooLong && !now.Problems(0, null).Any(p => p.Contains("too long")), "Story: the room for the text of a death counts what the file has, not what is typed");

            StoryBook open = StoryBook.Load(fs);
            string file = StoryBook.TextOf(open.Slides[0].Voice);
            GameList.Write(fs, file, System.Text.Encoding.ASCII.GetBytes("1:Changed by hand.\r\n"), false, false);
            open.Disks[0].Name = "Other name";
            Check(!open.Files(fs).ContainsKey(file), "Story: a text that was not touched here is not put back over a newer one");
        }

        /// <summary>The name of a narrator file can be that of a file with a text. The editor shows it and asks.</summary>
        private static void TestStoryNames(string dir)
        {
            using (GameFileSystem fs = GameFileSystem.Open(dir))
            using (EditorHand hand = EmptyEditor(fs, null, null))
            {
                hand.Call("OpenStory");
                hand.Call("NewStoryRow");
                var book = hand.Get<StoryBook>("story");
                EndingSlide made = book.Slides.Last();
                hand.Call("AskVoice", made, "nar_10");
                bool asked = made.Voice != "nar_10" && hand.Get<string>("pendingModalMessage").Contains("Changed by hand.");
                hand.Get<Action>("pendingModalYes")();
                hand.Set("pendingModalYes", null);
                bool taken = made.Voice == "nar_10" && made.Words == "Changed by hand." && book.Slides[0].Words == made.Words;
                hand.Call("AskVoice", made, "free_1");
                Check(asked && taken && made.Voice == "free_1" && made.Words == "Changed by hand." && hand.Get<Action>("pendingModalYes") == null, "Story: a narrator file with a text is shown before it is taken over, and a free name is taken at once");
                hand.Set("storyVoiceFor", made); hand.Set("storyVoice", "typed");
                hand.Call("SaveStory");
                Check((bool)hand.Call("VoiceWaits") && hand.Get<string>("pendingModalTitle").Contains("narrator file") && hand.Get<bool>("storyDirty"), "Story: a name that is typed but not used stops the save");
                object before = hand.Get<EndingPictures>("endingPictures");
                hand.Set("keepGameEdits", true);
                hand.Call("TryLoadGameFolder", dir, false);
                hand.Set("keepGameEdits", false);
                Check(hand.Get<StoryBook>("story") == book && !ReferenceEquals(before, hand.Get<EndingPictures>("endingPictures")), "Story: when the game is read again, the work stays and the pictures come from the open files");
                hand.Set("storyDirty", false);
                hand.Get<GameFileSystem>("gameFs").Dispose();
            }
        }
    }
}
