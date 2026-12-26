using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// One kind of fence, as the game's maps use it: which piece stands on a hex, by where the fence goes on from there. What the
    /// next hexes look like and the piece before it count too, so pieces that take turns do so here as well.
    /// </summary>
    public sealed class FenceStyle
    {
        /// <summary>A hex of the fence without a piece of its own: the picture of the piece beside it covers it.</summary>
        public const int Nothing = 0;
        /// <summary>The six ways out of a hex, as bits in the order of HexLattice.Offsets.</summary>
        public const int East = 1, SouthEast = 2, SouthWest = 4, West = 8, NorthWest = 16, NorthEast = 32;
        /// <summary>Where the piece before this one stands. All of them lie further to the left, so pieces are chosen from left to right.</summary>
        private static readonly int[] Before = { 4, 3, 2 };

        public string Label = "";
        /// <summary>How many pieces of it stand on the maps.</summary>
        public int Uses;
        /// <summary>The piece used most in a straight stretch, for the picture of the style.</summary>
        public int Sample;
        public HashSet<int> Pieces = new HashSet<int>();
        /// <summary>The doors that stand in it on the maps.</summary>
        public List<FenceDoor> Doors = new List<FenceDoor>();
        /// <summary>For each place in a fence, how often each piece stands there. The most exact places also hold the piece before.</summary>
        public Dictionary<string, Dictionary<int, int>> Seen = new Dictionary<string, Dictionary<int, int>>();

        /// <summary>The ways a fence goes on from a hex.</summary>
        public static int Arms(int hex, HashSet<int> fence)
        {
            int arms = 0;
            for (int i = 0; i < 6; i++)
            {
                int n = HexLattice.Step(hex, HexLattice.Offsets[i]);
                if (n >= 0 && fence.Contains(n)) arms |= 1 << i;
            }
            return arms;
        }

        /// <summary>The names of a place, most exact first.</summary>
        private static string[] Places(int hex, HashSet<int> fence, Func<int, int> pieceAt)
        {
            int arms = Arms(hex, fence);
            string around = arms + ":" + string.Join(",", Enumerable.Range(0, 6).Where(i => (arms & 1 << i) != 0)
                .Select(i => Arms(HexLattice.Step(hex, HexLattice.Offsets[i]), fence)));
            int before = Before.FirstOrDefault(i => (arms & 1 << i) != 0);
            string last = before == 0 ? "-" : pieceAt(HexLattice.Step(hex, HexLattice.Offsets[before])).ToString();
            return new[] { around + "|" + last, around, arms.ToString() };
        }

        /// <summary>Learns from one hex of a fence on a map.</summary>
        public void Learn(int hex, HashSet<int> fence, Func<int, int> pieceAt)
        {
            int piece = pieceAt(hex);
            foreach (string place in Places(hex, fence, pieceAt))
            {
                if (!Seen.TryGetValue(place, out Dictionary<int, int> votes)) Seen[place] = votes = new Dictionary<int, int>();
                votes[piece] = votes.TryGetValue(piece, out int n) ? n + 1 : 1;
            }
            if (piece == Nothing) return;
            Pieces.Add(piece);
            Uses++;
        }

        public bool Knows(int arms) { return Seen.ContainsKey(arms.ToString()); }

        /// <summary>True when the game's maps have a straight stretch of it both ways, so that a box can be drawn.</summary>
        public bool GoesBothWays { get { return Knows(NorthWest | SouthEast) && (Knows(West | NorthEast) || Knows(SouthWest | East)); } }

        /// <summary>The piece for a hex, or Nothing. A place that no map has gets the piece of the place most like it.</summary>
        public int Pick(int hex, HashSet<int> fence, Func<int, int> pieceAt)
        {
            foreach (string place in Places(hex, fence, pieceAt))
                if (Seen.TryGetValue(place, out Dictionary<int, int> votes)) return Most(votes);
            int arms = Arms(hex, fence);
            string near = Seen.Where(s => s.Key.IndexOf(':') < 0 && Most(s.Value) != Nothing)
                .OrderBy(s => Bits(int.Parse(s.Key) ^ arms)).ThenByDescending(s => s.Value.Values.Sum()).ThenBy(s => s.Key, StringComparer.Ordinal)
                .Select(s => s.Key).FirstOrDefault();
            return near == null ? Sample : Most(Seen[near]);
        }

        /// <summary>Called when all maps are read.</summary>
        public void Finish()
        {
            foreach (int arms in new[] { NorthWest | SouthEast, West | NorthEast, SouthWest | East })
                if (Seen.TryGetValue(arms.ToString(), out Dictionary<int, int> votes) && Most(votes) != Nothing) { Sample = Most(votes); return; }
            Sample = Pieces.FirstOrDefault();
        }

        private static int Most(Dictionary<int, int> votes) { return votes.OrderByDescending(v => v.Value).ThenBy(v => v.Key).First().Key; }

        private static int Bits(int n)
        {
            int count = 0;
            for (; n != 0; n &= n - 1) count++;
            return count;
        }
    }
}
