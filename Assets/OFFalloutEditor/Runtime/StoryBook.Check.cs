using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    public sealed partial class StoryBook
    {
        /// <summary>What is wrong with one row. The key says the same without the place in the list, which changes when rows move.</summary>
        private struct Problem { public string Key, Text; }

        /// <summary>What is wrong, each with the name of what it is about. Globals is the number of the game's variables; 0 when it is not known.</summary>
        public List<string> Problems(int globals, EndingPictures pictures) { return Find(globals, pictures).Select(p => p.Text).ToList(); }

        /// <summary>The problems that another book, such as the one on the disk, does not have. Some games ship lines that look wrong here.</summary>
        public List<string> NewProblems(StoryBook old, int globals, EndingPictures pictures)
        {
            var known = new HashSet<string>(old.Find(globals, pictures).Select(p => p.Key));
            return Find(globals, pictures).Where(p => !known.Contains(p.Key)).Select(p => p.Text).ToList();
        }

        private List<Problem> Find(int globals, EndingPictures pictures)
        {
            var list = new List<Problem>();
            void Add(string at, string key, string wrong) { list.Add(new Problem { Key = key + ": " + wrong, Text = at + ": " + wrong }); }
            void Common(string at, string key, StoryRow r, string text)
            {
                if (globals > 0 && (r.Gvar < 0 || r.Gvar >= globals) && !(r is DeathEnding && r.Gvar == -1)) Add(at, key, "variable " + r.Gvar + " does not exist.");
                if (GameText.Missing(text) is string no && no.Length > 0) list.Add(new Problem { Key = key + ": letters " + no, Text = GameText.NoLetter(no, at) });
            }
            void Voice(string at, string key, string voice)
            {
                if (!DialogueDocument.IsValidName(voice + ".MSG", out _)) Add(at, key, "the narrator file needs a name of 1 to 8 letters, numbers, _ or -.");
            }
            for (int i = 0; i < Slides.Count; i++)
            {
                EndingSlide s = Slides[i];
                string at = "Ending " + (i + 1), key = "Ending " + s.Voice + " " + s.Gvar + " " + s.Value;
                Common(at, key, s, s.Words);
                Voice(at, key, s.Voice);
                if (pictures?.Problem(s.Art) is string bad) Add(at, key, bad);
                if (StoryTexts.SlideLines(s.Words).Count > MostSlideLines) Add(at, key, "the text is too long. The game shows " + MostSlideLines + " lines, one after the other.");
            }
            for (int i = 0; i < Deaths.Count; i++)
            {
                DeathEnding d = Deaths[i];
                string at = "Death " + (i + 1), key = "Death " + d.Voice + " " + d.Gvar + " " + d.Value;
                Common(at, key, d, d.Words);
                Voice(at, key, d.Voice);
                if (d.Chance < 0 || d.Chance > 100) Add(at, key, "the chance goes from 0 to 100.");
                if (d.Words == d.WordsWas) continue;
                int size = GameText.Missing(d.Words).Length > 0 ? 0 : StoryTexts.DeathBytes(d.Words);
                if (size > MostDeathBytes) Add(at, key, "the text is too long by " + (size - MostDeathBytes) + " letters. Every line needs 4 more than it shows.");
                if (d.Words.Contains(":")) Add(at, key, "the text cannot have a colon: the game takes it for the end of a line number.");
            }
            for (int i = 0; i < Disks.Count; i++)
            {
                Holodisk h = Disks[i];
                string at = h.Name.Trim().Length > 0 ? "Holodisk " + h.Name.Trim() : "Holodisk " + (i + 1), key = "Holodisk " + h.NameId + " " + h.TextId;
                Common(at, key, h, h.Name + h.Words);
                if (h.Name.Trim().Length == 0) Add(at, key, "give it a name.");
                if (h.Words.Trim().Length == 0) Add(at, key, "write its text.");
                if (StoryTexts.DiskLines(h.Words).Count > MostDiskLines) Add(at, key, "the text is too long. The Pip-Boy reads " + MostDiskLines + " lines.");
            }
            var files = Slides.Concat<StoryRow>(Deaths).GroupBy(s => VoiceOf(s).Trim().ToLowerInvariant());
            foreach (var same in files.Where(g => g.Select(s => s.Words).Distinct().Count() > 1))
                Add("The narrator file " + same.Key, "File " + same.Key, "it has two different texts. Give one of them another file.");
            return list;
        }
    }
}
