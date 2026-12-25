using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>A line of one of the game's story lists, with the notes above it. A line that did not change is written as it was.</summary>
    [Serializable]
    public class StoryRow
    {
        /// <summary>The notes and empty lines above it, and the line as it was read; empty for a new one.</summary>
        public string Before = "", Raw = "";
        public int Gvar;
        /// <summary>What the player reads, one line for each line on the screen, and how it was read.</summary>
        public string Words = "", WordsWas = "";
    }

    /// <summary>One picture of the endings at the close of the game. It is shown when the variable is exactly this number.</summary>
    [Serializable]
    public sealed class EndingSlide : StoryRow
    {
        /// <summary>The picture that moves over the desert instead of standing still. The game knows it by its number.</summary>
        public const int Panning = 327;
        public int Value = 1, Art, Direction = 1;
        /// <summary>The name of the narrator's sound file and of the text file.</summary>
        public string Voice = "";
    }

    /// <summary>What the narrator says when the player dies. It is one of those that fit, picked by chance.</summary>
    [Serializable]
    public sealed class DeathEnding : StoryRow
    {
        /// <summary>It fits while the variable (-1: none) is below this number.</summary>
        public int Value = 1;
        /// <summary>A place of the world map that must be known, and one that must not; -1 for none.</summary>
        public int Known = -1, NotKnown = -1;
        public int Level, Chance = 25;
        public string Voice = "";
    }

    /// <summary>A text that the player can read in the Pip-Boy once its variable is not 0.</summary>
    [Serializable]
    public sealed class Holodisk : StoryRow
    {
        /// <summary>The numbers of its name and of its first line in pipboy.msg, and those in the file; -1 for a new one.</summary>
        public int NameId = -1, TextId = -1, NameIdWas = -1, TextIdWas = -1;
        public string Name = "", NameWas = "";
    }

    /// <summary>The endings (data\endgame.txt), the deaths (data\enddeath.txt) and the holodisks (data\holodisk.txt) with their texts.</summary>
    [Serializable]
    public sealed partial class StoryBook
    {
        public const string SlideList = "data/endgame.txt", DeathList = "data/enddeath.txt", DiskList = "data/holodisk.txt", DiskTexts = "text/english/game/pipboy.msg";
        /// <summary>The most lines the game takes for one ending, letters of a death, and lines of a holodisk.</summary>
        public const int MostSlideLines = 50, MostDeathLetters = 500, MostDiskLines = 498;

        public List<EndingSlide> Slides = new List<EndingSlide>();
        public List<DeathEnding> Deaths = new List<DeathEnding>();
        public List<Holodisk> Disks = new List<Holodisk>();
        /// <summary>What stands after the last line of each list.</summary>
        public string SlidesEnd = "", DeathsEnd = "", DisksEnd = "";

        public string AllWords { get { return string.Join("|", Slides.Concat<StoryRow>(Deaths).Concat(Disks).Select(r => r.Words)); } }

        public static string TextOf(string voice) { return "text/english/cuts/" + voice.Trim().ToLowerInvariant() + ".txt"; }
        public static string SoundOf(string voice) { return "sound/speech/narrator/" + voice.Trim().ToLowerInvariant() + ".acm"; }

        /// <summary>A name of up to 8 letters that no narrator file has yet.</summary>
        public string FreeVoice(GameFileSystem fs, string start)
        {
            var used = new HashSet<string>(Slides.Select(s => s.Voice).Concat(Deaths.Select(d => d.Voice)), StringComparer.OrdinalIgnoreCase);
            for (int i = 1; ; i++)
                if (!used.Contains(start + i) && (fs == null || !fs.FileExists(TextOf(start + i)) && !fs.FileExists(SoundOf(start + i)))) return start + i;
        }

        /// <summary>Endings and deaths with the same narrator file have the same text, so a change goes to all of them.</summary>
        public void SetWords(StoryRow row, string words)
        {
            row.Words = words;
            if (row is Holodisk) return;
            foreach (EndingSlide s in Slides.Where(s => Same(s.Voice, VoiceOf(row)))) s.Words = words;
            foreach (DeathEnding d in Deaths.Where(d => Same(d.Voice, VoiceOf(row)))) d.Words = words;
        }

        public static string VoiceOf(StoryRow row) { return row is EndingSlide s ? s.Voice : row is DeathEnding d ? d.Voice : ""; }
        private static bool Same(string a, string b) { return string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase); }

        /// <summary>What is wrong, each with the name of what it is about. Globals is the number of the game's variables; 0 when it is not known.</summary>
        public List<string> Problems(int globals, EndingPictures pictures)
        {
            var list = new List<string>();
            void Add(string at, string wrong) { list.Add(at + ": " + wrong); }
            void Common(string at, StoryRow r)
            {
                if (globals > 0 && (r.Gvar < 0 || r.Gvar >= globals)) Add(at, "variable " + r.Gvar + " does not exist.");
                if (GameText.Missing(r.Words) is string no && no.Length > 0) list.Add(GameText.NoLetter(no, at));
            }
            for (int i = 0; i < Slides.Count; i++)
            {
                EndingSlide s = Slides[i];
                string at = "Ending " + (i + 1);
                Common(at, s);
                if (!DialogueDocument.IsValidName(s.Voice + ".MSG", out _)) Add(at, "the narrator file needs a name of 1 to 8 letters, numbers, _ or -.");
                if (pictures?.Problem(s.Art) is string bad) Add(at, bad);
                if (StoryTexts.SlideLines(s.Words).Count > MostSlideLines) Add(at, "the text is too long. The game shows " + MostSlideLines + " lines, one after the other.");
            }
            for (int i = 0; i < Deaths.Count; i++)
            {
                DeathEnding d = Deaths[i];
                string at = "Death " + (i + 1);
                if (d.Gvar != -1) Common(at, d);
                else if (GameText.Missing(d.Words) is string no && no.Length > 0) list.Add(GameText.NoLetter(no, at));
                if (!DialogueDocument.IsValidName(d.Voice + ".MSG", out _)) Add(at, "the narrator file needs a name of 1 to 8 letters, numbers, _ or -.");
                if (d.Chance < 0 || d.Chance > 100) Add(at, "the chance goes from 0 to 100.");
                if (d.Words != d.WordsWas && d.Words.Length > MostDeathLetters) Add(at, "the text is too long. The game has room for " + MostDeathLetters + " letters, this one has " + d.Words.Length + ".");
                if (d.Words != d.WordsWas && d.Words.Contains(":")) Add(at, "the text cannot have a colon: the game takes it for the end of a line number.");
            }
            for (int i = 0; i < Disks.Count; i++)
            {
                Holodisk h = Disks[i];
                string at = h.Name.Trim().Length > 0 ? "Holodisk " + h.Name.Trim() : "Holodisk " + (i + 1);
                Common(at, h);
                if (GameText.Missing(h.Name) is string no && no.Length > 0) list.Add(GameText.NoLetter(no, at));
                if (h.Name.Trim().Length == 0) Add(at, "give it a name.");
                if (h.Words.Trim().Length == 0) Add(at, "write its text.");
                if (StoryTexts.DiskLines(h.Words).Count > MostDiskLines) Add(at, "the text is too long. The Pip-Boy reads " + MostDiskLines + " lines.");
            }
            var files = Slides.Concat<StoryRow>(Deaths).GroupBy(s => VoiceOf(s).Trim().ToLowerInvariant());
            foreach (var same in files.Where(g => g.Select(s => s.Words).Distinct().Count() > 1))
                list.Add("The narrator file " + same.Key + " has two different texts. Give one of them another file.");
            return list;
        }
    }
}
