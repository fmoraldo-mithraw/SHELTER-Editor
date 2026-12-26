using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>A door that stands in a fence on the game's maps: how wide the opening is there, and on which hex of it the door stands.</summary>
    public sealed class FenceDoor
    {
        /// <summary>The widest opening that is still taken for a gate.</summary>
        private const int Widest = 5;

        public int Pid;
        /// <summary>In a side along a row; else in one along a column.</summary>
        public bool Row;
        public int Length = 1, At, Uses;

        /// <summary>The openings of a fence round this door, or null when it does not stand in one.</summary>
        public static FenceDoor Read(int hex, int pid, HashSet<int> fence)
        {
            foreach (bool row in new[] { true, false })
            {
                int before = Reach(hex, row, -1, fence), after = Reach(hex, row, 1, fence);
                if (before > 0 && after > 0 && before + after - 1 <= Widest) return new FenceDoor { Pid = pid, Row = row, At = before - 1,
                    Length = before + after - 1 };
            }
            return null;
        }

        /// <summary>How many hexes it is to the fence, or 0 when there is none close by. A side along a row can lie one hex higher or lower.</summary>
        private static int Reach(int hex, bool row, int way, HashSet<int> fence)
        {
            int hx = BuildingGeometry.Hx(hex), hy = BuildingGeometry.Hy(hex);
            for (int far = 1; far <= Widest; far++)
                for (int off = row ? -1 : 0; off <= (row ? 1 : 0); off++)
                {
                    int x = row ? hx + way * far : hx, y = row ? hy + off : hy + way * far;
                    if (BuildingGeometry.Inside(x, y) && fence.Contains(BuildingGeometry.Tile(x, y))) return far;
                }
            return 0;
        }

        /// <summary>Counts the same door in the same opening once, the most used first.</summary>
        public static List<FenceDoor> Count(IEnumerable<FenceDoor> seen)
        {
            return seen.GroupBy(d => (d.Pid, d.Row, d.Length, d.At)).Select(g => { FenceDoor d = g.First(); d.Uses = g.Count(); return d; })
                .OrderByDescending(d => d.Uses).ThenBy(d => d.Pid).ToList();
        }

        /// <summary>A door the user picked, in the middle of an opening.</summary>
        public static FenceDoor InMiddle(int pid, int length) { return new FenceDoor { Pid = pid, Length = length, At = length / 2 }; }
    }
}
