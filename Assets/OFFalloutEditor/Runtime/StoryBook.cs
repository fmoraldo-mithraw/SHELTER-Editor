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
        /// <summary>The narrator file it was read from; empty for a new one and for a holodisk.</summary>
        public string VoiceWas = "";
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
        /// <summary>The most lines the game takes for one ending, bytes of the text of a death, and lines of a holodisk.</summary>
        public const int MostSlideLines = 50, MostDeathBytes = 512, MostDiskLines = 498;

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
            foreach (StoryRow r in Slides.Concat<StoryRow>(Deaths).Where(r => Same(VoiceOf(r), VoiceOf(row)))) r.Words = words;
        }

        public static string VoiceOf(StoryRow row) { return row is EndingSlide s ? s.Voice : row is DeathEnding d ? d.Voice : ""; }
        internal static bool Same(string a, string b) { return string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase); }

        /// <summary>The text a narrator file has now: that of another row with the same file, or the one in the game. Null when there is none.</summary>
        public string TextAt(string voice, StoryRow except, GameFileSystem fs)
        {
            StoryRow other = Slides.Concat<StoryRow>(Deaths).FirstOrDefault(r => r != except && Same(VoiceOf(r), voice));
            return other != null ? other.Words : fs.FileExists(TextOf(voice)) ? StoryTexts.ReadNarrator(fs.ReadFile(TextOf(voice))) : null;
        }

        /// <summary>Takes a row out. The notes above it stay: they can be about the whole list, or about what follows.</summary>
        public static void Delete<T>(List<T> rows, int at, ref string end) where T : StoryRow
        {
            if (at + 1 < rows.Count) rows[at + 1].Before = rows[at].Before + rows[at + 1].Before; else end = rows[at].Before + end;
            rows.RemoveAt(at);
        }

        /// <summary>Swaps a row with its neighbour. The notes stay where they are.</summary>
        public static void Move<T>(List<T> rows, int at, int by) where T : StoryRow
        {
            (rows[at], rows[at + by]) = (rows[at + by], rows[at]);
            (rows[at].Before, rows[at + by].Before) = (rows[at + by].Before, rows[at].Before);
        }
    }
}
