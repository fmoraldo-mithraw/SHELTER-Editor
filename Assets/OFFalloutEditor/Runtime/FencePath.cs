using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    public enum FenceGate { None, Back, Front, Left, Right }

    /// <summary>
    /// The hexes of a fence. A side along a column is straight; a side along a row goes to the right and to the upper right in turn,
    /// and may begin with either. The hexes of a box touch each other all the way round.
    /// </summary>
    public sealed class FencePath
    {
        /// <summary>Hexes from corner to corner, at least: with less there is no room inside.</summary>
        public const int SmallestSide = 3;
        public const int NarrowestGate = 2, WidestGate = 10;

        public readonly List<int> Hexes = new List<int>();
        /// <summary>The hexes of the gate. They stay free.</summary>
        public readonly List<int> Gate = new List<int>();
        public readonly List<int> Corners = new List<int>();
        /// <summary>Hexes along the row and along the column, corners too.</summary>
        public int Wide, Deep;

        /// <summary>A box with these two corners. Null when it is too small or leaves the map.</summary>
        public static FencePath Box(int a, int b, bool upFirst = true, int wider = 0, FenceGate gate = FenceGate.None, int gateWidth = 3)
        {
            if (a < 0 || b < 0) return null;
            int ax = BuildingGeometry.Hx(a), ay = BuildingGeometry.Hy(a), bx = BuildingGeometry.Hx(b), by = BuildingGeometry.Hy(b);
            int x0 = Math.Min(ax, bx), x1 = Math.Max(ax, bx) + wider, y0 = Math.Min(ay, by), y1 = Math.Max(ay, by);
            if (x1 - x0 < SmallestSide || y1 - y0 < SmallestSide) return null;
            // From an odd column the same row number goes up first, from an even one it goes to the right first.
            int Off(int x) { return ((x - x0) & 1) == 0 || (x0 & 1) == 1 == upFirst ? 0 : upFirst ? -1 : 1; }
            var back = Enumerable.Range(x0, x1 - x0 + 1).Select(x => (x, y0 + Off(x))).ToList();
            var front = back.Select(c => (c.x, c.Item2 + y1 - y0)).ToList();
            var left = Enumerable.Range(y0, y1 - y0 + 1).Select(y => (x0, y)).ToList();
            var right = left.Select(c => (x1, c.y + Off(x1))).ToList();
            var all = back.Concat(front).Concat(left).Concat(right).Distinct().ToList();
            if (all.Any(c => !BuildingGeometry.Inside(c.Item1, c.Item2))) return null;

            var path = new FencePath { Wide = x1 - x0 + 1, Deep = y1 - y0 + 1 };
            var side = gate == FenceGate.Back ? back : gate == FenceGate.Front ? front : gate == FenceGate.Left ? left : right;
            // A piece stays on both sides of the gate, beside the corner.
            int open = gate == FenceGate.None ? 0 : Math.Min(Math.Max(NarrowestGate, gateWidth), side.Count - 4);
            var free = open < NarrowestGate ? new HashSet<(int, int)>() : new HashSet<(int, int)>(side.Skip((side.Count - open) / 2).Take(open));
            foreach (var c in all) (free.Contains(c) ? path.Gate : path.Hexes).Add(BuildingGeometry.Tile(c.Item1, c.Item2));
            var corners = new[] { back[0], back[back.Count - 1], front[0], front[front.Count - 1] };
            path.Corners.AddRange(corners.Select(c => BuildingGeometry.Tile(c.Item1, c.Item2)));
            return path;
        }

        /// <summary>The box whose corners the style has pieces for. It may be one hex wider than the drag.</summary>
        public static FencePath BestBox(int a, int b, FenceStyle style, FenceGate gate, int gateWidth)
        {
            FencePath best = null;
            int most = -1;
            foreach (int wider in new[] { 0, 1 })
                foreach (bool upFirst in new[] { true, false })
                {
                    FencePath path = Box(a, b, upFirst, wider, gate, gateWidth);
                    if (path == null) continue;
                    var fence = new HashSet<int>(path.Hexes);
                    int known = style == null ? 0 : path.Corners.Count(c => style.Knows(FenceStyle.Arms(c, fence)));
                    if (known > most) { most = known; best = path; }
                }
            return best;
        }

        /// <summary>One straight fence along a row or a column, whichever the drag is longer in.</summary>
        public static FencePath Line(int a, int b)
        {
            if (a < 0 || b < 0 || a == b) return null;
            int ax = BuildingGeometry.Hx(a), ay = BuildingGeometry.Hy(a), bx = BuildingGeometry.Hx(b), by = BuildingGeometry.Hy(b);
            bool row = Math.Abs(bx - ax) >= Math.Abs(by - ay);
            int from = row ? Math.Min(ax, bx) : Math.Min(ay, by), to = row ? Math.Max(ax, bx) : Math.Max(ay, by);
            var path = new FencePath { Wide = row ? to - from + 1 : 1, Deep = row ? 1 : to - from + 1 };
            for (int i = from; i <= to; i++) path.Hexes.Add(row ? BuildingGeometry.Tile(i, ay) : BuildingGeometry.Tile(ax, i));
            return path;
        }
    }
}
