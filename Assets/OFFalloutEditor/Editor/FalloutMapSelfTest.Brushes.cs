using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Self tests for the object brushes: Spray, Erase objects and Black edge, without a game.</summary>
    public static partial class FalloutMapSelfTest
    {
        private const int GrassPid = 0x02000001, StonePid = 0x02000002, DoorPid = 0x02000003, RatPid = 0x01000001, BrickPid = 0x03000001;

        /// <summary>A few made up prototypes: grass, a stone that blocks, a door, a rat, a wall and the blocking hex.</summary>
        private static ProtoDatabase BrushProtos()
        {
            var db = new ProtoDatabase();
            void Add(int pid, string name, int flags, int? subtype)
            {
                var p = new ProtoInfo { Pid = pid, Fid = pid, Name = name, Flags = flags, Subtype = subtype };
                db.ByPid[pid] = p;
                db.Catalog.Add(p);
            }
            Add(GrassPid, "Grass", WallBlockers.NoBlockFlag, 5);
            Add(StonePid, "Stone", 0, 5);
            Add(DoorPid, "Door", 0, 0);
            Add(RatPid, "Rat", 0, null);
            Add(BrickPid, "Brick", 0, null);
            Add(SceneryBlockers.SeeThroughPid, "Secret Blocking Hex", unchecked((int)0xA0000000), 5);
            return db;
        }

        private static FalloutMap BrushMap()
        {
            FalloutMap map = FalloutMap.CreateNew("BRUSH.MAP", FalloutGame.Fallout2);
            for (int s = 0; s < MapConstants.SquareCount; s++) map.Tiles[0][s] = 0x00010000u | 7u;
            map.EnteringTile = 5;
            return map;
        }

        private static void TestBrushes()
        {
            TestSpray();
            TestEraser();
            TestBlackEdge();
            TestDepth();
            TestPictures();
            TestBrushesInEditor();
        }

        private static void TestSpray()
        {
            ProtoDatabase db = BrushProtos();
            FalloutMap map = BrushMap();
            int mid = BuildingGeometry.Tile(100, 100);
            Check(ObjectSpray.Takes(db.ByPid[GrassPid], db) && ObjectSpray.Takes(db.ByPid[RatPid], db) && !ObjectSpray.Takes(db.ByPid[DoorPid], db)
                && !ObjectSpray.Takes(db.ByPid[BrickPid], db)
                && !ObjectSpray.Takes(db.ByPid[SceneryBlockers.SeeThroughPid], db) && !ObjectSpray.Takes(null, db), "Spray: takes loose things, not walls, doors or blockers");
            int wide = -1;
            IEnumerable<int> Put(ProtoInfo p, int hex, int turn)
            {
                map.Objects[0].Add(MapObjectFactory.CreateFromProto(map, p, hex, 0, turn, false));
                // The first one is wide: it also takes the hex to its right.
                if (wide >= 0) return new int[0];
                wide = HexLattice.Step(hex, HexLattice.Offsets[0]);
                return new[] { wide };
            }
            MapObject exit = new MapObject { Id = 900, Pid = MapConstants.ExitGridFirstPid, Tile = HexLattice.Step(mid, HexLattice.Offsets[0] * 2),
                Data = new int[5] };
            map.Objects[0].Add(exit);
            map.EnteringTile = mid;
            var spray = new ObjectSpray { Spread = 5, Count = 10 };
            spray.Begin(map, 0, db);
            var both = new[] { db.ByPid[GrassPid], db.ByPid[StonePid] };
            var random = new Random(7);
            for (int i = 0; i < 40; i++) spray.Dab(map, 0, mid, both, random, Put);
            List<MapObject> put = map.Objects[0].Where(o => o != exit).ToList();
            HashSet<int> reach = HexLattice.Disc(mid, 5), kept = HexLattice.Disc(mid, 1);
            kept.UnionWith(HexLattice.Disc(exit.Tile, 1));
            bool alone = put.Select(o => o.Tile).Distinct().Count() == put.Count && put.All(o => reach.Contains(o.Tile) && o.Tile != wide);
            Check(alone && put.All(o => !kept.Contains(o.Tile)) && put.Count == reach.Count(h => !kept.Contains(h) && h != wide) && spray.Placed == put.Count,
                "Spray: fills its circle and no more, one thing on a hex, and leaves the start and the exits free (" + put.Count + ")");
            Check(put.Any(o => o.Pid == GrassPid) && put.Any(o => o.Pid == StonePid), "Spray: a mix gives all its objects");

            map = BrushMap();
            foreach (int s in Enumerable.Range(0, MapConstants.SquareCount).Where(s => s % 100 < 50)) map.Tiles[0][s] = MapConstants.EmptySquare;
            wide = 0;
            spray.Begin(map, 0, db);
            for (int i = 0; i < 20; i++) spray.Dab(map, 0, mid, both, random, Put);
            bool onFloor = map.Objects[0].Count > 0 && map.Objects[0].All(o => HexShift.SquareOf(o.Tile) % 100 >= 50);
            spray.OnlyFloor = false;
            for (int i = 0; i < 20; i++) spray.Dab(map, 0, mid, both, random, Put);
            Check(onFloor && map.Objects[0].Any(o => HexShift.SquareOf(o.Tile) % 100 < 50), "Spray: stays on the floor until it is told not to");
            Check(!spray.Due(mid) && !spray.Due(HexLattice.Step(mid, HexLattice.Offsets[0])) && spray.Due(HexLattice.Step(mid, HexLattice.Offsets[0] * 3)), "Spray: a drag puts the next handful down some hexes on");
            spray.Resize(99); spray.Recount(-99);
            Check(spray.Spread == ObjectSpray.MaxSpread && spray.Count == 1, "Spray: the keys stop at the largest and the smallest size");
        }

        private static void TestEraser()
        {
            ProtoDatabase db = BrushProtos();
            FalloutMap map = BrushMap();
            int mid = BuildingGeometry.Tile(100, 100);
            int[] pids = { BrickPid, GrassPid, RatPid, SceneryBlockers.SeeThroughPid, 0x0500000C, MapConstants.ExitGridFirstPid };
            foreach (int pid in pids) map.Objects[0].Add(new MapObject { Id = map.Objects[0].Count + 1, Pid = pid,
                Tile = HexLattice.Step(mid, HexLattice.Offsets[0]), Data = new int[0] });
            var far = new MapObject { Id = 50, Pid = GrassPid, Tile = HexLattice.Step(mid, HexLattice.Offsets[0] * 3), Data = new int[0] };
            map.Objects[0].Add(far);
            var eraser = new ObjectEraser { Size = 1 };
            int[] Gone() { return eraser.Under(map, 0, eraser.Reach(mid), db).Select(o => o.Pid).ToArray(); }
            bool small = Gone().Length == 0;
            eraser.Size = 2;
            bool shown = Gone().SequenceEqual(new[] { BrickPid, GrassPid, RatPid });
            eraser.Walls = false;
            bool hidden = Gone().SequenceEqual(new[] { GrassPid, RatPid }) && eraser.Spares() == "walls";
            eraser.Things = eraser.Critters = false;
            eraser.WallBlockers = eraser.ScrollBlockers = eraser.ExitGrids = true;
            bool marks = Gone().SequenceEqual(new[] { SceneryBlockers.SeeThroughPid, 0x0500000C, MapConstants.ExitGridFirstPid });
            Check(small && shown && hidden && marks, "Eraser: takes what is shown under the brush, and leaves hidden layers, exits and blockers alone (" + small + shown + hidden + marks + ")");
        }

        /// <summary>A picture of one colour, with a name as the game's art has it.</summary>
        private static FrmFrame Plain(int width, int height, string name, byte colour = 1)
        {
            return new FrmFrame { Width = width, Height = height, Path = "art/scenery/" + name, Pixels = Enumerable.Repeat(colour, width * height).ToArray() };
        }

        private static void TestBlackEdge()
        {
            var side = new ProtoInfo { Pid = BlackEdge.SidePid, Fid = 0x02000005, Subtype = 5 };
            var flat = new ProtoInfo { Pid = BlackEdge.FlatPid, Fid = 0x02000006, Subtype = 5 };
            var bad = new List<string>();
            // The shift of the art is what a wrong rule trips over, so more than one is tried.
            foreach (int shift in new[] { 0, 7, -13 })
            {
                FrmFrame sideArt = Plain(160, 168, "black002.frm"), flatArt = Plain(320, 148, "black003.frm");
                sideArt.ArtOffsetX = flatArt.ArtOffsetY = shift;
                var edge = new BlackEdge(side, sideArt, flat, flatArt);
                int a = BuildingGeometry.Tile(100, 60), b = BuildingGeometry.Tile(100, 130);
                string wrong = EdgeFaults(edge, edge.Round(a, b), a, b);
                if (wrong.Length > 0) bad.Add(shift + ": " + wrong);
                wrong = EdgeFaults(edge, edge.Round(a, b, 3), a, b, 360f);
                if (wrong.Length > 0) bad.Add(shift + ", 3 rows: " + wrong);
            }
            Check(bad.Count == 0, "Black edge: a box gets black on all four sides without a gap, and the inside stays free " + string.Join("; ", bad));

            var plain = new BlackEdge(side, Plain(160, 168, "black002.frm"), flat, Plain(320, 148, "black003.frm"));
            int from = BuildingGeometry.Tile(120, 90), to = HexLattice.Step(from, new UnityEngine.Vector2Int(320, 0));
            to = to < 0 ? HexLattice.Step(HexLattice.Step(from, new UnityEngine.Vector2Int(160, 0)), new UnityEngine.Vector2Int(160, 0)) : to;
            MapScenePainter.HexCenter(from, out float x, out float y);
            var below = new UnityEngine.Vector2(x, y + 500f);
            float Top(List<BlackEdge.Piece> l) { MapScenePainter.HexCenter(l[0].Hex, out _, out float cy); return cy - 147f; }
            List<BlackEdge.Piece> up = plain.Line(from, to, below, false), down = plain.Line(from, to, below, true);
            Check(up.Count > 0 && up.All(p => p.Proto == flat) && Math.Abs(Top(up) + 148f - y) <= 6f && Math.Abs(Top(down) - y) <= 6f
                && plain.Line(from, from, below, false).Count == 0,
                "Black edge: one line has its black away from the middle of the map, or on the other side when asked");
            FalloutMap map = BrushMap();
            int laid = BlackEdge.Lay(map, 0, up), again = BlackEdge.Lay(map, 0, up);
            Check(laid == up.Count && again == 0 && map.Objects[0].Count == laid, "Black edge: laying it twice changes nothing");
        }

        /// <summary>Paints the pieces and looks at the pixels: a rim outside the box must be black, and the inside must not.</summary>
        private static string EdgeFaults(BlackEdge edge, List<BlackEdge.Piece> pieces, int a, int b, float deep = 120f)
        {
            MapScenePainter.HexCenter(a, out float ax, out float ay);
            MapScenePainter.HexCenter(b, out float bx, out float by);
            float left = Math.Min(ax, bx), right = Math.Max(ax, bx), top = Math.Min(ay, by), bottom = Math.Max(ay, by);
            var boxes = pieces.Select(p =>
            {
                FrmFrame f = edge.ArtOf(p.Proto);
                MapScenePainter.FramePlace(new MapObject { Tile = p.Hex }, f, 0, 0, out float l, out float t);
                return (l, t, r: l + f.Width, b: t + f.Height);
            }).ToList();
            bool Black(float x, float y) { return boxes.Any(q => x >= q.l && x < q.r && y >= q.t && y < q.b); }
            // The game's hexes are 12 pixels apart, so an edge can lie half of that away from the line.
            for (float x = left - 100f; x <= right + 100f; x += 5f)
                for (float far = 10f; far <= deep; far += 10f)
                    if (!Black(x, top - far) || !Black(x, bottom + far)) return "gap above or below at " + (x - left);
            for (float y = top - 100f; y <= bottom + 100f; y += 5f)
                for (float far = 10f; far <= deep; far += 10f)
                    if (!Black(left - far, y) || !Black(right + far, y)) return "gap left or right at " + (y - top);
            for (float y = top + 10f; y <= bottom - 10f; y += 9f)
                for (float x = left + 10f; x <= right - 10f; x += 9f)
                    if (Black(x, y)) return "black inside at " + (x - left) + ", " + (y - top);
            return "";
        }
    }
}
