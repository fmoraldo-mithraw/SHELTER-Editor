using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Self tests for front and behind, the saved pictures, the brushes in the editor, and all of it on the game's own maps.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestDepth()
        {
            ProtoDatabase db = BrushProtos();
            FalloutMap map = BrushMap();
            var art = new Dictionary<int, FrmFrame> { [GrassPid] = Plain(20, 20, "grass.frm"), [StonePid] = Plain(60, 60, "stone.frm"), [BrickPid] = Plain(32, 90, "brick.frm") };
            int mid = BuildingGeometry.Tile(100, 100);
            MapObject Put(int pid, int hex, int y)
            {
                var o = new MapObject { Id = map.Objects[0].Count + 1, Pid = pid, Fid = pid, Tile = hex, Y = y, Flags = db.ByPid[pid].Flags,
                    Data = new int[1] };
                map.Objects[0].Add(o);
                return o;
            }
            // Three stones in a row, each over the one before it, and a tuft of grass that the middle one hides.
            MapObject back = Put(StonePid, HexLattice.Step(mid, HexLattice.Offsets[5]), 0), middle = Put(StonePid, mid, 0),
                front = Put(StonePid, HexLattice.Step(mid, HexLattice.Offsets[1]), 0);
            MapObject grass = Put(GrassPid, HexLattice.Step(mid, HexLattice.Offsets[4]), 0);
            bool Over(MapObject a, MapObject b)
            {
                List<MapObject> order = MapScenePainter.DrawOrder(map.Objects[0]);
                return order.IndexOf(a) > order.IndexOf(b);
            }
            (int, int) At(MapObject o)
            {
                MapScenePainter.FramePlace(o, art[o.Pid], 0, 0, out float x, out float y);
                return ((int)Math.Floor(x), (int)Math.Floor(y));
            }
            ObjectDepth.Outcome Move(MapObject o, DepthStep step, out MapObject blocker, Func<int, bool> closed = null)
            {
                ObjectDepth plan = ObjectDepth.Plan(map, o, step, x => art.TryGetValue(x.Pid, out FrmFrame f) ? f : null,
                    x => !BuildingTemplate.IsBlocker(db, x.Pid), closed ?? (h => false));
                blocker = plan.Result == ObjectDepth.Outcome.Found ? plan.Apply(map, o, db.ByPid[SceneryBlockers.SeeThroughPid]) : null;
                return plan.Result;
            }
            var place = map.Objects[0].ToDictionary(o => o, At);
            bool before = Over(middle, grass) && Over(middle, back) && Over(front, middle);
            ObjectDepth.Outcome up = Move(grass, DepthStep.Front, out MapObject none);
            bool grassUp = up == ObjectDepth.Outcome.Found && none == null && Over(grass, middle) && Over(grass, back)
                && Move(grass, DepthStep.Front, out _) == ObjectDepth.Outcome.Already;
            Move(grass, DepthStep.Back, out _);
            Check(before && grassUp && Over(back, grass) && place.All(p => At(p.Key) == p.Value), "Depth: a hidden thing comes to the front or goes behind, and its picture stays on its spot (" + before + grassUp + ")");

            int old = middle.Tile;
            Move(middle, DepthStep.Forward, out MapObject stands);
            bool solid = stands != null && stands.Tile == old && (stands.Flags & WallBlockers.NoBlockFlag) == 0
                && (middle.Flags & WallBlockers.NoBlockFlag) != 0;
            Check(Over(middle, front) && solid && place.All(p => At(p.Key) == p.Value) && CaveCheck.Blocked(map, 0, db).Contains(old), "Depth: what blocked the way still blocks it, at the same hex");
            Move(middle, DepthStep.Backward, out MapObject second);
            Check(Over(front, middle) && second == null, "Depth: one step back takes one step forward back, and needs no second blocker");

            // On one hex only the order in the file counts, so nothing has to move.
            MapObject first = Put(GrassPid, 9000, 0), last = Put(GrassPid, 9000, 0);
            Move(first, DepthStep.Forward, out _);
            bool same = first.Tile == 9000 && first.X == 0 && Over(first, last);
            byte[] bytes = FalloutMapIO.WriteBytes(map, db.SubtypeOf);
            List<MapObject> read = FalloutMapIO.ReadBytes(bytes, db.SubtypeOf).Objects[0];
            bool kept = read.FindIndex(o => o.Id == first.Id) > read.FindIndex(o => o.Id == last.Id)
                && map.Objects[0].All(o => read.Any(r => r.Id == o.Id && r.Tile == o.Tile && r.X == o.X && r.Y == o.Y && r.Flags == o.Flags));
            Check(same && kept, "Depth: two things on one hex change their order in the list, and the map file keeps it all");
            Check(Move(last, DepthStep.Front, out _, h => true) == ObjectDepth.Outcome.Found
                && Move(front, DepthStep.Back, out _, h => true) == ObjectDepth.Outcome.NoHex, "Depth: closed hexes are not used");
            Check(!ObjectDepth.CanMove(new MapObject { Pid = DoorPid }, db) && !ObjectDepth.CanMove(new MapObject { Pid = RatPid }, db)
                && ObjectDepth.CanMove(new MapObject { Pid = BrickPid }, db), "Depth: doors and people stay on their hex");
        }

        private static void TestPictures()
        {
            var random = new Random(5);
            uint[] pixels = Enumerable.Range(0, 37 * 23).Select(i => (uint)random.Next(1 << 24) | (i % 3 == 0 ? 0u : 0xFF000000u)).ToArray();
            SheetPicture back = SheetPicture.Decode(PngFile.Write(pixels, 37, 23, true)), full = SheetPicture.Decode(PngFile.Write(pixels, 37, 23, false));
            Check(back.Width == 37 && back.Height == 23 && back.Pixels.Select((c, i) => c >> 24 == 0 ? c >> 24 == pixels[i] >> 24 : c == pixels[i]).All(b => b)
                && full.Pixels.Select((c, i) => c == (pixels[i] | 0xFF000000u)).All(b => b), "PNG: a written picture reads back the same, with and without see-through pixels");

            // A walk of three frames with a jitter, wider to the right, each side in a colour of its own.
            uint[] palette = Enumerable.Range(0, 256).Select(i => 0xFF000000u | (uint)(i * 4 % 256) << 16 | (uint)(255 - i & 0xFC) << 8 | (uint)(i & 0x3F) << 2).ToArray();
            var walk = new FrmAnimation { Fps = 12, Action = 1 };
            for (int d = 0; d < 6; d++)
            {
                UnityEngine.Vector2Int[] moves = SheetTravel.Moves(d, 40, 3);
                walk.Dirs[d] = Enumerable.Range(0, 3).Select(i => new FrmFrame
                {
                    Width = 9 + d + i, Height = 21 - i, ArtOffsetX = 2 - d, ArtOffsetY = d, OffsetX = moves[i].x, OffsetY = moves[i].y,
                    Pixels = Enumerable.Range(0, (9 + d + i) * (21 - i)).Select(k => (byte)(k == 0 ? 0 : 10 + d * 3 + i)).ToArray()
                }).ToArray();
            }
            CritterSheets.Sheet sheet = CritterSheets.Make("ab", walk, palette);
            var settings = new CharacterSheet { Code = "ab", Picture = "walk", Scale = 50, MarginX = 9 };
            bool read = CritterSheets.Read(CritterSheets.Numbers(sheet, "tester"), settings, sheet.Width, sheet.Height);
            var cut = new SpriteSheet(palette).Cut(settings, new SheetPicture { Width = sheet.Width, Height = sheet.Height, Pixels = sheet.Pixels,
                HasHoles = true }, out string problem);
            Check(read && problem.Length == 0 && settings.Step == 40 && settings.Fps == 12 && settings.Action == 1 && SameOnHex(walk, cut, palette),
                "Sprite sheets: a saved walk is taken back with its numbers, and stands and moves the same " + problem);
            Check(!CritterSheets.Read(CritterSheets.Numbers(sheet, "tester"), new CharacterSheet(), sheet.Width + 1, sheet.Height)
                && !CritterSheets.Read(null, new CharacterSheet(), 10, 10) && !CritterSheets.Read("{}", new CharacterSheet(), 10, 10),
                "Sprite sheets: numbers that do not fit the picture are not used");
        }

        /// <summary>True when every frame puts the same colours on the same spots of the hex, and the frames move alike.</summary>
        private static bool SameOnHex(FrmAnimation a, FrmAnimation b, uint[] palette)
        {
            if (a == null || b == null || a.Count != b.Count) return false;
            for (int d = 0; d < 6; d++)
                for (int f = 0; f < a.Count; f++)
                {
                    Dictionary<int, uint> one = OnHex(a.Dirs[d][f], CritterPlace.Places(a.Dirs[d])[f], palette),
                        two = OnHex(b.Dirs[d][f], CritterPlace.Places(b.Dirs[d])[f], palette);
                    if (one.Count != two.Count || one.Any(p => !two.TryGetValue(p.Key, out uint c) || c != p.Value)) return false;
                }
            return true;
        }

        /// <summary>Through the editor: a drag is one Undo step, a hidden layer is safe, and the size follows the keys.</summary>
        private static void TestBrushesInEditor()
        {
            ProtoDatabase db = BrushProtos();
            using (var hand = new EditorHand(BrushMap(), db, null))
            {
                int mid = BuildingGeometry.Tile(100, 100), far = HexLattice.Step(mid, HexLattice.Offsets[0] * 4);
                hand.SetTool("Spray");
                hand.Call("BrushDown", mid);
                bool asks = hand.Map.Objects[0].Count == 0 && hand.Status.Contains("Pick");
                hand.Set("selectedProto", db.ByPid[StonePid]);
                hand.Call("BrushDown", mid);
                int one = hand.Map.Objects[0].Count;
                hand.Call("BrushDrag", mid, far);
                hand.Call("CommitPendingEdit");
                int two = hand.Map.Objects[0].Count;
                hand.Call("UndoEdit", false);
                bool undone = hand.Map.Objects[0].Count == 0;
                hand.Call("UndoEdit", true);
                Check(asks && one == 3 && two == 6 && undone && hand.Map.Objects[0].Count == 6, "Spray in the editor: a drag puts down two handfuls, and Undo takes both (" + one + ", " + two + ")");
                hand.Get<List<int>>("sprayMix").Add(GrassPid);
                bool mixed = ((List<ProtoInfo>)hand.Call("SprayPieces")).Single().Pid == GrassPid;
                bool stays = hand.Call("ToolForPicked", db.ByPid[RatPid]).ToString() == "Spray" && hand.Call("ToolForPicked", db.ByPid[DoorPid]).ToString() == "Object";
                bool size = (bool)hand.Call("ResizeBrush", 2, false) && (bool)hand.Call("ResizeBrush", 1, true) && hand.Get<ObjectSpray>("spray").Spread == 6
                    && hand.Get<ObjectSpray>("spray").Count == 4;
                hand.SetTool("Select");
                Check(mixed && stays && size && !(bool)hand.Call("ResizeBrush", 1, false), "Spray in the editor: a mix goes first, picking a rat keeps the tool, a door does not, and keys change the size");

                hand.Map.Objects[0].Add(new MapObject { Id = 700, Pid = BrickPid, Tile = mid, Data = new int[0] });
                hand.Get<MapHistory>("history").BreakGroup();
                hand.SetTool("Eraser");
                hand.Get<ObjectEraser>("eraser").Size = 9;
                hand.Get<MapCanvasView>("canvas").ShowWalls = false;
                hand.Call("BrushDown", mid);
                bool wallStays = hand.Map.Objects[0].Count == 1 && hand.Map.Objects[0][0].Pid == BrickPid && hand.Status.Contains("walls");
                hand.Get<MapCanvasView>("canvas").ShowWalls = true;
                hand.Call("BrushDown", mid);
                Check(wallStays && hand.Map.Objects[0].Count == 0, "Eraser in the editor: takes the objects, and the wall only once walls are shown");
                hand.SetTool("BlackEdge");
                hand.Set("toolStartHex", mid); hand.Set("toolEndHex", far);
                hand.Call("BrushUp");
                Check(hand.Map.Objects[0].Count == 0 && hand.Status.Contains("does not have"), "Black edge in the editor: says so when the game does not have the pieces");
            }
        }

        /// <summary>The same tools with the real art and maps of Fallout 2.</summary>
        private static void TestBrushesGame(string game)
        {
            if (!Directory.Exists(game)) { Lines.Add("SKIP: object brushes with the game, no game"); return; }
            using (GameFileSystem fs = GameFileSystem.Open(game))
            {
                ProtoDatabase db = ProtoDatabase.Load(fs);
                var art = new GameArt(fs);
                BlackEdge edge = BlackEdge.Find(db, art);
                if (edge == null) Lines.Add("SKIP: black edge with the game: it has no " + BlackEdge.SideArt + " and " + BlackEdge.FlatArt + " (the Restoration Project brings them)");
                else
                {
                    int a = BuildingGeometry.Tile(100, 60), b = BuildingGeometry.Tile(100, 130);
                    string wrong = EdgeFaults(edge, edge.Round(a, b), a, b);
                    Check(wrong.Length == 0, "Black edge: the game's own two pieces close a box " + wrong);
                }
                if (fs.IsFallout1) return;
                TestSheetsOfGame(fs, art);
                TestDepthOnMaps(fs, db, art);
            }
        }

        private static void TestSheetsOfGame(GameFileSystem fs, GameArt art)
        {
            var bad = new List<string>();
            int moves = 0;
            var cutter = new SpriteSheet(art.PaletteArgb);
            foreach (string critter in new[] { "hmjmps", "nmpeas", "mamrat", "madeth" })
                foreach (CritterMove m in CritterCodes.All)
                {
                    FrmAnimation file = CritterPlace.ReadPlaced(fs, critter, m.Code);
                    CritterSheets.Sheet s = CritterSheets.Make(m.Code, file, art.PaletteArgb);
                    if (s == null || !s.Fits) continue;
                    // Colours that blink in the game become steady ones when a sheet is taken back, so those moves are left out.
                    if (file.Dirs.Any(d => d.Any(f => f.Pixels.Any(v => v > 228)))) continue;
                    var settings = new CharacterSheet { Code = m.Code, Picture = critter + m.Code };
                    if (!CritterSheets.Read(CritterSheets.Numbers(s, critter), settings, s.Width, s.Height)) { bad.Add(critter + m.Code + " numbers"); continue; }
                    FrmAnimation cut = cutter.Cut(settings, new SheetPicture { Width = s.Width, Height = s.Height, Pixels = s.Pixels,
                        HasHoles = true }, out string problem);
                    if (!SameOnHex(file, cut, art.PaletteArgb)) bad.Add(critter + m.Code + " " + problem);
                    moves++;
                }
            Check(moves > 40 && bad.Count == 0, "Sprite sheets: " + moves + " moves of the game's critters come back the same " + string.Join(", ", bad.Take(8)));
        }

        /// <summary>The hexes nobody can walk on, by the rule of the game itself: it looks at the flag of walls too.</summary>
        private static HashSet<int> ClosedInGame(FalloutMap map, int level)
        {
            return new HashSet<int>(map.Objects[level].Where(o => (o.ObjectType == ObjectType.Wall || o.ObjectType == ObjectType.Scenery)
                && (o.Flags & WallBlockers.NoBlockFlag) == 0).Select(o => o.Tile));
        }

        /// <summary>Brings scenery of real maps to the front and back, and looks at the order the game would draw.</summary>
        private static void TestDepthOnMaps(GameFileSystem fs, ProtoDatabase db, GameArt art)
        {
            int done = 0, already = 0, stuck = 0;
            var bad = new List<string>();
            foreach (string name in new[] { "ARVILLAG.MAP", "DENBUS1.MAP", "KLATOXCV.MAP" })
            {
                byte[] bytes = fs.ReadMapForEdit(name);
                if (bytes == null) continue;
                FalloutMap map = FalloutMapIO.ReadBytes(bytes, db.SubtypeOf);
                int level = map.EnteringElevation;
                foreach (MapObject o in map.Objects[level].Where(x => ObjectDepth.CanMove(x, db)).Where((x, i) => i % 23 == 0).Take(40).ToList())
                    foreach (DepthStep step in new[] { DepthStep.Front, DepthStep.Back })
                    {
                        FrmFrame frame = art.GetObjectFrame(o.Fid, o.Rotation, o.Frame);
                        if (frame == null) continue;
                        MapScenePainter.FramePlace(o, frame, 0, 0, out float x0, out float y0);
                        var ground = new BlockerGround(map, level, db);
                        ObjectDepth plan = ObjectDepth.Plan(map, o, step, x => art.GetObjectFrame(x.Fid, x.Rotation, x.Frame),
                            x => !BuildingTemplate.IsBlocker(db, x.Pid) && x.ObjectType != ObjectType.Misc, ground.Targets.Contains);
                        if (plan.Result == ObjectDepth.Outcome.Already) { already++; continue; }
                        if (plan.Result == ObjectDepth.Outcome.NoHex) { stuck++; continue; }
                        HashSet<int> closed = ClosedInGame(map, level);
                        plan.Apply(map, o, SceneryBlockers.SeeThroughProto(db));
                        MapScenePainter.FramePlace(o, frame, 0, 0, out float x1, out float y1);
                        if (x0 != x1 || y0 != y1) bad.Add(name + " " + o.Id + " moved");
                        if (!closed.SetEquals(ClosedInGame(map, level))) bad.Add(name + " " + o.Id + " opened or closed a way");
                        ObjectDepth again = ObjectDepth.Plan(map, o, step, x => art.GetObjectFrame(x.Fid, x.Rotation, x.Frame),
                            x => !BuildingTemplate.IsBlocker(db, x.Pid) && x.ObjectType != ObjectType.Misc, h => false);
                        if (again.Result != ObjectDepth.Outcome.Already) bad.Add(name + " " + o.Id + " is not there yet");
                        done++;
                    }
            }
            Check(done > 10 && bad.Count == 0, "Depth on the game's maps: " + done + " objects changed, " + already + " were there, " + stuck + " had no hex " + string.Join(", ", bad.Take(5)));
        }
    }
}
