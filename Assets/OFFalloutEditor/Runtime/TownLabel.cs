using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>
    /// The name of a place in the town list beside the world map: a picture of 82 x 18 pixels. The letters are drawn as lines in the
    /// colours of the game's own labels, on the game's own blue plate, so they do not depend on the language of the game.
    /// The idea is from M.U.C.K.
    /// </summary>
    public static class TownLabel
    {
        public const int Width = 82, Height = 18;
        private const int Room = 76;
        private const string Folder = "art/intrface/", ListFile = "art/intrface/intrface.lst", Plate = "wm_ncr.frm";
        private const uint Ink = 0xC8C8E6, Shade = 0x0C1424, Blue = 0x20385D;

        /// <summary>
        /// Each letter as lines on a grid of 5 by 7 points. Two digits are one point, across and down, and a gap lifts the pen.
        /// </summary>
        private static readonly Dictionary<char, string> letters = new Dictionary<char, string>
        {
            ['A'] = "062046 1434", ['B'] = "06003041423303 3344453606", ['C'] = "4130100105163645", ['D'] = "06003041453606",
            ['E'] = "40000646 0333", ['F'] = "400006 0333", ['G'] = "41301001051636454323", ['H'] = "0006 4046 0343", ['I'] = "0006",
            ['J'] = "4045361605", ['K'] = "0006 400346", ['L'] = "000646", ['M'] = "0600234046", ['N'] = "06004640",
            ['O'] = "103041453616050110", ['P'] = "06003041423303", ['Q'] = "103041453616050110 2446", ['R'] = "06003041423303 2346",
            ['S'] = "413010010213334445361605", ['T'] = "0040 2026", ['U'] = "000516364540", ['V'] = "002640", ['W'] = "0016233640",
            ['X'] = "0046 4006", ['Y'] = "002340 2326", ['Z'] = "00400646",
            ['0'] = "103041453616050110", ['1'] = "112026", ['2'] = "01103041420646", ['3'] = "01103041423313 334445361605",
            ['4'] = "36300444", ['5'] = "400002324345361605", ['6'] = "30100105163645443303", ['7'] = "004026",
            ['8'] = "103041423313020110 1304051636454433", ['9'] = "16364541301001021343",
            ['-'] = "1333", ['\''] = "0001", ['.'] = "0606", ['!'] = "0004 0606", ['/'] = "0640"
        };
        private const string Thin = "I'.!";

        /// <summary>Letter width, gap, letter height and half the width of a line. The first that fits is taken.</summary>
        private static readonly float[][] sizes =
        {
            new[] { 7f, 4f, 9f, 0.8f }, new[] { 6f, 3.5f, 9f, 0.75f }, new[] { 6f, 3f, 8f, 0.7f }, new[] { 5f, 2.5f, 8f, 0.65f },
            new[] { 4f, 2f, 8f, 0.55f }, new[] { 4f, 1.6f, 8f, 0.5f }, new[] { 3f, 2f, 8f, 0.45f }
        };

        /// <summary>Capitals without accents, as the game's own labels in French have them.</summary>
        public static string Plain(string words)
        {
            string open = (words ?? "").Trim().Replace('\u2019', '\'').ToUpperInvariant().Replace("\u0152", "OE").Replace("\u00C6", "AE").Replace("\u0141", "L");
            var plain = new string(open.Normalize(NormalizationForm.FormD).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray());
            return string.Join(" ", plain.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
        }

        /// <summary>Why these words cannot be a label; null when they can.</summary>
        public static string Problem(string words)
        {
            string text = Plain(words);
            if (text.Length == 0) return "Type a name.";
            string strange = new string(text.Where(c => c != ' ' && !letters.ContainsKey(c)).Distinct().ToArray());
            if (strange.Length > 0) return "The label has no letter for: " + strange;
            return SizeFor(text) == null ? "This name is too long for the label. Use a shorter one." : null;
        }

        private static float[] SizeFor(string text) { return sizes.FirstOrDefault(s => Long(text, s) <= Room); }
        private static float Wide(char c, float[] size) { return c == ' ' ? size[0] * 0.3f : Thin.IndexOf(c) >= 0 ? 1f : size[0]; }
        private static float Long(string text, float[] size) { return text.Sum(c => Wide(c, size) + size[1]) - size[1]; }

        /// <summary>The label as numbers of the game's colours, rows from the top.</summary>
        public static byte[] Draw(string words, GameFileSystem fs, uint[] palette)
        {
            if (Problem(words) is string bad) throw new InvalidDataException(bad);
            string text = Plain(words);
            float[] size = SizeFor(text);
            byte[] plate = EmptyPlate(fs, palette);
            var ink = new float[Width * Height];
            float left = (Width - Long(text, size)) / 2f, top = (Height - size[2]) / 2f;
            foreach (char c in text)
            {
                if (c != ' ') Letter(ink, letters[c], left, top, size);
                left += Wide(c, size) + size[1];
            }
            var label = new byte[plate.Length];
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                {
                    int i = y * Width + x;
                    float shade = x > 0 && y > 0 ? ink[i - Width - 1] : 0f;
                    label[i] = ink[i] < 0.08f && shade < 0.08f ? plate[i]
                        : FrmPicture.Nearest(Mix(Mix(palette[plate[i]], Shade, shade * 0.8f), Ink, ink[i]), palette);
                }
            return label;
        }

        /// <summary>Lays the lines of a letter. A pixel is as full as the line comes near its middle.</summary>
        private static void Letter(float[] ink, string lines, float left, float top, float[] size)
        {
            foreach (string line in lines.Split(' '))
                for (int k = 0; k + 3 < line.Length; k += 2)
                {
                    float X(int at) { return left + (line[at] - '0') * (size[0] - 1f) / 4f + 0.5f; }
                    float Y(int at) { return top + (line[at] - '0') * (size[2] - 1f) / 6f + 0.5f; }
                    float ax = X(k), ay = Y(k + 1), bx = X(k + 2), by = Y(k + 3), dx = bx - ax, dy = by - ay, length = dx * dx + dy * dy;
                    for (int y = 0; y < Height; y++)
                        for (int x = 0; x < Width; x++)
                        {
                            float px = x + 0.5f - ax, py = y + 0.5f - ay;
                            float t = length == 0f ? 0f : Math.Max(0f, Math.Min(1f, (px * dx + py * dy) / length));
                            float far = (float)Math.Sqrt((px - t * dx) * (px - t * dx) + (py - t * dy) * (py - t * dy));
                            int i = y * Width + x;
                            ink[i] = Math.Max(ink[i], Math.Max(0f, Math.Min(1f, size[3] + 0.5f - far)));
                        }
                }
        }

        private static uint Mix(uint a, uint b, float part)
        {
            uint One(int shift) { return (uint)Math.Round((a >> shift & 255) * (1f - part) + (b >> shift & 255) * part) << shift; }
            return One(16) | One(8) | One(0);
        }

        /// <summary>The label of NCR without its three letters: the clean plate left of them goes over them. Plain blue when the game has none.</summary>
        private static byte[] EmptyPlate(GameFileSystem fs, uint[] palette)
        {
            const int from = 7, clean = 16, first = 24, last = 62;
            byte[] frm = fs.ReadFile(Folder + Plate);
            if (FrmPicture.Problem(frm, false, out int w, out int h) != null || w != Width || h != Height)
                return Enumerable.Repeat(FrmPicture.Nearest(Blue, palette), Width * Height).ToArray();
            var plate = new byte[Width * Height];
            Array.Copy(frm, 0x4A, plate, 0, plate.Length);
            for (int y = 2; y < Height - 1; y++)
                for (int x = first; x < last; x++)
                {
                    // There and back again, so that no seam shows.
                    int step = (x - first) % (clean * 2);
                    plate[y * Width + x] = plate[y * Width + from + (step < clean ? clean - 1 - step : step - clean)];
                }
            return plate;
        }

        /// <summary>
        /// Puts the label into the game, or into the open mod, and returns its number for the place. The same label is not added twice.
        /// </summary>
        public static int Add(GameFileSystem fs, string words, uint[] palette)
        {
            byte[] frm = FrmPicture.Pack(Draw(words, fs, palette), Width, Height, 0, 0, 0, 0);
            byte[] list = fs.ReadFile(ListFile);
            if (list == null) throw new FileNotFoundException("The game has no " + ListFile + ".");
            List<string> names = ProtoDatabase.SplitLines(list).Select(l => l.Split(',', ';', ' ', '\t')[0].Trim().ToLowerInvariant()).ToList();
            int same = names.FindIndex(n => n.StartsWith("wm_") && (fs.ReadFile(Folder + n) ?? new byte[0]).SequenceEqual(frm));
            if (same >= 0) return same;
            if (names.Count >= MapConstants.ArtLimit) throw new InvalidDataException("The game has no room for more of these pictures.");
            string name = FreeName(fs, names, words);
            fs.NeedVisible(Folder + name, ListFile);
            // The picture first: a line in the list without a picture would be worse than a picture nobody uses.
            GameList.Write(fs, Folder + name, frm, false, false);
            GameList.Append(fs, ListFile, new[] { name });
            return names.Count;
        }

        private static string FreeName(GameFileSystem fs, List<string> names, string words)
        {
            string stem = ArtImport.CleanName(Plain(words));
            for (int n = 0; ; n++)
            {
                string tail = n == 0 ? "" : n.ToString(), name = "wm_" + stem.Substring(0, Math.Min(stem.Length, 5 - tail.Length)) + tail + ".frm";
                if (stem.Length + tail.Length > 0 && !names.Contains(name) && !fs.FileExists(Folder + name)) return name;
            }
        }
    }
}
