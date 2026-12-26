using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>Self tests for taking art from another game, and for a mod that brings everything its maps use. Two small games of their own.</summary>
    public static partial class FalloutMapSelfTest
    {
        /// <summary>The small game with more in it: a critter, a door, a wall, a tile and a head.</summary>
        private static string SecondGame()
        {
            string root = CommunityGame(), data = Path.Combine(root, "data");
            void Put(string file, byte[] bytes)
            {
                string path = Path.Combine(data, file);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllBytes(path, bytes);
            }
            void Text(string file, string text) { Put(file, Encoding.ASCII.GetBytes(text)); }
            byte[] Pro(string kind, int pid, int fid)
            {
                byte[] pro = File.ReadAllBytes(Path.Combine(data, "proto", kind, "00000001.pro"));
                FrmPicture.Be(pro, 0, pid, 4); FrmPicture.Be(pro, 4, 200, 4); FrmPicture.Be(pro, 8, fid, 4); FrmPicture.Be(pro, 0x1C, 0x02000005, 4);
                return pro;
            }
            foreach (string move in new[] { "aa", "ab", "ba" }) Put("art/critters/nmsono" + move + ".frm", SmallFrm(7));
            Text("art/critters/critters.lst", "hmjmps,0,1\r\nnmsono,0,0\r\n");
            Text("proto/critters/critters.lst", "00000001.pro\r\n00000002.pro\r\n");
            Put("proto/critters/00000002.pro", Pro("critters", 0x01000002, 0x01000001));
            Text("text/english/game/pro_crit.msg", "{100}{}{Man}\r\n{101}{}{A man.}\r\n{200}{}{Bandito}\r\n");
            foreach (var kind in new[] { ("scenery", 2, "scen"), ("walls", 3, "wall") })
            {
                // One picture has a name that the first game uses for another picture.
                Put("art/" + kind.Item1 + "/cactus.frm", SmallFrm(8)); Put("art/" + kind.Item1 + "/thing1.frm", SmallFrm(9));
                Text("art/" + kind.Item1 + "/" + kind.Item1 + ".lst", "thing1.frm\r\ncactus.frm\r\n");
                Text("proto/" + kind.Item1 + "/" + kind.Item1 + ".lst", "00000001.pro\r\n00000002.pro\r\n");
                Put("proto/" + kind.Item1 + "/00000002.pro", Pro(kind.Item1, kind.Item2 << 24 | 2, kind.Item2 << 24 | 1));
                Text("text/english/game/pro_" + kind.Item3 + ".msg", "{100}{}{Thing}\r\n{200}{}{Cactus}\r\n");
            }
            Text("art/tiles/tiles.lst", "reserved.frm\r\nreserved.frm\r\nmesa.frm\r\n");
            Put("art/tiles/mesa.frm", SmallFrm(5, 80, 36));
            Text("art/heads/heads.lst", "elder,1,1,1\r\nsheri,2,1,1\r\n");
            foreach (string end in HeadImport.Endings.Concat(new[] { "gf2" })) Put("art/heads/sheri" + end + ".frm", SmallFrm(6));
            return root;
        }

        private static (OtherGame game, OtherGameInstall put) TakeOther(string from, GameFileSystem fs)
        {
            var other = new OtherGame(GameFileSystem.Open(from), fs, "Sonora");
            IEnumerator<string> look = other.Look();
            while (look.MoveNext()) { }
            other.Fit();
            var put = new OtherGameInstall(other, fs, ProtoDatabase.Load(fs), ArtSource.Sonora);
            IEnumerator<string> run = put.Run();
            while (run.MoveNext()) { }
            return (other, put);
        }

        private static void TestOtherGame()
        {
            string first = CommunityGame(), second = SecondGame(), clean = CommunityGame();
            try
            {
                using (GameFileSystem fs = GameFileSystem.Open(first))
                {
                    var (game, put) = TakeOther(second, fs);
                    game.Dispose();
                    ProtoDatabase db = ProtoDatabase.Load(fs);
                    ProtoInfo Named(string name, int type) { return db.Catalog.FirstOrDefault(p => p.Name == name && PidUtil.TypeOf(p.Pid) == type); }
                    ProtoInfo man = Named("Bandito", 1), cactus = Named("Cactus", 2), wall = Named("Cactus", 3);
                    bool counted = put.Critters == 1 && put.Pictures == 5 && put.Heads == 1 && game.Left.Count == 0;
                    bool there = man != null && cactus != null && wall != null && cactus.Sid == -1 && db.ByPid[0x02000001].Name == "Thing" && db.TileNames[2] == "mesa.frm"
                        && fs.FileExists("art/critters/nmsonoro.frm") && TalkingHeads.Load(fs).Heads.Any(h => h.Name == "sheri") && fs.ReadFile("art/scenery/thing1.frm").SequenceEqual(SmallFrm(4));
                    Check(counted && there && ArtSources.Load(fs).OfObject(man.Pid) == ArtSource.Sonora && ArtSources.Load(fs).OfTile(2) == ArtSource.Sonora,
                        "Other game: its new critter, scenery, walls, tile and head come in with their names, and nothing of the open game changes (" + counted + there + ")");
                    var (again, more) = TakeOther(second, fs);
                    again.Dispose();
                    Check(more.Critters + more.Pictures + more.Heads == 0, "Other game: a second look takes nothing twice");
                    TestWholeMod(fs, db, man, cactus, clean);
                }
                TestOtherFinder(second);
            }
            finally { DeleteGameFolder(first); DeleteGameFolder(second); DeleteGameFolder(clean); }
        }

        /// <summary>A map with a critter and a cactus of the other game goes into a mod, and works in a game that has neither.</summary>
        private static void TestWholeMod(GameFileSystem fs, ProtoDatabase db, ProtoInfo man, ProtoInfo cactus, string clean)
        {
            FalloutMap map = FalloutMap.CreateNew("MESA.MAP", FalloutGame.Fallout2);
            foreach (ProtoInfo p in new[] { man, cactus }) map.Objects[0].Add(MapObjectFactory.CreateFromProto(map, p, BuildingGeometry.Tile(100
                + p.Pid % 7, 100), 0, 0, false));
            PutModFile(fs.GameRoot, "data/maps/mesa.map", FalloutMapIO.WriteBytes(map, db.SubtypeOf));
            ModScan scan = ScanMod(fs);
            scan.TickAllUsed();
            var on = new HashSet<string>(scan.Files.Where(f => f.On).Select(f => f.Rel));
            string manArt = "art/critters/nmsono", list = string.Join(" ", on.OrderBy(r => r, StringComparer.Ordinal));
            bool brings = on.Contains(manArt + "aa.frm") && on.Contains(manArt + "ba.frm") && on.Contains("proto/critters/critters.lst") && on.Contains("text/english/game/pro_crit.msg") && on.Contains("art/scenery/cactus.frm");
            bool leaves = !on.Contains("art/walls/cactus.frm") && !on.Contains("art/tiles/mesa.frm") && !on.Any(r => r.StartsWith("art/heads/sheri", StringComparison.Ordinal)) && !on.Contains(ArtSources.File);
            foreach (ModFile f in scan.Files.Where(f => f.On)) PutModFile(clean, "data/" + f.Rel, f.Read(fs));
            using (GameFileSystem player = GameFileSystem.Open(clean))
            {
                ProtoDatabase theirs = ProtoDatabase.Load(player);
                var lost = new List<string>();
                FalloutMap back = FalloutMapIO.ReadBytes(player.ReadFile("maps/mesa.map"), theirs.SubtypeOf);
                HashSet<string> needs = new ModRefs(player, theirs, new GameArt(player)).Of(back, lost);
                lost.AddRange(needs.Where(n => !player.FileExists(n)));
                string readme = ModReadme.Text(new ModPackage(fs, scan.Files) { Name = "mesa" });
                Check(brings && leaves && lost.Count == 0 && theirs.TryGet(man.Pid, out ProtoInfo same) && same.Name == "Bandito" && readme.Contains("Sonora"),
                    "Whole mod: it brings all that its map uses and nothing else, and the map works in a clean game (" + brings + leaves + string.Join(", ", lost) + ") " + (brings && leaves ? "" : list));
            }
        }

        private static void TestOtherFinder(string game)
        {
            string at = Path.Combine(Path.GetTempPath(), "of_finder_" + Guid.NewGuid().ToString("N")), home = Path.Combine(at, "Fallout Sonora", "inner");
            try
            {
                Directory.CreateDirectory(home);
                File.WriteAllBytes(Path.Combine(home, "master.dat"), new byte[4]);
                string found = OtherGameFinder.Find(ArtSource.Sonora, Path.Combine(at, "Fallout 2")), zip = Path.Combine(at, "game.zip"), to = Path.Combine(at, "out");
                using (ZipArchive z = ZipFile.Open(zip, ZipArchiveMode.Create))
                    foreach (string name in new[] { "Game/master.dat", "Game/play.exe", "Game/data/art/x.frm", "Game/data/sound/music/a.acm", "../bad.dat" })
                        using (Stream s = z.CreateEntry(name).Open()) s.WriteByte(1);
                Directory.CreateDirectory(to);
                OtherGameFinder.Unpack(zip, to);
                string[] files = Directory.GetFiles(to, "*", SearchOption.AllDirectories).Select(Path.GetFileName).OrderBy(f => f).ToArray();
                Check(GameFileSystem.SameFolder(found, home) && files.SequenceEqual(new[] { "master.dat", "x.frm" }) && !File.Exists(Path.Combine(at, "bad.dat")),
                    "Other game: it is found by its folder, and a download gives only data, never a program or a file elsewhere (" + string.Join(" ", files) + ")");
            }
            finally { if (Directory.Exists(at)) Directory.Delete(at, true); }
        }
    }
}
