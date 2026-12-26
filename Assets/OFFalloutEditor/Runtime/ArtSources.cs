using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>Where a picture comes from: the game and its mods, or one of the places the editor can take art from.</summary>
    public enum ArtSource { Game, Rotators, Hero, Heads, Archive, Sonora, Nevada, Resurrection, Other }

    /// <summary>
    /// Which critters, scenery, tiles and heads of a game came in through Community art. A small file in the game's data folder keeps it, because
    /// the numbers belong to that game.
    /// </summary>
    public sealed class ArtSources
    {
        public const string File = "shelter_community.txt";
        public const string Object = "object", Tile = "tile", Head = "head", Moves = "moves";
        public static readonly string[] Labels = { "Game and mods", "Rotators", "Hero Appearance", "Talking heads", "FRM archives", "Sonora", "Nevada", "Resurrection", "Other games" };
        public static readonly int Count = Labels.Length, All = (1 << Labels.Length) - 1;

        private sealed class Entry
        {
            public ArtSource Source;
            public string Kind = "", Id = "";
            public int Number;
        }

        private readonly List<Entry> entries = new List<Entry>();
        private readonly HashSet<string> ids = new HashSet<string>();
        private readonly Dictionary<(string, int), ArtSource> of = new Dictionary<(string, int), ArtSource>();

        public static ArtSources Read(byte[] data)
        {
            var s = new ArtSources();
            if (data == null) return s;
            foreach (string line in Encoding.UTF8.GetString(data).Replace("\r", "").Split('\n'))
            {
                string[] p = line.Split('|');
                if (p.Length < 4 || !Enum.TryParse(p[0], out ArtSource from) || !Enum.IsDefined(typeof(ArtSource), from)) continue;
                if (int.TryParse(p[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int number)) s.Note(from, p[1], number, p[3]);
            }
            return s;
        }

        public static ArtSources Load(GameFileSystem fs) { return Read(fs == null ? null : fs.ReadFile(File)); }

        public byte[] Write()
        {
            var text = new StringBuilder("# Art that S.H.E.L.T.E.R. added. The editor needs this file to show it by its source.\r\n");
            foreach (Entry e in entries) text.Append(string.Join("|", e.Source, e.Kind, e.Number.ToString(CultureInfo.InvariantCulture), e.Id)).Append("\r\n");
            return new UTF8Encoding(false).GetBytes(text.ToString());
        }

        /// <summary>"id" is the set or the file it came from.</summary>
        public void Note(ArtSource from, string kind, int number, string id)
        {
            entries.Add(new Entry { Source = from, Kind = kind, Number = number, Id = (id ?? "").Replace('|', '/').Replace('\n', ' ') });
            ids.Add(entries[entries.Count - 1].Id);
            of[(kind, number)] = from;
        }

        public ArtSource OfObject(int pid) { return of.TryGetValue((Object, pid), out ArtSource s) ? s : ArtSource.Game; }
        public ArtSource OfTile(int tile) { return of.TryGetValue((Tile, tile), out ArtSource s) ? s : ArtSource.Game; }
        public ArtSource OfHead(int head) { return of.TryGetValue((Head, head), out ArtSource s) ? s : ArtSource.Game; }

        /// <summary>Everything that was added, in order.</summary>
        public IEnumerable<(ArtSource source, string kind, int number, string id)> Added
        {
            get { return entries.Select(e => (e.Source, e.Kind, e.Number, e.Id)); }
        }

        /// <summary>True when this set is in the game already.</summary>
        public bool Has(string id) { return ids.Contains(id); }

        public static bool Shows(int mask, ArtSource from) { return (mask & 1 << (int)from) != 0; }
    }
}
