using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    public sealed partial class StoryBook
    {
        private static readonly Encoding Latin = Encoding.GetEncoding(28591);
        private static readonly char[] Between = { ' ', '\t', ',' };

        public static StoryBook Load(GameFileSystem fs)
        {
            var b = new StoryBook();
            b.SlidesEnd = Rows(fs.ReadFile(SlideList), 4, (t, row) =>
            {
                var s = new EndingSlide { Gvar = Int(t[0]), Value = Int(t[1]), Art = Int(t[2]), Voice = t[3], Direction = t.Length > 4 ? Int(t[4], 1) : 1 };
                s.VoiceWas = s.Voice;
                s.Words = s.WordsWas = StoryTexts.ReadNarrator(fs.ReadFile(TextOf(s.Voice)));
                b.Slides.Add(s);
                return s;
            });
            b.DeathsEnd = Rows(fs.ReadFile(DeathList), 7, (t, row) =>
            {
                int[] n = t.Take(6).Select(x => Int(x)).ToArray();
                var d = new DeathEnding { Gvar = n[0], Value = n[1], Known = n[2], NotKnown = n[3], Level = n[4], Chance = n[5], Voice = t[6] };
                d.VoiceWas = d.Voice;
                d.Words = d.WordsWas = StoryTexts.ReadNarrator(fs.ReadFile(TextOf(d.Voice)));
                b.Deaths.Add(d);
                return d;
            });
            DialogueDocument texts = DialogueDocument.Read("PIPBOY.MSG", fs.ReadFile(DiskTexts));
            b.DisksEnd = Rows(fs.ReadFile(DiskList), 3, (t, row) =>
            {
                var h = new Holodisk { Gvar = Int(t[0]), NameId = Int(t[1]), TextId = Int(t[2]), NameIdWas = Int(t[1]), TextIdWas = Int(t[2]) };
                h.Name = h.NameWas = texts.Entries.FirstOrDefault(e => e.Id == h.NameId)?.Text ?? "";
                h.Words = h.WordsWas = StoryTexts.ReadDisk(texts, h.TextId, out _) ?? "";
                b.Disks.Add(h);
                return h;
            });
            return b;
        }

        /// <summary>Goes through a list as the game does: notes start with #, a line with too few values is passed over. Returns what is left.</summary>
        private static string Rows(byte[] file, int values, Func<string[], string, StoryRow> make)
        {
            if (file == null) return "";
            var before = new StringBuilder();
            string text = Latin.GetString(file);
            for (int at = 0; at < text.Length;)
            {
                int end = text.IndexOf('\n', at);
                string raw = text.Substring(at, (end < 0 ? text.Length : end + 1) - at), line = raw.Trim();
                at += raw.Length;
                string[] t = Values(line);
                if (line.Length == 0 || line[0] == '#' || t.Length < values) { before.Append(raw); continue; }
                StoryRow row = make(t, raw);
                row.Before = before.ToString();
                row.Raw = raw;
                before.Length = 0;
            }
            return before.ToString();
        }

        private static string[] Values(string line) { return line.Split(Between, StringSplitOptions.RemoveEmptyEntries); }
        private static int Int(string s, int other = 0) { return int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) ? n : other; }

        private static string Line(StoryRow r)
        {
            if (r is EndingSlide s) return s.Gvar + ", " + s.Value + ", " + s.Art + ", " + s.Voice.Trim() + (s.Direction == 1 ? "" : ", " + s.Direction);
            if (r is DeathEnding d) return string.Join(", ", new object[] { d.Gvar, d.Value, d.Known, d.NotKnown, d.Level, d.Chance, d.Voice.Trim() });
            var h = (Holodisk)r;
            return h.Gvar + ", " + h.NameId + ", " + h.TextId;
        }

        /// <summary>True when the line that was read says the same as the row does now.</summary>
        private static bool AsRead(StoryRow r)
        {
            string[] was = Values(r.Raw.Trim()), now = Values(Line(r));
            // The way a picture moves can be left out. Words after it are a note, not a way.
            if (r is EndingSlide s && s.Direction != (was.Length > 4 ? Int(was[4], 1) : 1)) return false;
            return r.Raw.Length > 0 && was.Length >= now.Length && now.SequenceEqual(was.Take(now.Length), StringComparer.OrdinalIgnoreCase);
        }

        private static byte[] WriteList(IEnumerable<StoryRow> rows, string end)
        {
            var sb = new StringBuilder();
            foreach (StoryRow r in rows)
            {
                string add = r.Before + (AsRead(r) ? r.Raw : Line(r) + "\r\n");
                // The last line of a file may have no line end. It gets one when something follows.
                if (sb.Length > 0 && sb[sb.Length - 1] != '\n') sb.Append("\r\n");
                sb.Append(add);
            }
            if (end.Length > 0 && sb.Length > 0 && sb[sb.Length - 1] != '\n') sb.Append("\r\n");
            return Latin.GetBytes(sb.Append(end).ToString());
        }

        /// <summary>Every file that would change, by its place below the data folder. New holodisks get their message numbers here.</summary>
        public Dictionary<string, byte[]> Files(GameFileSystem fs)
        {
            var files = new Dictionary<string, byte[]>();
            byte[] texts = DiskMessages(fs);
            void Add(string rel, byte[] data)
            {
                byte[] now = fs.ReadFile(rel);
                if (now == null ? data.Length > 0 : !now.SequenceEqual(data)) files[rel] = data;
            }
            foreach (StoryRow r in Slides.Concat<StoryRow>(Deaths))
            {
                string voice = VoiceOf(r), file = TextOf(voice);
                // A text that was not touched here may be newer on the disk.
                if (r.Words == r.WordsWas && Same(voice, r.VoiceWas)) continue;
                if (StoryTexts.ReadNarrator(fs.ReadFile(file)) != r.Words) files[file] = StoryTexts.WriteNarrator(r.Words, "the text of " + voice);
            }
            if (texts != null) files[DiskTexts] = texts;
            Add(SlideList, WriteList(Slides, SlidesEnd));
            Add(DeathList, WriteList(Deaths, DeathsEnd));
            Add(DiskList, WriteList(Disks, DisksEnd));
            return files;
        }

        /// <summary>
        /// The Pip-Boy's texts with those of changed holodisks, or null when none changed. A disk that needs more room than it had goes to the end,
        /// because the messages of a disk stand in a row.
        /// </summary>
        private byte[] DiskMessages(GameFileSystem fs)
        {
            // The numbers are given out anew each time, so a save that could not be finished leaves no gaps.
            foreach (Holodisk h in Disks) { h.NameId = h.NameIdWas; h.TextId = h.TextIdWas; }
            List<Holodisk> changed = Disks.Where(h => h.NameId < 0 || h.TextId < 0 || h.Words != h.WordsWas || h.Name != h.NameWas).ToList();
            if (changed.Count == 0) return null;
            byte[] data = fs.ReadFile(DiskTexts);
            if (data == null) throw new FileNotFoundException("The game has no " + DiskTexts + ".");
            DialogueDocument doc = DialogueDocument.Read("PIPBOY.MSG", data);
            foreach (Holodisk h in changed)
            {
                if (h.TextId < 0 || h.Words != h.WordsWas) PutDisk(doc, h);
                if (h.NameId < 0) h.NameId = Highest(doc) + 1;
                Put(doc, h.NameId, h.Name.Trim());
            }
            return doc.WriteBytes();
        }

        private void PutDisk(DialogueDocument doc, Holodisk h)
        {
            List<string> lines = StoryTexts.DiskLines(h.Words);
            lines.Add(StoryTexts.DiskEnd);
            int had = 0;
            // Another disk can show the same text; then this one gets its own.
            bool alone = h.TextId >= 0 && Disks.Count(o => o.TextId == h.TextId) == 1 && StoryTexts.ReadDisk(doc, h.TextId, out had) != null;
            if (alone) doc.Entries.RemoveAll(e => e.Id >= h.TextId && e.Id < h.TextId + had);
            var taken = new HashSet<int>(doc.Entries.Select(e => e.Id));
            if (!alone || Enumerable.Range(h.TextId, lines.Count).Any(taken.Contains)) h.TextId = (Highest(doc) / 100 + 1) * 100;
            for (int i = 0; i < lines.Count; i++) Put(doc, h.TextId + i, lines[i]);
        }

        private int Highest(DialogueDocument doc)
        {
            return Math.Max(doc.Entries.Count == 0 ? 0 : doc.Entries.Max(e => e.Id), Disks.Max(d => Math.Max(d.NameId, d.TextId)));
        }

        private static void Put(DialogueDocument doc, int id, string text)
        {
            DialogueEntry e = doc.Entries.FirstOrDefault(x => x.Id == id);
            if (e == null) doc.Entries.Add(new DialogueEntry { Id = id, Text = text }); else e.Text = text;
        }

        /// <summary>Writes all that changed, and returns the names of the files. Everything is worked out before the first one is written.</summary>
        public List<string> Save(GameFileSystem fs)
        {
            Dictionary<string, byte[]> files = Files(fs);
            fs.NeedVisible(files.Keys.ToArray());
            // Texts before lists: a text nobody asks for does no harm, a list that names a missing text does.
            foreach (string rel in files.Keys.OrderBy(k => k.StartsWith("text/", StringComparison.Ordinal) ? 0 : 1).ToList())
                GameList.Write(fs, rel, files[rel], true, false);
            return files.Keys.Select(fs.Localized).ToList();
        }
    }
}
