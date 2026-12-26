using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>One picture to add to the game: its new name, what it is, and the sprite it works like.</summary>
    public sealed class NewPicture
    {
        public string Name = "", Kind = Tileset.Wall, Like = "", Source = "";
        public byte[] Frm;
        /// <summary>The object it works like, when it is not named by its sprite.</summary>
        public ProtoInfo LikeIt;
        /// <summary>A prototype of another game, and the name it had there. They count instead of an object it works like.</summary>
        public byte[] Proto;
        public string Title = "";
        public const string Door = "door", Scenery = "scenery";
    }

    /// <summary>
    /// Adds pictures to the game as new walls, doors and tiles. New lines only go at the end of the lists, so every number maps
    /// already use stays the same. The art and prototypes are written first and the lists last: a write that stops half way
    /// leaves the game as it was.
    /// </summary>
    public static class ArtImport
    {
        private static string ArtFolder(string kind) { return kind == Tileset.Tile ? "tiles" : kind == Tileset.Wall ? "walls" : "scenery"; }
        internal static string FolderOf(string kind) { return ArtFolder(kind); }
        private static int TypeOf(string kind) { return kind == Tileset.Wall ? (int)ObjectType.Wall : (int)ObjectType.Scenery; }

        /// <summary>A name the game accepts: up to 8 plain letters and digits.</summary>
        public static string CleanName(string name)
        {
            string s = new string((name ?? "").ToLowerInvariant().Where(c => (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_').ToArray());
            return s.Length > 8 ? s.Substring(0, 8) : s;
        }

        /// <summary>How many more pictures of a kind the art list can take: map files keep 12 bits for the number.</summary>
        public static int Room(GameFileSystem fs, string kind)
        {
            string f = ArtFolder(kind);
            return Math.Max(0, MapConstants.ArtLimit - ProtoDatabase.SplitLines(fs.ReadFile("art/" + f + "/" + f + ".lst")).Length);
        }

        /// <summary>Everything that would go wrong, before anything is written.</summary>
        public static List<string> Problems(GameFileSystem fs, ArtNames names, IList<NewPicture> pictures)
        {
            var list = new List<string>();
            Dictionary<string, int> same = pictures.GroupBy(p => "art/" + ArtFolder(p.Kind) + "/" + p.Name).ToDictionary(g => g.Key, g => g.Count());
            foreach (NewPicture p in pictures)
            {
                string folder = "art/" + ArtFolder(p.Kind) + "/", label = p.Name.Length > 0 ? p.Name : p.Source;
                if (p.Name.Length == 0 || CleanName(p.Name) != p.Name) list.Add(label + ": the name must be 1 to 8 small letters or digits.");
                else if (fs.FileExists(folder + p.Name + ".frm")) list.Add(p.Name + ": the game already has a picture with this name.");
                else if (same[folder + p.Name] > 1) list.Add(p.Name + ": two of the new pictures have this name.");
                string bad = FrmPicture.Problem(p.Frm, p.Kind == Tileset.Tile, out _, out _);
                if (bad != null) list.Add(label + ": " + bad);
                if (p.Kind != Tileset.Tile && p.Proto == null && LikeProto(names, p) == null)
                    list.Add(label + ": choose the " + (p.Kind == NewPicture.Door ? "door" : p.Kind == NewPicture.Scenery ? "scenery" : "wall") + " it works like.");
            }
            foreach (var g in pictures.GroupBy(p => ArtFolder(p.Kind)))
            {
                string kind = g.First().Kind;
                int room = Room(fs, kind);
                if (g.Count() > room) list.Add("The game has room for " + room + " more " + g.Key + " and you are adding " + g.Count() + ". Map files cannot use more than " + MapConstants.ArtLimit + ".");
            }
            return list.Distinct().ToList();
        }

        /// <summary>The numbers the pictures will get, in their order: objects and tiles are counted by the lines of their lists.</summary>
        public static List<(string kind, int number)> NumbersOf(GameFileSystem fs, IList<NewPicture> pictures)
        {
            var next = new Dictionary<string, int>();
            var numbers = new List<(string, int)>();
            foreach (NewPicture p in pictures)
            {
                string f = ArtFolder(p.Kind), list = (p.Kind == Tileset.Tile ? "art/" : "proto/") + f + "/" + f + ".lst";
                if (!next.TryGetValue(list, out int n)) n = ProtoDatabase.SplitLines(fs.ReadFile(list)).Length;
                next[list] = n + 1;
                numbers.Add(p.Kind == Tileset.Tile ? (ArtSources.Tile, n) : (ArtSources.Object, TypeOf(p.Kind) << 24 | n + 1));
            }
            return numbers;
        }

        private static ProtoInfo LikeProto(ArtNames names, NewPicture p)
        {
            if (p.LikeIt != null) return PidUtil.TypeOf(p.LikeIt.Pid) == TypeOf(p.Kind) ? p.LikeIt : null;
            return names.Building.TryGetValue(p.Like ?? "", out ProtoInfo like) && PidUtil.TypeOf(like.Pid) == TypeOf(p.Kind) ? like : null;
        }

        /// <summary>Writes the pictures into the data folder of the game. Returns the files written, lists included.</summary>
        public static List<string> Write(GameFileSystem fs, ArtNames names, IList<NewPicture> pictures)
        {
            var written = new List<string>();
            foreach (int _ in Steps(fs, names, pictures, written)) { }
            return written;
        }

        /// <summary>The name when the game has all its letters, or else the other one.</summary>
        internal static string Writable(string name, string or) { return string.IsNullOrWhiteSpace(name) || GameText.Missing(name).Length > 0 ? or : name; }

        /// <summary>The same in steps, one for each picture, so that the screen can show how far it is. "written" may be null.</summary>
        internal static IEnumerable<int> Steps(GameFileSystem fs, ArtNames names, IList<NewPicture> pictures, List<string> written)
        {
            written = written ?? new List<string>();
            List<string> problems = Problems(fs, names, pictures);
            if (problems.Count > 0) throw new InvalidOperationException(string.Join("\n", problems));
            var lists = new Dictionary<string, List<string>>();
            List<string> Lines(string list)
            {
                if (lists.TryGetValue(list, out List<string> l)) return l;
                byte[] now = fs.ReadFile(list);
                if (now == null) throw new FileNotFoundException("The game has no " + list + ".");
                return lists[list] = ProtoDatabase.SplitLines(now).ToList();
            }
            // Every name counts once, and names of prototypes that no list has count too.
            var usedProtos = new Dictionary<string, HashSet<string>>();
            var texts = new Dictionary<string, Dictionary<int, string>>();
            var usedTexts = new Dictionary<string, HashSet<int>>();
            var files = new Dictionary<string, byte[]>();
            foreach (NewPicture p in pictures)
            {
                string f = ArtFolder(p.Kind);
                List<string> art = Lines("art/" + f + "/" + f + ".lst");
                files["art/" + f + "/" + p.Name + ".frm"] = p.Frm;
                art.Add(p.Name + ".frm");
                if (p.Kind == Tileset.Tile) continue;
                // The prototype is a copy of the sprite it works like: what it blocks, its material and which side turns see-through.
                List<string> protos = Lines("proto/" + f + "/" + f + ".lst");
                byte[] pro = (byte[])(p.Proto ?? fs.ReadFile("proto/" + f + "/" + LikeProto(names, p).FileName)).Clone();
                int line = protos.Count + 1, type = TypeOf(p.Kind) << 24;
                string file = FreeProto(fs, f, protos, line, usedProtos);
                FrmPicture.Be(pro, 0, type | line, 4);
                FrmPicture.Be(pro, 8, type | (art.Count - 1), 4);
                if (p.Proto != null) NameOfOther(fs, p, f, pro, line, texts, usedTexts);
                files["proto/" + f + "/" + file] = pro;
                protos.Add(file);
            }
            fs.NeedVisible(files.Keys.Concat(lists.Keys).Concat(texts.Keys).ToArray());
            int done = 0;
            foreach (var file in files) { GameList.Write(fs, file.Key, file.Value, false, false); written.Add(file.Key);
                if (file.Key.StartsWith("art/")) yield return ++done; }
            foreach (var t in texts) { GameList.SetTexts(fs, t.Key, t.Value); written.Add(t.Key); }
            // Art lists before prototype lists: art nobody uses does no harm, a prototype without art does.
            foreach (var list in lists.OrderBy(l => l.Key, StringComparer.Ordinal))
            {
                GameList.Append(fs, list.Key, list.Value.Skip(ProtoDatabase.SplitLines(fs.ReadFile(list.Key)).Length).ToList());
                written.Add(list.Key);
            }
        }

        private static string FreeProto(GameFileSystem fs, string folder, List<string> lines, int line, Dictionary<string, HashSet<string>> cache)
        {
            if (!cache.TryGetValue(folder, out HashSet<string> used))
            {
                cache[folder] = used = fs.NamesIn("proto/" + folder);
                used.UnionWith(lines.Select(CommunityInstall.First));
            }
            while (!used.Add(line.ToString("00000000") + ".pro")) line++;
            return line.ToString("00000000") + ".pro";
        }

        /// <summary>Makes a prototype of another game fit: its script, name and the place its stairs lead to have other numbers there.</summary>
        private static void NameOfOther(GameFileSystem fs, NewPicture p, string folder, byte[] pro, int line, Dictionary<string, Dictionary<int,
            string>> texts, Dictionary<string, HashSet<int>> used)
        {
            if (pro.Length >= 0x20) FrmPicture.Be(pro, 0x1C, -1, 4);
            int kind = p.Kind == Scenery && pro.Length >= 0x2D ? pro[0x23] : -1;
            if (kind == 1 || kind == 3 || kind == 4) FrmPicture.Be(pro, 0x29, 0, 4);
            if (kind == 1 && pro.Length >= 0x31) FrmPicture.Be(pro, 0x2D, 0, 4);
            string file = "text/english/game/" + (folder == "walls" ? "pro_wall.msg" : "pro_scen.msg");
            byte[] now = fs.ReadFile(file);
            if (now == null) return;
            if (!used.TryGetValue(file, out HashSet<int> ids)) { used[file] = ids = new HashSet<int>(MsgFile.Read(now).Keys);
                texts[file] = new Dictionary<int, string>(); }
            int id = line * 100;
            while (ids.Contains(id) || ids.Contains(id + 1)) id += 100;
            ids.Add(id);
            texts[file][id] = CharacterImport.Plain(Writable(p.Title, p.Name));
            FrmPicture.Be(pro, 4, id, 4);
        }

        private const string Scenery = NewPicture.Scenery;
    }
}
