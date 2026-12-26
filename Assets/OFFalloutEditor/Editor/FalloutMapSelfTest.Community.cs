using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>Self tests for Community art, the sources, favorites and heads. They work on a small game of their own, without the internet.</summary>
    public static partial class FalloutMapSelfTest
    {
        /// <summary>A game with one critter, one stone, one wall and one tile.</summary>
        private static string CommunityGame()
        {
            string root = Path.Combine(Path.GetTempPath(), "of_community_" + Guid.NewGuid().ToString("N")), data = Path.Combine(root, "data");
            void Put(string file, byte[] bytes)
            {
                string path = Path.Combine(data, file);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllBytes(path, bytes);
            }
            void Text(string file, string text) { Put(file, Encoding.ASCII.GetBytes(text)); }
            byte[] Pro(int pid, int fid, int size)
            {
                var pro = new byte[size];
                FrmPicture.Be(pro, 0, pid, 4); FrmPicture.Be(pro, 4, 100, 4); FrmPicture.Be(pro, 8, fid, 4);
                return pro;
            }
            Put("color.pal", new byte[768]);
            foreach (string code in CritterCodes.AliasCodes.Concat(new[] { "aa", "ab" })) Put("art/critters/hmjmps" + code + ".frm", SmallFrm(3));
            Text("art/critters/critters.lst", "hmjmps,0,1\r\n");
            Text("proto/critters/critters.lst", "00000001.pro\r\n");
            Put("proto/critters/00000001.pro", Pro(0x01000001, 0x01000000, 416));
            Text("text/english/game/pro_crit.msg", "{100}{}{Man}\r\n{101}{}{A man.}\r\n");
            foreach (var kind in new[] { ("scenery", 2, 0x31), ("walls", 3, 0x24) })
            {
                Put("art/" + kind.Item1 + "/thing1.frm", SmallFrm(4));
                Text("art/" + kind.Item1 + "/" + kind.Item1 + ".lst", "thing1.frm\r\n");
                Text("proto/" + kind.Item1 + "/" + kind.Item1 + ".lst", "00000001.pro\r\n");
                byte[] pro = Pro(kind.Item2 << 24 | 1, kind.Item2 << 24, kind.Item3);
                if (kind.Item2 == 2) FrmPicture.Be(pro, 0x20, 5, 4);
                Put("proto/" + kind.Item1 + "/00000001.pro", pro);
            }
            Text("text/english/game/pro_scen.msg", "{100}{}{Thing}\r\n");
            Text("text/english/game/pro_wall.msg", "{100}{}{Thing}\r\n");
            Text("art/tiles/tiles.lst", "reserved.frm\r\nreserved.frm\r\n");
            Text("art/heads/heads.lst", "elder,1,1,1\r\n");
            return root;
        }

        private static byte[] SmallFrm(byte colour, int width = 10, int height = 12)
        {
            return FrmPicture.Pack(Enumerable.Repeat(colour, width * height).ToArray(), width, height, 0, 0, 0, 0);
        }

        private static void TestCommunity()
        {
            TestCommunityList();
            TestArtSources();
            string root = CommunityGame(), from = Path.Combine(root, "pack");
            try
            {
                Directory.CreateDirectory(from);
                using (GameFileSystem fs = GameFileSystem.Open(root))
                {
                    TestCommunityCritters(fs, ProtoDatabase.Load(fs), from);
                    TestCommunityHeads(fs);
                    TestCommunityFolder(fs, ProtoDatabase.Load(fs), Path.Combine(from, "folder"));
                }
            }
            finally { DeleteGameFolder(root); }
        }

        private static void TestCommunityList()
        {
            string text = File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath, "OFFalloutEditor", "Runtime", "Resources", CommunityArt.Resource + ".txt"));
            List<CommunitySet> sets = CommunityArt.Read(text);
            var bad = sets.Where(s => s.Files.Count == 0 || s.Files.Distinct().Count() != s.Files.Count || s.Title.Length == 0
                || s.Title.Length > ProtoWriter.LongestName || s.Author.Length == 0
                || s.Art.Length != 6 || !s.Url("x").StartsWith("https://raw.githubusercontent.com/", StringComparison.Ordinal)
                || s.Files.Any(f => !System.Text.RegularExpressions.Regex.IsMatch(f, @"^_?[A-Za-z0-9]{8}\.(frm|fr[0-5])$", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                || s.OnlyMoves == s.Picture.ToLowerInvariant().EndsWith("aa.frm")).Select(s => s.Id).ToList();
            Check(sets.Count >= 90 && sets.Select(s => s.Id).Distinct().Count() == sets.Count && bad.Count == 0
                && sets.Any(s => s.Source == ArtSource.Hero) && sets.Any(s => s.Source == ArtSource.Rotators),
                "Community art: the list names " + sets.Count + " critters with their files and makers " + string.Join(", ", bad));
            CommunitySet one = CommunityArt.Read("R|hero|a/b|c0\nS|id|T|A|dir|_hmjmps|.frm|set|5|aa ba* =HMJMPSab.frm")[0];
            Check(one.Files.Count == 8 && one.Files[1] == "_hmjmpsba.fr0" && one.Files[7] == "HMJMPSab.frm" && one.Url(one.Picture) == "https://raw.githubusercontent.com/a/b/c0/dir/_hmjmpsaa.frm" && one.Art == "hmjmps",
                "Community art: a line of the list gives the address of every file");
        }

        private static void TestArtSources()
        {
            var s = new ArtSources();
            s.Note(ArtSource.Hero, ArtSources.Object, 0x01000005, "a|b");
            s.Note(ArtSource.Archive, ArtSources.Tile, 5, "t");
            ArtSources back = ArtSources.Read(s.Write());
            Check(back.OfObject(0x01000005) == ArtSource.Hero && back.OfTile(5) == ArtSource.Archive && back.OfObject(5) == ArtSource.Game
                && back.OfHead(5) == ArtSource.Game && back.Has("a/b")
                && ArtSources.Read(Encoding.ASCII.GetBytes("nonsense\n9|x|y|z\n|||")).OfObject(1) == ArtSource.Game && ArtSources.Shows(ArtSources.All, ArtSource.Archive)
                    && !ArtSources.Shows(1, ArtSource.Hero),
                "Sources: where art came from is kept, and unknown lines do no harm");
            var stars = new RecentList("", RecentList.MostFavorites);
            bool on = stars.Toggle(7) && stars.Toggle(8), off = !stars.Toggle(7);
            Check(on && off && stars.Text == "8", "Favorites: a second click takes one out again");
        }

        private static void TestCommunityCritters(GameFileSystem fs, ProtoDatabase db, string from)
        {
            foreach (string move in new[] { "aa.frm", "AB.FRM", "ba.fr0", "ba.fr1", "ba.fr2", "ba.fr3", "ba.fr4", "ba.fr5" }) File.WriteAllBytes(Path.Combine(from, "_hfjmps" + move), SmallFrm(9));
            int one = CommunityInstall.AddCritter(fs, db, Path.Combine(from, "_hfjmpsaa.frm"), "Punk girl", "Made by a test.");
            int two = CommunityInstall.AddCritter(fs, db, Path.Combine(from, "_hfjmpsaa.frm"), "Punk girl 2", "");
            CommunityInstall.Note(fs, all => all.Note(ArtSource.Hero, ArtSources.Object, one, "h1"));
            ProtoDatabase now = ProtoDatabase.Load(fs);
            string list = Encoding.ASCII.GetString(fs.ReadFile(CharacterImport.ArtList));
            bool both = one == 0x01000002 && two == 0x01000003 && now.TryGet(one, out ProtoInfo p) && p.Name == "Punk girl" && now.TryGet(two, out ProtoInfo q)
                && q.Fid != p.Fid && now.ByPid[0x01000001].Name == "Man";
            Check(both && list.StartsWith("hmjmps,0,1\r\nnfc001,0,", StringComparison.Ordinal) && list.Contains("\r\nnfc002,0,") && fs.FileExists("art/critters/nfc001ba.fr3")
                && ArtSources.Load(fs).OfObject(one) == ArtSource.Hero,
                "Community art: two critters come in with numbers and names of their own, and the game's critter keeps its line");

            var left = new List<string>();
            string better = Path.Combine(from, "HMJMPSAB.FRM"), side = Path.Combine(from, "hmjmpsra.frm");
            File.WriteAllBytes(better, SmallFrm(20));
            File.WriteAllBytes(side, SmallFrm(21));
            GameList.Write(fs, "art/critters/hmjmpsra.fr0", SmallFrm(5), false, false);
            int written = CommunityInstall.AddMoves(fs, "hmjmps", new[] { better, side }, left), again = CommunityInstall.AddMoves(fs, "hmjmps", new[] { better }, left);
            bool refused = false;
            try { CommunityInstall.AddMoves(fs, "nobody", new[] { better }, left); } catch (InvalidOperationException) { refused = true; }
            Check(written == 1 && again == 0 && left.Count == 1 && refused && fs.ReadFile("art/critters/hmjmpsab.frm").SequenceEqual(SmallFrm(20))
                && File.Exists(GameList.PathOf(fs, "art/critters/hmjmpsab.frm") + ".bak"),
                "Community art: better moves for a critter of the game keep a copy of the old ones, and never go where the game would not see them");
        }

        private static void TestCommunityHeads(GameFileSystem fs)
        {
            var palette = Enumerable.Range(0, 256).Select(i => 0xFF000000u | (uint)(i * 0x010101)).ToArray();
            byte[] wide = HeadImport.FromPicture(Enumerable.Repeat(0xFF808080u, 776 * 300).ToArray(), 776, 300, palette);
            FrmPicture.Problem(wide, false, out int w, out int h);
            List<int> lines = HeadImport.Write(fs, new[] { ("My elder 1.png", wide), ("elder.frm", SmallFrm(9)) });
            TalkingHeads heads = TalkingHeads.Load(fs);
            Check(w == 388 && h == 150 && lines.SequenceEqual(new[] { 1, 2 }) && heads.Head(1) != null && heads.Head(1).Name == "myeld"
                && heads.Head(2) != null && heads.Head(2).Name == "elde2"
                && HeadImport.Endings.All(e => fs.FileExists("art/heads/myeld" + e + ".frm")), "Community art: a picture becomes a head with all its files and a free name, and fits the window");
        }

        private static void TestCommunityFolder(GameFileSystem fs, ProtoDatabase db, string folder)
        {
            Directory.CreateDirectory(Path.Combine(folder, "walls"));
            void Put(string name, byte[] data) { File.WriteAllBytes(Path.Combine(folder, name), data); }
            Put("zzrobbaa.frm", SmallFrm(1)); Put("zzrobbab.frm", SmallFrm(2)); Put("thing1.frm", SmallFrm(8)); Put("same.frm", SmallFrm(8)); Put("bad.frm", new byte[9]);
            Put("grass.frm", SmallFrm(7, 80, 36)); Put(Path.Combine("walls", "brick.frm"), SmallFrm(6)); Put("lonelyba.fr1", SmallFrm(6));
            FolderArt found = FolderArt.Look(folder);
            found.Prepare(fs, db.ByPid[0x02000001], db.ByPid[0x03000001]);
            string kinds = string.Join(",", found.Pictures.OrderBy(p => p.Name).Select(p => p.Name + ":" + p.Kind));
            var numbers = ArtImport.NumbersOf(fs, found.Pictures);
            ArtImport.Write(fs, null, found.Pictures);
            ProtoDatabase now = ProtoDatabase.Load(fs);
            bool all = true;
            for (int i = 0; i < numbers.Count; i++)
                all &= numbers[i].kind == ArtSources.Tile ? now.TileNames[numbers[i].number].StartsWith(found.Pictures[i].Name,
                    StringComparison.Ordinal) : now.TryGet(numbers[i].number, out _);
            Check(found.Critters.Count == 1 && found.Left.Count == 2 && kinds == "brick:wall,grass:tile,same:scenery,thing12:scenery" && all,
                "Community art: a folder gives critters, scenery, walls and tiles, with free names and the right numbers (" + kinds + ")");
        }
    }
}
