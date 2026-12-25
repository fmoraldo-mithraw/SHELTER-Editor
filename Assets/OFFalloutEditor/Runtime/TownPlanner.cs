using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// Plans a town as the game's towns are made: a main street from side to side, side streets across it, and houses in rows that look at the
    /// street, with a gap here and there and ruins between them. The same seed gives the same town.
    /// </summary>
    public sealed class TownPlanner
    {
        /// <summary>How far the town goes from its middle, and how many streets it has, by size.</summary>
        private static readonly (int wide, int high, int rows, int columns)[] Shapes = { (22, 15, 1, 0), (30, 28, 1, 2), (42, 38, 2, 2) };
        /// <summary>Cells between streets that run the same way: two rows of houses fit in.</summary>
        private const int RowsApart = 32, ColumnsApart = 34;
        /// <summary>Cells between a house and the sidewalk, and between two houses: the eaves of a roof reach that far out.</summary>
        private const int Yard = 2, Gap = 2;
        /// <summary>Cells at the edge of the map that stay free, and the width of a way without a street.</summary>
        private const int Border = 4, OpenWay = 5;
        /// <summary>The largest ruin that still looks like one lot.</summary>
        private const int MostRuin = 16;
        /// <summary>Cells a street needs, so that a house can stand beside it.</summary>
        private const int ShortestStreet = 10;

        private readonly TownWish wish;
        private readonly Func<string, int, int, List<int>> squares;
        private readonly TownGround ground;
        private readonly Random random;
        private readonly TownPlan plan = new TownPlan();
        private readonly HashSet<int> taken = new HashSet<int>();
        private readonly HashSet<RuinFragments.Fragment> used = new HashSet<RuinFragments.Fragment>();

        private sealed class Road
        {
            public bool Row;
            /// <summary>Cells along it, and the first and last cell across it.</summary>
            public int From, To, Low, High;
        }

        private TownPlanner(TownWish wish, Func<string, int, int, List<int>> squares, TownGround ground)
        {
            this.wish = wish;
            this.squares = squares;
            this.ground = ground;
            random = new Random(wish.Seed);
        }

        /// <summary>
        /// Squares says which squares a street of a kind covers from one square to another. Ground says what is on the map already.
        /// </summary>
        public static TownPlan Make(TownWish wish, Func<string, int, int, List<int>> squares, TownGround ground)
        {
            var p = new TownPlanner(wish, squares, ground);
            List<Road> roads = p.Roads();
            foreach (Road r in roads) foreach (int side in new[] { -1, 1 }) p.Fill(r, side);
            return p.plan;
        }

        private static int Keep(int v) { return Math.Max(Border, Math.Min(TownPlan.Size - 1 - Border, v)); }

        private List<Road> Roads()
        {
            var shape = Shapes[Math.Max(0, Math.Min(Shapes.Length - 1, wish.Size))];
            int middle = TownPlan.CellOfHex(wish.Middle), mx = middle % TownPlan.Size, my = middle / TownPlan.Size;
            var roads = new List<Road>();
            int At(int i, int count, int apart, int mid) { return Keep(mid + (2 * i - count + 1) * apart / 2 + (count > 1 ? random.Next(-2, 3) : 0)); }
            for (int i = 0; i < shape.rows; i++)
                roads.Add(Pave(true, At(i, shape.rows, RowsApart, my), mx - shape.wide - random.Next(4), mx + shape.wide + random.Next(4)));
            for (int i = 0; i < shape.columns; i++)
            {
                int at = At(i, shape.columns, ColumnsApart, mx), from = my - shape.high - random.Next(4), to = my + shape.high + random.Next(4);
                // In a small town a side street may end at the main street.
                if (shape.rows == 1 && random.Next(3) == 0) { if (random.Next(2) == 0) from = my; else to = my; }
                roads.Add(Pave(false, at, from, to));
            }
            roads.RemoveAll(r => r == null);
            return roads;
        }

        /// <summary>One street with its sidewalks, or the open way in its place. Null when there is not enough ground for it.</summary>
        private Road Pave(bool row, int across, int from, int to)
        {
            string kind = row ? wish.Main : wish.Side;
            if (!Shorten(row, across, Keep(from), Keep(to), kind, out from, out to)) return null;
            if (kind.Length > 0) plan.Streets.Add((kind, TownPlan.Mirror(At(row, from, across)), TownPlan.Mirror(At(row, to, across))));
            List<int> cells = Cells(row, across, from, to, ref kind);
            plan.Paved.UnionWith(cells);
            IEnumerable<int> crossing = cells.Select(c => row ? c / TownPlan.Size : c % TownPlan.Size);
            return new Road { Row = row, From = from, To = to, Low = crossing.Min(), High = crossing.Max() };
        }

        private static int At(bool row, int along, int across) { return row ? TownPlan.Cell(along, across) : TownPlan.Cell(across, along); }

        /// <summary>What a street covers. A kind the game does not have becomes an open way.</summary>
        private List<int> Cells(bool row, int across, int from, int to, ref string kind)
        {
            if (kind.Length > 0)
            {
                List<int> paved = squares(kind, TownPlan.Mirror(At(row, from, across)), TownPlan.Mirror(At(row, to, across))).Select(TownPlan.Mirror).ToList();
                if (paved.Count > 0) return paved;
                kind = "";
            }
            IEnumerable<int> wide = Enumerable.Range(across - OpenWay / 2, OpenWay);
            return wide.SelectMany(c => Enumerable.Range(from, to - from + 1).Select(a => At(row, a, c))).ToList();
        }

        /// <summary>The longest part of a street with ground under all of its width and no house in the way. False when that is too short.</summary>
        private bool Shorten(bool row, int across, int from, int to, string kind, out int first, out int last)
        {
            IEnumerable<int> gaps = Cells(row, across, from, to, ref kind).Where(c => ground.Bare.Contains(c) || ground.Houses.Contains(c));
            var bare = new HashSet<int>(gaps.Select(c => row ? c % TownPlan.Size : c / TownPlan.Size));
            first = last = from;
            int most = 0;
            for (int a = from, run = 0; a <= to; a++)
            {
                run = bare.Contains(a) ? 0 : run + 1;
                if (run > most) { most = run; first = a - run + 1; last = a; }
            }
            return most >= ShortestStreet;
        }

        /// <summary>Goes along one side of a street and puts lots there, one after the other.</summary>
        private void Fill(Road road, int side)
        {
            for (int at = road.From; at < road.To;)
            {
                if (random.Next(100) >= wish.Full) { at += random.Next(5, 9); continue; }
                TownPlan.Lot lot = Next(road.Row);
                if (lot == null) return;
                int along = road.Row ? lot.W : lot.H, deep = road.Row ? lot.H : lot.W;
                int across = side < 0 ? road.Low - Yard - deep : road.High + 1 + Yard;
                // At a corner or beside something that stands there, the lot moves on until it fits.
                int tries = 0;
                do { (lot.X, lot.Y) = road.Row ? (at + tries, across) : (across, at + tries); } while (!Free(lot) && ++tries < along);
                if (tries >= along) { at += along; continue; }
                // Its middle would lie past the end of the street.
                if (at + tries + along / 2 > road.To) return;
                lot.Street = road.Row ? side < 0 ? BuildingKit.Front : BuildingKit.Back : side < 0 ? BuildingKit.Right : BuildingKit.Left;
                plan.Lots.Add(lot);
                taken.UnionWith(lot.Cells(Gap));
                if (lot.Ruin != null) used.Add(lot.Ruin);
                at += tries + along + Gap + random.Next(3);
            }
        }

        private bool Free(TownPlan.Lot lot)
        {
            if (lot.X < Border || lot.Y < Border || lot.X + lot.W > TownPlan.Size - Border || lot.Y + lot.H > TownPlan.Size - Border) return false;
            if (lot.Cells().Any(c => taken.Contains(c) || ground.Closed.Contains(c) || ground.Bare.Contains(c))) return false;
            // The eaves of a new roof must not reach over a house that stands there.
            return !lot.Cells(1).Any(plan.Paved.Contains) && !lot.Cells(Gap).Any(ground.Houses.Contains);
        }

        /// <summary>The next house or ruin, with its size but without a place. Null when there is nothing to build with.</summary>
        private TownPlan.Lot Next(bool row)
        {
            RuinFragments.Fragment ruin = random.Next(100) < wish.Ruined || wish.Styles.Count == 0 ? NextRuin() : null;
            if (ruin != null) return new TownPlan.Lot { Ruin = ruin, W = (ruin.Hx1 - ruin.Hx0) / 2 + 1, H = (ruin.Hy1 - ruin.Hy0) / 2 + 1 };
            if (wish.Styles.Count == 0) return null;
            BuildingTemplate style = wish.Styles[wish.Styles.Count > 1 && random.Next(3) == 0 ? random.Next(1, wish.Styles.Count) : 0];
            if (style.IsTent) return new TownPlan.Lot { Style = style, W = style.W / 2 + 1, H = style.H / 2 + 1 };
            // Now and then a big one: a shop, a bar or a hall.
            bool big = random.Next(6) == 0;
            int along = big ? random.Next(11, 15) : random.Next(6, 11), deep = big ? random.Next(8, 11) : random.Next(6, 9);
            return new TownPlan.Lot { Style = style, W = row ? along : deep, H = row ? deep : along };
        }

        private RuinFragments.Fragment NextRuin()
        {
            List<RuinFragments.Fragment> fit = wish.Ruins.Where(r => r.Hx1 - r.Hx0 < 2 * MostRuin && r.Hy1 - r.Hy0 < 2 * MostRuin).ToList();
            if (fit.Count == 0) return null;
            if (fit.All(used.Contains)) used.Clear();
            fit = fit.Where(r => !used.Contains(r)).ToList();
            return fit[random.Next(fit.Count)];
        }
    }
}
