using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Self tests for the Fence tool, the keys of the tools and the list of recent objects.</summary>
    public static partial class FalloutMapSelfTest
    {
        private const int FencePid = 0x03000100;
        /// <summary>Made up fence pictures: four corners, two pieces in turn for each direction, two ends, and a wall of another kind.</summary>
        private static readonly string[] FenceArt = { "fen6000", "fen6001", "fen6002", "fen6003", "fen7000", "fen7001", "fen2000", "fen2001", "fen9000", "fen9001", "brk1000" };

        private static int FenceNamed(string art) { return FencePid + Array.IndexOf(FenceArt, art); }
        private static string FenceArtOf(ProtoInfo p)
        {
            int at = p.Pid - FencePid;
            return at >= 0 && at < FenceArt.Length ? "art/walls/" + FenceArt[at] + ".frm" : "";
        }

        private static ProtoDatabase FenceProtos()
        {
            ProtoDatabase db = BrushProtos();
            foreach (string art in FenceArt)
            {
                var p = new ProtoInfo { Pid = FenceNamed(art), Fid = FenceNamed(art), Name = "Wall" };
                db.ByPid[p.Pid] = p;
                db.Catalog.Add(p);
            }
            return db;
        }

        /// <summary>
        /// The rule of the made up fence. The corners at the back also cover the hex below them, as the wide corners of the game do,
        /// and the pieces take turns from the corner on.
        /// </summary>
        private static Dictionary<int, string> FenceByRule(int x0, int y0, int wide, int deep)
        {
            var at = new Dictionary<int, string>();
            int Row(int x) { return (x0 & 1) == 0 && (x & 1) == 1 ? -1 : 0; }
            void Put(int x, int y, string art) { at[BuildingGeometry.Tile(x, y + Row(x))] = art; }
            int x1 = x0 + wide - 1, y1 = y0 + deep - 1;
            for (int x = x0 + 1; x < x1; x++) foreach (int y in new[] { y0, y1 }) Put(x, y, ((x - x0) & 1) == 1 ? "fen7001" : "fen7000");
            for (int y = y0 + 2; y < y1; y++) foreach (int x in new[] { x0, x1 }) Put(x, y, ((y - y0) & 1) == 0 ? "fen2001" : "fen2000");
            Put(x0, y0, "fen6000"); Put(x1, y0, "fen6001"); Put(x0, y1, "fen6002"); Put(x1, y1, "fen6003");
            return at;
        }

        private static void PutFence(FalloutMap map, ProtoDatabase db, Dictionary<int, string> fence)
        {
            foreach (var p in fence) map.Objects[0].Add(MapObjectFactory.CreateFromProto(map, db.ByPid[FenceNamed(p.Value)], p.Key, 0, 0, false));
        }

        private static List<FenceStyle> LearnedFences(ProtoDatabase db)
        {
            var learner = new FenceLearner(db, FenceArtOf);
            foreach (int shift in new[] { 0, 1 })
            {
                FalloutMap map = BrushMap();
                PutFence(map, db, FenceByRule(60 + shift, 60, 11, 12));
                PutFence(map, db, FenceByRule(90 + shift, 90, 15, 9));
                learner.Add(map, 0);
            }
            return learner.Styles();
        }

        private static void TestFences()
        {
            TestFencePath();
            TestFenceStyle();
            TestFenceGate();
            TestEditorKeys();
            TestFencesInEditor();
        }

        private static void TestFencePath()
        {
            var bad = new List<string>();
            foreach (int x in new[] { 80, 81 })
                foreach (int wide in new[] { 3, 4, 9, 14 })
                    foreach (int deep in new[] { 3, 4, 11 })
                        foreach (bool up in new[] { true, false })
                            foreach (FenceGate gate in Enum.GetValues(typeof(FenceGate)))
                            {
                                // The drag may start at any corner.
                                FencePath p = FencePath.Box(BuildingGeometry.Tile(x + wide, 70), BuildingGeometry.Tile(x, 70 + deep), up, 0, gate, 3);
                                var closed = new HashSet<int>(p.Hexes);
                                // The second column stands one hex lower when the row goes to the right first from an odd column.
                                int inside = !up && (x & 1) == 1 ? 72 : 71;
                                bool leaks = CaveCheck.Walk(BuildingGeometry.Tile(x + 1, inside), closed).Contains(5);
                                bool wantsGate = gate != FenceGate.None && (gate == FenceGate.Back || gate == FenceGate.Front ? wide : deep) >= 4;
                                if (leaks != wantsGate || closed.Count + p.Gate.Count != 2 * (wide + deep))
                                    bad.Add(x + "/" + wide + "x" + deep + "/" + up + "/" + gate);
                            }
            Check(bad.Count == 0, "Fence: a box closes all round for every size and start, and only a gate lets people through " + string.Join(", ", bad.Take(5)));
            int a = BuildingGeometry.Tile(50, 50);
            Check(FencePath.Box(a, a) == null && FencePath.Box(a, BuildingGeometry.Tile(52, 60)) == null && FencePath.Box(-1, a) == null
                && FencePath.Box(BuildingGeometry.Tile(0, 0), BuildingGeometry.Tile(9, 9)) == null
                && FencePath.Line(a, BuildingGeometry.Tile(60, 53)).Hexes.Count == 11 && FencePath.Line(a, a) == null,
                "Fence: a box that is too small or leaves the map is refused, and a line follows its longer way");
        }

        private static void TestFenceStyle()
        {
            ProtoDatabase db = FenceProtos();
            List<FenceStyle> styles = LearnedFences(db);
            bool one = styles.Count == 1 && !styles[0].Pieces.Contains(FenceNamed("brk1000")) && styles[0].Label.Contains("fen");
            Check(one, "Fence: the learner finds the one fence on the maps (" + styles.Count + ")");
            if (!one) return;
            var bad = new List<string>();
            foreach (int x in new[] { 70, 71 })
                foreach (int wide in new[] { 8, 9, 21 })
                    foreach (int deep in new[] { 7, 10 })
                    {
                        FalloutMap map = BrushMap();
                        int from = BuildingGeometry.Tile(x, 80), to = BuildingGeometry.Tile(x + wide - 1, 80 + deep - 1);
                        FencePath path = FencePath.BestBox(from, to, styles[0], FenceGate.None, 3);
                        FencePlan plan = FencePlan.Of(map, 0, db, path, styles[0]);
                        Dictionary<int, string> rule = FenceByRule(x, 80, path.Wide, path.Deep);
                        var got = plan.Pieces.ToDictionary(p => p.hex, p => FenceArt[p.pid - FencePid]);
                        int wrong = rule.Count(r => !got.TryGetValue(r.Key, out string art) || art != r.Value) + got.Keys.Count(h => !rule.ContainsKey(h));
                        // Two are bare: the hexes that the corners at the back cover.
                        if (wrong > 0 || plan.Bare.Count != 2) bad.Add(x + "/" + wide + "x" + deep + ": " + wrong + " wrong, " + plan.Bare.Count + " bare");
                    }
            Check(bad.Count == 0, "Fence: a new box of another size has the corners and the pieces in turn of the game's " + string.Join("; ", bad));
        }

        private static void TestFenceGate()
        {
            ProtoDatabase db = FenceProtos();
            FenceStyle style = LearnedFences(db).FirstOrDefault();
            if (style == null) return;
            FalloutMap map = BrushMap();
            ProtoInfo closer = db.ByPid[SceneryBlockers.SeeThroughPid];
            int from = BuildingGeometry.Tile(70, 80), to = BuildingGeometry.Tile(84, 92), inside = BuildingGeometry.Tile(75, 85);
            FenceLayer.Result Lay(FencePath path)
            {
                FencePlan plan = FencePlan.Of(map, 0, db, path, style);
                return FenceLayer.Lay(map, 0, db, plan, style.Pieces, closer, o => { }, o => { });
            }
            bool Out() { return CaveCheck.Walk(inside, CaveCheck.Blocked(map, 0, db)).Contains(5); }
            FenceLayer.Result first = Lay(FencePath.BestBox(from, to, style, FenceGate.None, 3));
            bool shut = first.Laid > 40 && first.Blockers == 2 && !Out();
            int count = map.Objects[0].Count;
            var ids = new HashSet<int>(map.Objects[0].Select(o => o.Id));
            FenceLayer.Result again = Lay(FencePath.BestBox(from, to, style, FenceGate.None, 3));
            bool same = again.Laid == 0 && map.Objects[0].Count == count && map.Objects[0].All(o => ids.Contains(o.Id));
            FencePath open = FencePath.BestBox(from, to, style, FenceGate.Front, 4);
            Lay(open);
            bool gate = Out() && open.Gate.Count == 4 && map.Objects[0].All(o => !open.Gate.Contains(o.Tile));
            Check(shut && same && gate, "Fence: it shuts people in, drawing it again changes nothing, and a gate opens it (" + shut + same + gate + ")");

            TestFenceDoor(style, db);

            // A fence that ends on the left side of the box, and one that runs into a house wall.
            int post = BuildingGeometry.Tile(70, 86), house = BuildingGeometry.Tile(120, 100);
            map.Objects[0].Add(new MapObject { Id = 9000, Pid = BrickPid, Tile = house, Data = new int[0] });
            FencePlan joined = FencePlan.Of(map, 0, db, FencePath.Line(BuildingGeometry.Tile(60, 86), BuildingGeometry.Tile(69, 86)), style);
            FencePlan met = FencePlan.Of(map, 0, db, FencePath.Line(BuildingGeometry.Tile(110, 100), house), style);
            Check(joined.Pieces.Any(p => p.hex == post) && met.Walled == 1 && met.Pieces.All(p => p.hex != house),
                "Fence: it joins a fence that stands there and stops at a house");

            FencePath box = FencePath.Box(from, to);
            FencePlan stones = FencePlan.Row(BrushMap(), 0, box, db.ByPid[StonePid], 1), gaps = FencePlan.Row(BrushMap(), 0, box, db.ByPid[StonePid], 3);
            Check(stones.Pieces.Count == box.Hexes.Count && Math.Abs(gaps.Pieces.Count - box.Hexes.Count / 3f) <= 1f,
                "Fence: the picked object goes on every hex, or on every third (" + gaps.Pieces.Count + " of " + box.Hexes.Count + ")");
        }

        /// <summary>A gate with a door: learned from a map, hung in the right place, and the only way in.</summary>
        private static void TestFenceDoor(FenceStyle plain, ProtoDatabase db)
        {
            var learner = new FenceLearner(db, FenceArtOf);
            FalloutMap game = BrushMap();
            Dictionary<int, string> pen = FenceByRule(61, 60, 15, 12);
            // The front side of the pen opens over three hexes, with the door on the middle one.
            foreach (int x in new[] { 66, 67, 68 }) pen.Remove(BuildingGeometry.Tile(x, 71));
            PutFence(game, db, pen);
            game.Objects[0].Add(MapObjectFactory.CreateFromProto(game, db.ByPid[DoorPid], BuildingGeometry.Tile(67, 71), 0, 0, false));
            learner.Add(game, 0);
            FenceDoor door = learner.Styles().SelectMany(s => s.Doors).FirstOrDefault();
            bool learned = door != null && door.Pid == DoorPid && door.Row && door.Length == 3 && door.At == 1 && plain.Doors.Count == 0;
            FalloutMap map = BrushMap();
            int doors = 0;
            for (int i = 0; i < 2 && learned; i++)
            {
                FencePath path = FencePath.BestBox(BuildingGeometry.Tile(70, 80), BuildingGeometry.Tile(84, 92), plain, FenceGate.Front, door.Length);
                FencePlan plan = FencePlan.Of(map, 0, db, path, plain);
                plan.Hang(door);
                doors = FenceLayer.Lay(map, 0, db, plan, plain.Pieces, db.ByPid[SceneryBlockers.SeeThroughPid], o => { }, o => { }).Doors;
            }
            HashSet<int> blocked = CaveCheck.Blocked(map, 0, db);
            List<int> at = map.Objects[0].Where(o => o.Pid == DoorPid).Select(o => o.Tile).ToList();
            int inside = BuildingGeometry.Tile(75, 85);
            bool one = at.Count == 1 && doors == 1;
            blocked.ExceptWith(at);
            bool open = CaveCheck.Walk(inside, blocked).Contains(5);
            blocked.UnionWith(at);
            Check(learned && one && open && !CaveCheck.Walk(inside, blocked).Contains(5) && FenceDoor.InMiddle(1, 1).At == 0,
                "Fence: a door is learned with its opening, hangs there once, and is the only way in (" + learned + one + open + ")");
        }

        private static void TestEditorKeys()
        {
            var keys = EditorKeys.Tools.Select(t => t.key).Concat(EditorKeys.Taken).ToList();
            Type tools = typeof(FalloutMapPlayEditor).GetNestedType("ToolMode", System.Reflection.BindingFlags.NonPublic);
            var names = Enum.GetNames(tools);
            const System.Reflection.BindingFlags Hidden = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
            var labels = (string[])typeof(FalloutMapPlayEditor).GetField("ToolNames", Hidden).GetValue(null);
            Check(keys.Distinct().Count() == keys.Count && EditorKeys.Tools.All(t => names.Contains(t.tool)) && names.Length == labels.Length
                && EditorKeys.ToolOf(UnityEngine.KeyCode.G) == "Fence" && EditorKeys.ToolOf(UnityEngine.KeyCode.T) == null && EditorKeys.LetterOf("Road") == null,
                "Keys: each letter has one job, and every tool on a key exists");
            var recent = new RecentList("5,7,x,5,9");
            bool read = recent.Text == "5,7,9";
            bool front = recent.Add(9) && !recent.Add(9) && recent.Text == "9,5,7";
            for (int i = 100; i < 150; i++) recent.Add(i);
            Check(read && front && recent.Items.Count == RecentList.Most && recent.Items[0] == 149
                && new RecentList(recent.Text).Text == recent.Text && new RecentList(null).Items.Count == 0,
                "Recent: the last placed object comes first, each once, and the list is kept as text");
        }

        /// <summary>The Fence tool, the keys and Esc in the editor itself.</summary>
        private static void TestFencesInEditor()
        {
            ProtoDatabase db = FenceProtos();
            using (var hand = new EditorHand(BrushMap(), db, null))
            {
                int from = BuildingGeometry.Tile(80, 80), to = BuildingGeometry.Tile(92, 90);
                void Drag() { hand.Set("toolStartHex", from); hand.Set("toolEndHex", to); hand.Set("mapToolDragging", true); }
                bool Key(UnityEngine.KeyCode key) { return (bool)hand.Call("EditorKey", key, '\0'); }
                Key(UnityEngine.KeyCode.G);
                bool taken = hand.Get<object>("tool").ToString() == "Fence";
                List<FenceStyle> styles = LearnedFences(db);
                hand.Set("fenceStyles", styles); hand.Set("fenceStyle", styles[0]);
                Drag();
                string size = (string)hand.Call("DragSize");
                Key(UnityEngine.KeyCode.Escape);
                bool stopped = !hand.Get<bool>("mapToolDragging") && hand.Map.Objects[0].Count == 0 && hand.Get<object>("tool").ToString() == "Fence";
                Drag();
                hand.Call("MapToolUp");
                hand.Call("CommitPendingEdit");
                int laid = hand.Map.Objects[0].Count;
                hand.Undo();
                bool undone = hand.Map.Objects[0].Count == 0;
                Key(UnityEngine.KeyCode.Escape);
                Check(taken && size.Contains(" x 11 hexes") && stopped && laid > 40 && undone && hand.Get<object>("tool").ToString() == "Select",
                    "Fence in the editor: G takes it, the size shows, Esc stops the drag, one Undo takes it all, Esc again puts it away (" + taken + size + stopped + laid + undone + ")");
                hand.Map.Objects[0].Add(new MapObject { Id = 700, Pid = StonePid, Tile = from, Rotation = 2, Data = new int[0] });
                hand.Set("hoverTile", from);
                Key(UnityEngine.KeyCode.I);
                bool stone = hand.Get<ProtoInfo>("selectedProto").Pid == StonePid && hand.Get<int>("placeRotation") == 2 && hand.Get<object>("tool").ToString() == "Object";
                hand.SetTool("Floor");
                Key(UnityEngine.KeyCode.I);
                Check(stone && hand.Get<int>("brushArtId") == 7, "Keys: I takes the object under the mouse, or its floor for the floor brush");
                hand.SetTool("Building");
                string cycle = "";
                for (int i = 0; i < 4; i++) { hand.Call("ToggleSelectTool"); cycle += hand.Get<object>("tool") + " "; }
                Check(cycle == "Select Move Area Select ", "Right click: goes from any tool to Select, then round Select, Move and Select area (" + cycle + ")");
                Key(UnityEngine.KeyCode.PageUp);
                bool up = hand.Get<int>("activeElevation") == 1;
                Key(UnityEngine.KeyCode.PageDown); Key(UnityEngine.KeyCode.PageDown);
                Check(up && hand.Get<int>("activeElevation") == 0, "Keys: Page Up and Page Down change the elevation and stop at the last");
            }
        }

        /// <summary>The fences of the real game.</summary>
        private static void TestFencesGame(string game)
        {
            if (!Directory.Exists(game)) { Lines.Add("SKIP: fences with the game, no game"); return; }
            using (GameFileSystem fs = GameFileSystem.Open(game))
            {
                ProtoDatabase db = ProtoDatabase.Load(fs);
                var art = new GameArt(fs);
                List<FenceStyle> styles = FenceLearner.Learn(fs, db, art);
                Lines.Add("INFO fences: " + string.Join("; ", styles.Select(s => s.Label + " " + s.Uses)));
                var open = new List<string>();
                foreach (FenceStyle s in styles)
                {
                    FalloutMap map = BrushMap();
                    FencePath path = FencePath.BestBox(BuildingGeometry.Tile(80, 80), BuildingGeometry.Tile(94, 92), s, FenceGate.None, 3);
                    FenceLayer.Lay(map, 0, db, FencePlan.Of(map, 0, db, path, s), s.Pieces, WallBlockers.FindBlockerProto(db), o => { }, o => { });
                    if (CaveCheck.Walk(BuildingGeometry.Tile(86, 86), CaveCheck.Blocked(map, 0, db)).Contains(5)) open.Add(s.Label);
                }
                Check((fs.IsFallout1 || styles.Count > 0) && open.Count == 0, "Fence: the game's own fences are found, and each closes a box " + string.Join(", ", open));
                art.Dispose();
            }
        }
    }
}
