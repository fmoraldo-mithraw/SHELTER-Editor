using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Builds a planned town on a map: the streets, then the ruins, then the houses with a door and windows.</summary>
    public sealed class TownBuilder
    {
        public int Houses, Ruins, Windows, NoDoor;

        private readonly FalloutMap map;
        private readonly int level;
        private readonly ProtoDatabase db;
        private readonly TownPlan plan;
        private readonly Random random;
        private readonly List<BuildingTemplate> styles;

        private TownBuilder(FalloutMap map, int level, ProtoDatabase db, TownPlan plan, int seed)
        {
            this.map = map; this.level = level; this.db = db; this.plan = plan;
            random = new Random(seed);
            styles = plan.Lots.Where(l => l.Style != null && !l.Style.IsTent).Select(l => l.Style).Distinct().ToList();
        }

        /// <summary>
        /// The cells where no lot may stand: something is there already, the player starts there, or there is no ground while the rest of the map has
        /// some.
        /// </summary>
        public static HashSet<int> Closed(FalloutMap map, int level)
        {
            var closed = new HashSet<int>();
            if (map.EnteringElevation == level && map.EnteringTile >= 0)
                foreach (int h in HexLattice.Disc(map.EnteringTile, 3)) closed.Add(TownPlan.CellOfHex(h));
            if (!map.HasElevation(level)) return closed;
            foreach (MapObject o in map.Objects[level]) if (o.Tile >= 0 && o.Tile < MapConstants.HexCount) closed.Add(TownPlan.CellOfHex(o.Tile));
            uint[] tiles = map.Tiles[level];
            if (tiles.All(GroundFill.IsEmpty)) return closed;
            for (int s = 0; s < tiles.Length; s++) if (GroundFill.IsEmpty(tiles[s])) closed.Add(TownPlan.Mirror(s));
            return closed;
        }

        /// <summary>AfterRuin is called with each ruin that was placed, how far it moved, and the objects that were there before it.</summary>
        public static TownBuilder Build(FalloutMap map, int level, ProtoDatabase db, TownPlan plan, StreetStyles streets, RuinFragments ruins, int seed,
            Action<RuinFragments.Fragment, (int, int), HashSet<MapObject>> afterRuin = null)
        {
            var b = new TownBuilder(map, level, db, plan, seed);
            map.EnsureElevation(level);
            foreach (var s in plan.Streets) streets.Draw(map, level, s.kind, s.from, s.to, b.random);
            foreach (TownPlan.Lot lot in plan.Lots.Where(l => l.Ruin != null))
            {
                var before = new HashSet<MapObject>(map.Objects[level]);
                (int dx, int dy) move = (2 * lot.X - lot.Ruin.Hx0, 2 * lot.Y - lot.Ruin.Hy0);
                if (!ruins.Place(map, level, lot.Ruin, move).Done) continue;
                afterRuin?.Invoke(lot.Ruin, move, before);
                b.Ruins++;
            }
            foreach (TownPlan.Lot lot in plan.Lots.Where(l => l.Style != null)) b.House(lot);
            return b;
        }

        private void House(TownPlan.Lot lot)
        {
            // Walls stand on odd hexes, so a house of n cells is 2n - 1 hexes long.
            int x = 2 * lot.X + 1, y = 2 * lot.Y + 1;
            BuildingEdit h = lot.Style.Stamp(map, level, db, x, y, x + 2 * lot.W - 2, y + 2 * lot.H - 2);
            if (!h.Done) return;
            Houses++;
            if (lot.Style.IsTent) return;
            // The door looks at the street. Many styles have no door for the back; then it goes to a side that people see.
            int[] sides = new[] { lot.Street, BuildingKit.Front, BuildingKit.Right, BuildingKit.Left, BuildingKit.Back }.Distinct().ToArray();
            int door = Array.FindIndex(sides, s => lot.Style.Doors.Any(o => o.Side == s) && Open(lot.Style, h, s, 0.5f, true));
            if (door < 0) NoDoor++;
            foreach (int s in sides.Where(s => lot.Style.Windows.Any(o => o.Side == s)))
                foreach (float at in new[] { 0.25f, 0.75f })
                    if (random.Next(5) < 3 && Open(lot.Style, h, s, at, false)) Windows++;
        }

        /// <summary>Puts a door or a window in a wall, at a part of its length.</summary>
        private bool Open(BuildingTemplate style, BuildingEdit h, int side, float at, bool door)
        {
            int x = side == BuildingKit.Left ? h.X0 : side == BuildingKit.Right ? h.X0 + h.W - 1 : h.X0 + (int)(h.W * at);
            int y = side == BuildingKit.Back ? h.Y0 : side == BuildingKit.Front ? h.Y0 + h.H - 1 : h.Y0 + (int)(h.H * at);
            var order = new[] { style }.Concat(styles.Where(s => s != style)).ToList();
            return BuildingTemplates.AddOpening(map, level, db, order, BuildingGeometry.Tile(x, y), door).Done;
        }

        public string Said
        {
            get
            {
                string Count(int n, string one, string many) { return n + " " + (n == 1 ? one : many); }
                return "Built a town: " + Count(Houses, "house", "houses") + ", " + Count(Ruins, "ruin", "ruins") + " and " + Count(plan.Streets.Count, "street", "streets") + "."
                    + (NoDoor > 0 ? " " + Count(NoDoor, "house has", "houses have") + " no door: use the Door tool." : "");
            }
        }
    }
}
