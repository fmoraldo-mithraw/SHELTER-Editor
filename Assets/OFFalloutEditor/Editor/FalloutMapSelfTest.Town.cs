using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Self tests for the town generator: the plan, and a whole town in a small made-up game.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestTown()
        {
            TestTownPlan();
            string dir = TownGame(Path.Combine(Path.GetTempPath(), "of_town_" + Guid.NewGuid().ToString("N")));
            try { using (GameFileSystem fs = GameFileSystem.Open(dir)) TestTownBuilt(fs); }
            finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
        }

        /// <summary>Lots overlap neither each other nor a street, look at a street, and stay off what is there.</summary>
        private static string TownFaults(TownPlan plan, TownGround ground)
        {
            var seen = new HashSet<int>();
            foreach (TownPlan.Lot l in plan.Lots)
            {
                List<int> cells = l.Cells().ToList();
                if (cells.Count != l.W * l.H) return "a lot over the edge of the map";
                if (cells.Any(c => !seen.Add(c))) return "two lots on one place";
                if (cells.Any(plan.Paved.Contains)) return "a lot on a street";
                if (cells.Any(c => ground.Closed.Contains(c) || ground.Houses.Contains(c) || ground.Bare.Contains(c))) return "a lot where something stands";
                (int x, int y) = new[] { (0, -1), (0, 1), (-1, 0), (1, 0) }[l.Street];
                int cx = l.X + l.W / 2, cy = l.Y + l.H / 2, ahead = (x == 0 ? l.H : l.W) / 2 + 4;
                if (!Enumerable.Range(0, ahead + 1).Any(n => plan.Paved.Contains(TownPlan.Cell(cx + x * n, cy + y * n)))) return "a lot that looks away from its street";
            }
            return "";
        }

        private static void TestTownPlan()
        {
            var style = new BuildingTemplate { Kit = new BuildingKit { Key = "own:x" } };
            var none = new TownGround();
            List<int> NoStreet(string kind, int from, int to) { return new List<int>(); }
            string faults = "";
            var houses = new List<int>();
            for (int size = 0; size < TownWish.Sizes.Length; size++)
                for (int seed = 1; seed <= 40; seed++)
                {
                    var wish = new TownWish { Seed = seed, Size = size, Middle = BuildingGeometry.Tile(60 + seed * 2, 100), Styles = { style } };
                    TownPlan plan = TownPlanner.Make(wish, NoStreet, none);
                    if (TownFaults(plan, none) is string f && f.Length > 0) faults += "size " + size + " seed " + seed + ": " + f + "; ";
                    if (seed == 20) houses.Add(plan.Houses);
                }
            Check(faults.Length == 0 && houses[0] >= 4 && houses[1] > houses[0] && houses[2] > houses[1], "Town: 120 plans have no lot on another, on a street or looking away from it, and a town is bigger than a village ("
                + string.Join(", ", houses) + " houses) " + faults);
            var asked = new TownWish { Seed = 7, Size = 2, Styles = { style } };
            string Told(TownPlan p) { return string.Join(";", p.Lots.Select(l => l.X + "," + l.Y + "," + l.W + "," + l.H)); }
            string first = Told(TownPlanner.Make(asked, NoStreet, none)), again = Told(TownPlanner.Make(asked, NoStreet, none));
            asked.Seed = 8;
            var closed = new TownGround();
            closed.Closed.UnionWith(Enumerable.Range(0, 100 * 100).Where(c => c % 100 < 50));
            TownPlan half = TownPlanner.Make(asked, NoStreet, closed);
            asked.Styles.Clear();
            int nothing = TownPlanner.Make(asked, NoStreet, none).Lots.Count;
            Check(first == again && first != Told(half) && half.Lots.Count > 4 && TownFaults(half, closed) == "" && nothing == 0,
                "Town: a seed always gives the same town, nothing is planned where something stands, and nothing without houses to build with");
        }

        private static void TestTownBuilt(GameFileSystem fs)
        {
            ProtoDatabase db = ProtoDatabase.Load(fs);
            var art = new GameArt(fs);
            var problems = new List<string>();
            BuildingTemplate style = TownStyle().ToStyle(new ArtNames(db, art), problems);
            RuinFragments ruins = RuinFragments.Learn(fs, db, art);
            var streets = new StreetStyles(new RoadTiles(db.TileNames), new SandBlock(db.TileNames));
            Check(style != null && ruins.Fragments.Count == 1 && streets.Kinds().Count > 3, "Town: the test game has a house style, a ruin and streets " + string.Join(", ", problems));
            if (style == null) return;
            List<string> kinds = streets.Kinds();
            var wish = new TownWish { Seed = 3, Size = 1, Ruined = 30, Main = kinds[0], Side = kinds[2], Styles = { style }, Ruins = ruins.Fragments };
            FalloutMap map = FalloutMap.CreateNew("TOWN.MAP", FalloutGame.Fallout2);
            TownGround closed = TownGround.Of(map, 0, db);
            TownPlan plan = TownPlanner.Make(wish, streets.Squares, closed);
            TownBuilder built = TownBuilder.Build(map, 0, db, plan, streets, ruins, wish.Seed);
            int doors = map.Objects[0].Count(o => BuildingTemplate.IsDoor(db, o.Pid));
            bool all = built.Houses == plan.Houses && built.Ruins == plan.Ruins && built.Houses > 5 && built.Ruins > 0;
            Check(TownFaults(plan, closed) == "" && plan.Streets.Count == 3 && all,
                "Town: it has its streets, houses and ruins (" + built.Said + ")");
            Check(doors == built.Houses && built.NoDoor == 0 && built.Windows > 0, "Town: every house has one door, and there are windows (" + doors + ", " + built.Windows + ")");
            var road = new RoadTiles(db.TileNames);
            bool Street(int cell)
            {
                string corners = road.CornersOf((int)(map.Tiles[0][TownPlan.Mirror(cell)] & 0x0FFF)) ?? "";
                return corners.IndexOfAny(new[] { 'R', 'C', 'K' }) >= 0;
            }
            int paved = plan.Paved.Count(Street);
            Check(paved > plan.Paved.Count * 9 / 10, "Town: the streets are where the plan has them (" + paved + " of " + plan.Paved.Count + ")");
            string cut = LockedDoors(map, db, plan);
            Check(cut.Length == 0, "Town: the player can walk from the street to every door" + cut);
            TestTownPanel(fs, db, art, style, ruins);
            TestTownStays(db, style, streets);
            FalloutMap back = FalloutMapIO.ReadBytes(FalloutMapIO.WriteBytes(map, db.SubtypeOf), db.SubtypeOf);
            Check(back.Objects[0].Count == map.Objects[0].Count && back.Objects[0].Select(o => o.Id).Distinct().Count() == back.Objects[0].Count, "Town: the map can be saved, and every object has its own number");
        }

        /// <summary>In the editor: other settings replace the town, one Undo takes it back, and after another edit a new town is a step of its own.</summary>
        private static void TestTownPanel(GameFileSystem fs, ProtoDatabase db, GameArt art, BuildingTemplate style, RuinFragments ruins)
        {
            using (EditorHand hand = EmptyEditor(fs, db, art))
            {
                hand.Set("buildingStyles", new List<BuildingTemplate> { style });
                hand.Set("ruins", ruins);
                hand.Set("tileBlend", TileBlend.Learn(fs, db));
                hand.Set("townHouse", style.Label);
                hand.Call("PickTownStreets");
                int Steps() { return hand.Get<MapHistory>("history").Snapshots().Count; }
                int start = Steps(), empty = hand.Map.Objects[0].Count;
                hand.Call("BuildTown");
                int first = hand.Map.Objects[0].Count, steps = Steps();
                string said = hand.Get<string>("statusMessage");
                var wish = hand.Get<TownWish>("townWish");
                wish.Size = 2;
                hand.Call("BuildTown");
                int second = hand.Map.Objects[0].Count, still = Steps();
                // Save As in between: the name of the map is not part of an Undo step.
                hand.Map.Name = "MYTOWN.MAP";
                hand.Call("BuildTown");
                bool named = hand.Map.Name == "MYTOWN.MAP" && Steps() == still;
                hand.Undo();
                bool back = hand.Map.Objects[0].Count == empty && hand.Map.Tiles[0].All(GroundFill.IsEmpty);
                Check(first > empty && second > first && steps == start + 1 && still == steps && back && named,
                    "Town: in the editor, other settings put another town in its place, and one Undo takes it back (" + said + " " + first + ", " + second + ")");
            }
        }

        /// <summary>Doors that cannot be reached from the first street, as text.</summary>
        private static string LockedDoors(FalloutMap map, ProtoDatabase db, TownPlan plan)
        {
            var walls = new HashSet<int>(map.Objects[0].Where(o => o.ObjectType == ObjectType.Wall).Select(o => o.Tile));
            int start = BuildingGeometry.HexesOf(plan.Streets[0].from).First(h => !walls.Contains(h));
            var seen = new HashSet<int> { start };
            var queue = new Queue<int>(seen);
            while (queue.Count > 0)
                foreach (int n in HexLattice.Disc(queue.Dequeue(), 1)) if (!walls.Contains(n) && seen.Add(n)) queue.Enqueue(n);
            List<int> shut = map.Objects[0].Where(o => BuildingTemplate.IsDoor(db, o.Pid) && !seen.Contains(o.Tile)).Select(o => o.Tile).ToList();
            return shut.Count == 0 ? "" : ": not to " + string.Join(", ", shut);
        }
    }
}
