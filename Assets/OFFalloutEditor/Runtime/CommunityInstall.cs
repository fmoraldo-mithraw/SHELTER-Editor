using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Puts downloaded art into the game, where the game and the editor find it like their own. Nothing of the game loses its number.</summary>
    public static class CommunityInstall
    {
        private const int CritterType = (int)ObjectType.Critter;

        private static string First(string line) { return line.Trim().Split(' ', '\t', ';', ',')[0].ToLowerInvariant(); }

        /// <summary>0 man, 1 woman, 2 creature, from the first letters of the game's own names.</summary>
        public static int SortOf(string art)
        {
            if (art.Length < 2 || art[0] != 'h' && art[0] != 'n') return 2;
            return art[1] == 'f' ? 1 : art[1] == 'm' || art[1] == 'a' ? 0 : 2;
        }

        /// <summary>The critter of the game a new one behaves like: one with the same look, or else one of its sort.</summary>
        public static ProtoInfo LikeFor(GameFileSystem fs, ProtoDatabase db, string art)
        {
            string[] arts = ProtoDatabase.SplitLines(fs.ReadFile(CharacterImport.ArtList));
            string ArtOf(ProtoInfo p) { int n = p.Fid & 0xFFF; return n < arts.Length ? First(arts[n]) : ""; }
            List<ProtoInfo> critters = db.Catalog.Where(p => PidUtil.TypeOf(p.Pid) == CritterType && fs.FileExists("proto/critters/" + p.FileName)).ToList();
            int sort = SortOf(art);
            return critters.FirstOrDefault(p => ArtOf(p) == art)
                ?? critters.FirstOrDefault(p => ArtOf(p).Length == 6 && ArtOf(p).Substring(0, 4) == art.Substring(0, 4))
                ?? critters.FirstOrDefault(p => ArtOf(p).Length == 6 && SortOf(ArtOf(p)) == sort) ?? critters.FirstOrDefault();
        }

        /// <summary>Six letters no critter of the game has.</summary>
        private static string FreeArt(GameFileSystem fs, int sort)
        {
            var used = new HashSet<string>(ProtoDatabase.SplitLines(fs.ReadFile(CharacterImport.ArtList)).Select(First));
            for (int n = 1; ; n++)
            {
                string name = CharacterProject.Prefixes[sort] + "c" + n.ToString("000");
                if (!used.Contains(name)) return name;
            }
        }

        /// <summary>Adds a whole critter. "stand" is its standing picture; the other moves lie beside it. Returns its number.</summary>
        public static int AddCritter(GameFileSystem fs, ProtoDatabase db, string stand, string title, string about)
        {
            var p = new CharacterProject { Name = title, Description = about };
            if (CharacterSource.AddFrmSet(p, stand) == 0) throw new InvalidDataException("There are no moves beside " + Path.GetFileName(stand) + ".");
            string art = Path.GetFileNameWithoutExtension(stand).TrimStart('_').ToLowerInvariant();
            art = art.Substring(0, Math.Max(0, art.Length - 2));
            ProtoInfo like = LikeFor(fs, db, art.PadRight(6, '0'));
            if (like == null) throw new InvalidOperationException("The game has no critter to copy the behaviour of.");
            p.Sort = SortOf(art);
            p.ArtName = FreeArt(fs, p.Sort);
            p.Like = like.Pid;
            CharacterImport.Write(fs, db, p, new CharacterSet(p, null, id => null, code => null));
            return p.Pid;
        }

        /// <summary>
        /// Gives a critter of the game more moves, or better ones. The game prefers a file for each side, so a move the game has that
        /// way stays. Returns how many files were written.
        /// </summary>
        public static int AddMoves(GameFileSystem fs, string art, IEnumerable<string> files, List<string> left)
        {
            if (!ProtoDatabase.SplitLines(fs.ReadFile(CharacterImport.ArtList)).Any(l => First(l) == art)) throw new InvalidOperationException("The game has no critter " + art + ".");
            int written = 0;
            foreach (string path in files)
            {
                string name = Path.GetFileName(path).TrimStart('_').ToLowerInvariant(), to = "art/critters/" + name;
                byte[] data = File.ReadAllBytes(path);
                if (FrmAnimation.Read(data) == null || data.Length > SpriteSheet.MaxFile) { left.Add(name + " is damaged or too large"); continue; }
                if (name.EndsWith(".frm", StringComparison.Ordinal) && fs.FileExists(to.Substring(0, to.Length - 1) + "0")) { left.Add(name + " has a file for each side in the game"); continue; }
                byte[] now = fs.ReadFile(to);
                if (now != null && now.SequenceEqual(data)) continue;
                GameList.Write(fs, to, data, true, false);
                written++;
            }
            return written;
        }

        /// <summary>Notes where new things came from, in the game's data folder.</summary>
        public static void Note(GameFileSystem fs, Action<ArtSources> add)
        {
            ArtSources all = ArtSources.Load(fs);
            add(all);
            GameList.Write(fs, ArtSources.File, all.Write(), false, false);
        }
    }
}
