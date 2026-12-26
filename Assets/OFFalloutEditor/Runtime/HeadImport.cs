using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// Adds a talking head from one still picture. The game asks for twelve files: the moods, the ways between them, and the mouth.
    /// All of them get the same picture, so the head never moves.
    /// </summary>
    public static class HeadImport
    {
        public const string List = "art/heads/heads.lst";
        /// <summary>What the file names end with. The fidgets have a number: heads.lst says how many there are of each mood.</summary>
        public static readonly string[] Endings = { "gv", "gf1", "gn", "ng", "nf1", "nb", "bn", "bf1", "bv", "gp", "np", "bp" };
        /// <summary>A name of 8 letters at most, with three of them for the ending.</summary>
        private const int LongestName = 5;

        /// <summary>A free name for the head, close to that of the file.</summary>
        public static string NameFor(ICollection<string> used, string file)
        {
            string name = CharacterProject.CleanTail(Path.GetFileNameWithoutExtension(file));
            if (name.Length == 0) name = "head";
            string first = name.Substring(0, Math.Min(LongestName, name.Length));
            for (int n = 2; used.Contains(first); n++)
            {
                string tail = n.ToString();
                first = name.Substring(0, Math.Min(LongestName - tail.Length, name.Length)) + tail;
            }
            return first;
        }

        /// <summary>Makes a picture fit the dialogue window and gives it the colours of the game. Smaller ones keep their size.</summary>
        public static byte[] FromPicture(uint[] pixels, int width, int height, uint[] palette)
        {
            float scale = Math.Min(1f, Math.Min(TalkingHeads.Width / (float)width, TalkingHeads.Height / (float)height));
            int w = Math.Max(1, (int)(width * scale)), h = Math.Max(1, (int)(height * scale));
            var small = new uint[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++) small[y * w + x] = pixels[Math.Min(height - 1, (int)(y / scale)) * width + Math.Min(width - 1, (int)(x / scale))];
            return FrmPicture.Make(small, w, h, palette, null, false);
        }

        /// <summary>What is wrong with the picture of a head, or null.</summary>
        public static string Problem(byte[] frm)
        {
            string bad = FrmPicture.Problem(frm, false, out int width, out int height);
            if (bad == null && (width > TalkingHeads.Width || height > TalkingHeads.Height)) bad = "It is larger than " + TalkingHeads.Width + " x " + TalkingHeads.Height + ".";
            return bad;
        }

        /// <summary>Writes heads and returns their lines in heads.lst.</summary>
        public static List<int> Write(GameFileSystem fs, IList<(string file, byte[] frm)> pictures)
        {
            byte[] list = fs.ReadFile(List);
            if (list == null) throw new FileNotFoundException("The game has no " + List + ".");
            string[] lines = ProtoDatabase.SplitLines(list);
            var used = new HashSet<string>(lines.Select(l => l.Trim().Split(',', ';', ' ', '\t')[0].ToLowerInvariant()));
            var names = new List<string>();
            foreach (var p in pictures)
            {
                string bad = Problem(p.frm);
                if (bad != null) throw new InvalidDataException(Path.GetFileName(p.file) + ": " + bad);
                string name = NameFor(used, p.file);
                used.Add(name);
                names.Add(name);
            }
            for (int i = 0; i < names.Count; i++)
                foreach (string end in Endings) GameList.Write(fs, "art/heads/" + names[i] + end + ".frm", pictures[i].frm, false, false);
            // The list last: heads nobody lists do no harm.
            GameList.Append(fs, List, names.Select(n => n + ",1,1,1").ToList());
            return Enumerable.Range(lines.Length, names.Count).ToList();
        }
    }
}
