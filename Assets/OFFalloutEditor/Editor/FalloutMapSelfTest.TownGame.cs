using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>A small game of made-up walls, doors, street tiles and one ruin, so that a town can be built and looked at without the real game.</summary>
    public static partial class FalloutMapSelfTest
    {
        /// <summary>The walls of the test game: back, front, left and right, the corners, a window, and a doorway.</summary>
        private static readonly string[] TownWalls = { "backa", "backb", "fronta", "frontb", "lefta", "righta", "cornbl", "cornbr", "cornfl", "cornfr", "winfr", "winrt", "dframe" };
        private const string TownDoor = "tdoor";

        private static string TownGame(string dir)
        {
            void Put(string file, byte[] data)
            {
                string p = Path.Combine(dir, "data", file.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(p));
                File.WriteAllBytes(p, data);
            }
            byte[] Lines(IEnumerable<string> names, string ending) { return Encoding.ASCII.GetBytes(string.Concat(names.Select(n => n + ending + "\r\n"))); }
            TinyGame(dir);
            // Colours 1 to 63 are greys, then 63 browns.
            var pal = new byte[768];
            for (int i = 0; i < 64; i++) for (int k = 0; k < 3; k++) { pal[i * 3 + k] = (byte)i; pal[(i + 64) * 3 + k] = (byte)(i * (10 - 3 * k) / 10); }
            Put("color.pal", pal);
            Put("art/walls/walls.lst", Lines(TownWalls, ".frm"));
            Put("proto/walls/walls.lst", Lines(TownWalls.Select((n, i) => (i + 1).ToString("00000000")), ".pro"));
            for (int i = 0; i < TownWalls.Length; i++)
            {
                Put("art/walls/" + TownWalls[i] + ".frm", WallPicture(i));
                Put("proto/walls/" + (i + 1).ToString("00000000") + ".pro", TownProto(ObjectType.Wall, i, 0x24));
            }
            Put("art/scenery/scenery.lst", Lines(new[] { TownDoor }, ".frm"));
            Put("art/scenery/" + TownDoor + ".frm", FrmPicture.Pack(Enumerable.Repeat((byte)110, 26 * 60).ToArray(), 26, 60, 0, 0, 0, 0));
            Put("proto/scenery/scenery.lst", Lines(new[] { "00000001" }, ".pro"));
            Put("proto/scenery/00000001.pro", TownProto(ObjectType.Scenery, 0, 0x31));
            // The tile names of the game, each with the four corners it shows.
            string table = (string)typeof(RoadTiles).GetField("Table", BindingFlags.NonPublic | BindingFlags.Static).GetRawConstantValue();
            var tiles = new List<(string name, string corners)> { ("reserved", "GGGG"), ("grid000", "GGGG"), ("roof", "OOOO"), ("wood", "WWWW") };
            tiles.AddRange(table.Split(';').Select(r => r.Split(' ')).SelectMany(r => r.Skip(1).Select(t => (t.Split('*')[0], r[0]))));
            Put("art/tiles/tiles.lst", Lines(tiles.Select(t => t.name), ".frm"));
            foreach (var t in tiles) Put("art/tiles/" + t.name + ".frm", FloorPicture(t.corners));
            Put("maps/city1.map", RuinMap());
            return dir;
        }

        private static byte[] TownProto(ObjectType type, int line, int size)
        {
            var pro = new byte[size];
            FrmPicture.Be(pro, 0, (int)type << 24 | (line + 1), 4);
            FrmPicture.Be(pro, 8, (int)type << 24 | line, 4);
            FrmPicture.Be(pro, 0x1C, -1, 4);
            return pro;
        }

        private static byte[] WallPicture(int wall)
        {
            const int w = 30, h = 70;
            byte colour = (byte)(new[] { 30, 34, 50, 54, 40, 44, 26, 26, 60, 60, 100, 100, 90 }[wall]);
            return FrmPicture.Pack(Enumerable.Range(0, w * h).Select(i => i < w * 3 ? (byte)62 : colour).ToArray(), w, h, 0, 0, 0, 0);
        }

        /// <summary>A floor tile as the game cuts it, in one colour for each corner.</summary>
        private static byte[] FloorPicture(string corners)
        {
            const int w = FrmPicture.TileWidth, h = FrmPicture.TileHeight;
            byte Colour(char c) { return (byte)(c == 'R' ? 14 : c == 'C' ? 42 : c == 'K' ? 30 : c == 'O' ? 95 : c == 'W' ? 85 : 112); }
            var px = new byte[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    // From the middle: along the two axes of a square, 48 by 12 dots and 32 by 24 dots.
                    double dx = x - w / 2, dy = y - h / 2, a = (dx * 24 + dy * 32) / (48 * 24 + 12 * 32), b = (dy * 48 - dx * 12) / (48 * 24 + 12 * 32);
                    if (Math.Abs(a) <= 0.52 && Math.Abs(b) <= 0.52) px[y * w + x] = Colour(corners[(b > 0 ? 2 : 0) + (a > 0 ? 1 : 0)]);
                }
            return FrmPicture.Pack(px, w, h, 0, 0, 0, 0);
        }

        /// <summary>A city map with one corner of a house that is left standing.</summary>
        private static byte[] RuinMap()
        {
            FalloutMap map = FalloutMap.CreateNew("CITY1.MAP", FalloutGame.Fallout2);
            void Wall(int x, int y, int line)
            {
                int id = map.AllocateObjectId();
                int hex = BuildingGeometry.Tile(x, y);
                map.Objects[0].Add(new MapObject { Id = id, Pid = 0x03000001 + line, Fid = 0x03000000 + line, Tile = hex, Data = new int[1] });
            }
            for (int i = 0; i < 8; i++) { Wall(101 + i, 101, 0); if (i > 0) Wall(101, 101 + i, 4); }
            return FalloutMapIO.WriteBytes(map);
        }

        /// <summary>The house style of the test game. Its door is only for the front, as with many styles of the real one.</summary>
        private static Tileset TownStyle()
        {
            var t = new Tileset
            {
                Kind = TilesetKind.Building, Name = "Test house", Back = new[] { "backa", "backb" }, Front = new[] { "fronta", "frontb" }, Left = new[] { "lefta" }, Right = new[] { "righta" },
                Corners = new[] { "cornbl", "cornbr", "cornfl", "cornfr" }, LeftStart = 1, RightStart = 1
            };
            for (int i = 0; i < 4; i++) t.Floor.Names[i] = "wood";
            t.ResetRoof("roof");
            TilesetPiece Piece(int along, string art, bool door = false) { return new TilesetPiece { Along = along, Art = art, Door = door }; }
            t.Openings.Add(new TilesetOpening { Side = BuildingKit.Front, Length = 2, Parity = 1, Pieces = { Piece(0, "dframe"), Piece(1, TownDoor, true) } });
            t.Openings.Add(new TilesetOpening { Side = BuildingKit.Front, Length = 2, Parity = 1, Door = false, Pieces = { Piece(0, "winfr"), Piece(1, "winfr") } });
            t.Openings.Add(new TilesetOpening { Side = BuildingKit.Right, Length = 1, Parity = -1, Door = false, Pieces = { Piece(0, "winrt") } });
            return t;
        }
    }
}
