using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// The pictures of the endings. The game keeps them with those of its windows, by number, and each has colours of its own in a file beside it.
    /// It copies 640 x 480 dots without looking, so a picture of another size would show rubbish or stop the game.
    /// </summary>
    public sealed class EndingPictures
    {
        public const int Width = 640, Height = 480;
        private const string Folder = "art/intrface/", ListFile = "art/intrface/intrface.lst";

        private readonly GameFileSystem fs;
        private readonly Dictionary<int, string> looked = new Dictionary<int, string>();
        /// <summary>The names of the pictures, by number.</summary>
        public readonly List<string> Names;
        private List<int> fitting;

        public EndingPictures(GameFileSystem fs)
        {
            this.fs = fs;
            byte[] list = fs.ReadFile(ListFile);
            string[] lines = list == null ? new string[0] : ProtoDatabase.SplitLines(list);
            Names = lines.Select(l => l.Split(',', ';', ' ', '\t')[0].Trim().ToLowerInvariant()).ToList();
        }

        public string NameOf(int number) { return number >= 0 && number < Names.Count ? Path.GetFileNameWithoutExtension(Names[number]) : "picture " + number; }

        /// <summary>Why the game cannot show this picture; null when it can.</summary>
        public string Problem(int number)
        {
            if (looked.TryGetValue(number, out string known)) return known;
            string wrong = null;
            byte[] frm = number >= 0 && number < Names.Count ? fs.ReadFile(Folder + Names[number]) : null;
            if (frm == null) wrong = "the game has no picture " + number + ".";
            else if (FrmPicture.Problem(frm, false, out int w, out int h) is string bad) wrong = bad;
            else if (h != Height || (number == EndingSlide.Panning ? w < Width : w != Width))
                wrong = "the picture " + NameOf(number) + " is " + w + " x " + h + ". It must be " + Width + " x " + Height + ".";
            return looked[number] = wrong;
        }

        /// <summary>The numbers of all pictures that can be an ending. It reads every picture of the game's windows once, which takes a moment.</summary>
        public List<int> Fitting() { return fitting ?? (fitting = Enumerable.Range(0, Names.Count).Where(i => Problem(i) == null).ToList()); }

        /// <summary>The picture in its own colours, made smaller by a whole number; the panning one shows its middle. Null when it cannot be shown.</summary>
        public uint[] Small(int number, int step, out int width, out int height)
        {
            width = Width / step; height = Height / step;
            if (Problem(number) != null) return null;
            byte[] frm = fs.ReadFile(Folder + Names[number]);
            uint[] colours = Colours(fs.ReadFile(Folder + NameOf(number) + ".pal") ?? fs.ReadFile("color.pal"));
            int wide = frm[0x3E] << 8 | frm[0x3F], left = (wide - Width) / 2;
            var px = new uint[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++) px[y * width + x] = colours[frm[0x4A + y * step * wide + left + x * step]];
            return px;
        }

        private static uint[] Colours(byte[] pal)
        {
            var c = new uint[256];
            for (int i = 0; i < 256; i++)
            {
                uint Part(int k) { int v = pal != null && pal.Length >= 768 ? pal[i * 3 + k] : i / 4; return v > 63 ? 0u : (uint)(v << 2 | v >> 4); }
                c[i] = 0xFF000000u | Part(0) << 16 | Part(1) << 8 | Part(2);
            }
            return c;
        }

        /// <summary>
        /// Puts a picture of the user into the game and returns its number. The colours file is a copy of the game's own colours: without one, the
        /// ending would be shown in the colours of the picture before it.
        /// </summary>
        public int Add(string name, SheetPicture p, uint[] palette)
        {
            if (p.Width != Width || p.Height != Height) throw new InvalidDataException("The picture is " + p.Width + " x " + p.Height + " pixels. An ending must be " + Width + " x " + Height + ".");
            if (name.Length == 0 || ArtImport.CleanName(name) != name) throw new InvalidDataException("The name must be 1 to 8 small letters or digits.");
            string file = Folder + name + ".frm", colours = Folder + name + ".pal";
            if (Names.Contains(name + ".frm") || fs.FileExists(file) || fs.FileExists(colours)) throw new InvalidDataException("The game already has a picture with the name " + name + ".");
            if (Names.Count == 0) throw new FileNotFoundException("The game has no " + ListFile + ".");
            if (Names.Count >= MapConstants.ArtLimit) throw new InvalidDataException("The game has no room for more of these pictures.");
            byte[] pal = fs.ReadFile("color.pal");
            if (pal == null) throw new FileNotFoundException("The game has no color.pal.");
            uint[] solid = p.Pixels.Select(c => c >> 24 < 128 ? 0xFF000000u : c).ToArray();
            byte[] frm = FrmPicture.Make(solid, Width, Height, palette, null, false);
            fs.NeedVisible(file, colours, ListFile);
            GameList.Write(fs, file, frm, false, false);
            GameList.Write(fs, colours, pal, false, false);
            GameList.Append(fs, ListFile, new[] { name + ".frm" });
            Names.Add(name + ".frm");
            fitting?.Add(Names.Count - 1);
            return Names.Count - 1;
        }
    }
}
