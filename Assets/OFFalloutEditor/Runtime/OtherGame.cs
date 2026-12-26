using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// Another game made with the engine of Fallout 2, such as Sonora or Nevada: what it has that the open game does not. It only
    /// reads that game.
    /// </summary>
    public sealed class OtherGame : IDisposable
    {
        /// <summary>A critter with all the files of its moves, by what follows its name: "aa.frm".</summary>
        public sealed class Critter
        {
            public string Art = "", Title = "";
            public List<string> Files = new List<string>();
        }

        public sealed class Head
        {
            public string Name = "", Fidgets = "1,1,1";
            public List<string> Files = new List<string>();
        }

        public readonly GameFileSystem Fs;
        public readonly List<Critter> Critters = new List<Critter>();
        public readonly List<NewPicture> Pictures = new List<NewPicture>();
        public readonly List<Head> Heads = new List<Head>();
        /// <summary>What was left out, and why.</summary>
        public readonly List<string> Left = new List<string>();

        private readonly GameFileSystem mine;
        private readonly ArtSources known;
        private readonly string label;

        /// <summary>"label" names the game in the notes of what is there already.</summary>
        public OtherGame(GameFileSystem other, GameFileSystem mine, string label)
        {
            Fs = other;
            this.mine = mine;
            this.label = label;
            known = ArtSources.Load(mine);
        }

        public void Dispose() { Fs.Dispose(); }

        /// <summary>What the notes call a thing of this game. A thing with a note is not taken twice.</summary>
        public string IdOf(string kind, string name) { return label + ":" + kind + ":" + name; }

        private static string First(string line) { return line.Trim().Split(' ', '\t', ';', ',')[0].ToLowerInvariant(); }

        private bool Mine(string file)
        {
            byte[] here = mine.FileExists(file) ? mine.ReadFile(file) : null;
            return here != null && here.AsSpan().SequenceEqual(Fs.ReadFile(file));
        }

        /// <summary>Looks through the game in small steps. Each gives a line for the screen.</summary>
        public IEnumerator<string> Look()
        {
            yield return "Reading its lists";
            ProtoDatabase db = ProtoDatabase.Load(Fs);
            var art = new GameArt(Fs);
            foreach (string step in LookCritters(db)) yield return step;
            foreach (string step in LookObjects(db, art)) yield return step;
            foreach (string step in LookTiles(db)) yield return step;
            yield return "Looking at its talking heads";
            LookHeads();
        }

        private IEnumerable<string> LookCritters(ProtoDatabase db)
        {
            string[] arts = ProtoDatabase.SplitLines(Fs.ReadFile(CharacterImport.ArtList)).Select(First).ToArray();
            var titles = new Dictionary<int, string>();
            foreach (ProtoInfo p in db.Catalog.Where(p => PidUtil.TypeOf(p.Pid) == (int)ObjectType.Critter))
                if (!titles.ContainsKey(p.Fid & 0xFFF)) titles[p.Fid & 0xFFF] = p.Name;
            ILookup<string, string> files = Fs.NamesIn("art/critters").Where(f => f.Length > 6).ToLookup(f => f.Substring(0, f.Length - 6));
            var seen = new HashSet<string>();
            for (int i = 0; i < arts.Length; i++)
            {
                string name = arts[i], stand = "art/critters/" + name + "aa.frm";
                if (name.Length == 0 || !seen.Add(name) || !Fs.FileExists(stand)) continue;
                if (i % 10 == 0) yield return "Looking at critter " + (i + 1) + " of " + arts.Length;
                if (known.Has(IdOf("critter", name)) || Mine(stand)) continue;
                var c = new Critter { Art = name, Title = titles.TryGetValue(i, out string title) ? title : name };
                c.Files.AddRange(files[name].Select(f => f.Substring(name.Length)).Where(CharacterProject.IsMoveFile));
                Critters.Add(c);
            }
        }

        private IEnumerable<string> LookObjects(ProtoDatabase db, GameArt art)
        {
            var seen = new HashSet<string>();
            int at = 0;
            foreach (ProtoInfo p in db.Catalog)
            {
                int type = PidUtil.TypeOf(p.Pid);
                if (type != (int)ObjectType.Scenery && type != (int)ObjectType.Wall) continue;
                if (at++ % 50 == 0) yield return "Looking at scenery and walls: " + at;
                string file = art.ResolveObjectArt(p.Fid);
                if (string.IsNullOrEmpty(file) || !seen.Add(file.ToLowerInvariant()) || !Fs.FileExists(file) || Mine(file)) continue;
                string kind = type == (int)ObjectType.Wall ? Tileset.Wall : NewPicture.Scenery, name = Path.GetFileName(file).ToLowerInvariant();
                if (known.Has(IdOf(kind, name))) continue;
                byte[] proto = Fs.ReadFile("proto/" + ArtImport.FolderOf(kind) + "/" + p.FileName);
                if (proto != null) Take(new NewPicture { Source = name, Kind = kind, Frm = Fs.ReadFile(file), Proto = proto, Title = p.Name });
            }
        }

        private IEnumerable<string> LookTiles(ProtoDatabase db)
        {
            var seen = new HashSet<string>();
            for (int i = 2; i < Math.Min(db.TileNames.Length, MapConstants.ArtLimit); i++)
            {
                if (i % 50 == 0) yield return "Looking at floor tile " + i + " of " + db.TileNames.Length;
                string name = (db.TileNames[i] ?? "").Trim().ToLowerInvariant(), file = "art/tiles/" + name;
                if (name.Length == 0 || !seen.Add(name) || !Fs.FileExists(file) || Mine(file) || known.Has(IdOf(Tileset.Tile, name))) continue;
                Take(new NewPicture { Source = name, Kind = Tileset.Tile, Frm = Fs.ReadFile(file) });
            }
        }

        private void Take(NewPicture p)
        {
            string bad = FrmPicture.Problem(p.Frm, p.Kind == Tileset.Tile, out _, out _);
            if (bad == null) Pictures.Add(p); else Left.Add(p.Source + ": " + bad);
        }

        private void LookHeads()
        {
            string[] lines = ProtoDatabase.SplitLines(Fs.ReadFile(HeadImport.List));
            HashSet<string> files = Fs.NamesIn("art/heads");
            foreach (string line in lines)
            {
                string name = First(line), look = "art/heads/" + name + "nf1.frm";
                if (name.Length == 0 || !Fs.FileExists(look) || known.Has(IdOf("head", name)) || Mine(look)) continue;
                var h = new Head { Name = name };
                string[] parts = line.Split(',');
                if (parts.Length >= 4 && parts.Skip(1).Take(3).All(n => int.TryParse(First(n), out _))) h.Fidgets = string.Join(",",
                    parts.Skip(1).Take(3).Select(First));
                h.Files.AddRange(files.Where(f => IsHeadFile(f, name)).Select(f => f.Substring(name.Length)));
                Heads.Add(h);
            }
        }

        private static bool IsHeadFile(string file, string head)
        {
            return file.StartsWith(head, StringComparison.Ordinal) && System.Text.RegularExpressions.Regex.IsMatch(file.Substring(head.Length), @"^(g[vnp]|n[gbp]|b[nvp]|[gnb]f\d)\.frm$");
        }

        /// <summary>
        /// The lists of the game end at 4096 lines. When not everything fits, what stands on the maps of the other game most often
        /// goes first.
        /// </summary>
        public void Fit()
        {
            Dictionary<string, int> uses = null;
            foreach (string kind in new[] { NewPicture.Scenery, Tileset.Wall, Tileset.Tile })
            {
                int room = ArtImport.Room(mine, kind), many = Pictures.Count(p => p.Kind == kind);
                if (many <= room) continue;
                uses = uses ?? CountUses();
                int Used(NewPicture p) { return uses.TryGetValue(p.Kind + p.Source, out int n) ? n : 0; }
                var over = new HashSet<NewPicture>(Pictures.Where(p => p.Kind == kind).OrderByDescending(Used).Skip(room));
                Pictures.RemoveAll(over.Contains);
                Left.Add(over.Count + " of its " + many + " new pictures of the kind " + kind + ": the game has room for " + room + ". The ones used most were taken.");
            }
            int free = Math.Max(0, MapConstants.ArtLimit - ProtoDatabase.SplitLines(mine.ReadFile(CharacterImport.ArtList)).Length);
            if (Critters.Count <= free) return;
            Left.Add((Critters.Count - free) + " critters: the game has room for " + free + ".");
            Critters.RemoveRange(free, Critters.Count - free);
        }

        private Dictionary<string, int> CountUses()
        {
            var uses = new Dictionary<string, int>();
            ProtoDatabase db = ProtoDatabase.Load(Fs);
            var art = new GameArt(Fs);
            void Add(string kind, string file) { if (file != null) { string k = kind + Path.GetFileName(file).ToLowerInvariant();
                uses[k] = uses.TryGetValue(k, out int n) ? n + 1 : 1; } }
            foreach (string name in Fs.ListMapNames())
            {
                FalloutMap map;
                try { map = FalloutMapIO.ReadBytes(Fs.ReadMapForEdit(name), db.SubtypeOf); } catch (Exception) { continue; }
                foreach (MapObject o in map.AllTopLevelObjects().Where(o => o.ObjectType == ObjectType.Scenery || o.ObjectType == ObjectType.Wall))
                    Add(o.ObjectType == ObjectType.Wall ? Tileset.Wall : NewPicture.Scenery, art.ResolveObjectArt(o.Fid));
                foreach (uint t in map.Tiles.Where(t => t != null).SelectMany(t => t))
                {
                    if ((t & 0xFFF) > 1) Add(Tileset.Tile, art.ResolveTileArt((int)(t & 0xFFF)));
                    if ((t >> 16 & 0xFFF) > 1) Add(Tileset.Tile, art.ResolveTileArt((int)(t >> 16 & 0xFFF)));
                }
            }
            return uses;
        }
    }
}
