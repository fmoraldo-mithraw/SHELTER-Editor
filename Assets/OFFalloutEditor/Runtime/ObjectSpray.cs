using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// The Spray tool: a drag scatters plants, stones, rubbish or animals round the mouse. It never puts two things on one hex,
    /// and keeps the start, doors, exits and people free. The idea is from the spray of M.U.C.K. and the FOnline mapper.
    /// </summary>
    public sealed class ObjectSpray
    {
        public const int MaxSpread = 15, MaxCount = 10;
        /// <summary>How far from the mouse, in hexes, and how many things at once.</summary>
        public int Spread = 4, Count = 3;
        public bool OnlyFloor = true, TurnCritters = true;
        /// <summary>What this drag has put down so far.</summary>
        public int Placed { get; private set; }

        private HashSet<int> taken;
        private int last = -1;

        /// <summary>Loose things only: a wall, a door or a ladder has its own place.</summary>
        public static bool Takes(ProtoInfo p, ProtoDatabase db)
        {
            if (p == null) return false;
            int type = PidUtil.TypeOf(p.Pid);
            if (type == (int)ObjectType.Item || type == (int)ObjectType.Critter) return true;
            return type == (int)ObjectType.Scenery && (p.Subtype ?? 5) == 5 && !BuildingTemplate.IsBlocker(db, p.Pid);
        }

        public void Resize(int by) { Spread = Math.Max(1, Math.Min(MaxSpread, Spread + by)); }
        public void Recount(int by) { Count = Math.Max(1, Math.Min(MaxCount, Count + by)); }

        /// <summary>A new drag. Looks once at what is on the level.</summary>
        public void Begin(FalloutMap map, int elevation, ProtoDatabase db)
        {
            Placed = 0;
            last = -1;
            taken = new HashSet<int>(map.Objects[elevation].Where(o => o.Tile >= 0).Select(o => o.Tile));
            var ground = new BlockerGround(map, elevation, db);
            taken.UnionWith(ground.Blocked);
            // The hexes round a door, an exit or a person stay free too, so nobody is walled in.
            foreach (int target in ground.Targets) taken.UnionWith(HexLattice.Disc(target, 1));
        }

        /// <summary>True when the mouse has gone far enough for the next handful.</summary>
        public bool Due(int hex)
        {
            if (hex < 0) return false;
            return last < 0 || HexLattice.Steps(last, hex) >= Math.Max(2, Spread / 2);
        }

        /// <summary>
        /// Puts a handful round a hex. "place" puts one thing on the map and returns every hex it takes, its blockers included,
        /// or null when it could not.
        /// </summary>
        public int Dab(FalloutMap map, int elevation, int middle, IList<ProtoInfo> pieces, Random random, Func<ProtoInfo, int, int, IEnumerable<int>> place)
        {
            if (taken == null || middle < 0 || pieces.Count == 0) return 0;
            last = middle;
            List<int> free = HexLattice.Disc(middle, Spread).Where(h => !taken.Contains(h) && (!OnlyFloor || HasFloor(map, elevation, h))).ToList();
            int put = 0;
            while (free.Count > 0 && put < Count)
            {
                int at = random.Next(free.Count), hex = free[at];
                free[at] = free[free.Count - 1];
                free.RemoveAt(free.Count - 1);
                if (taken.Contains(hex)) continue;
                ProtoInfo piece = pieces[random.Next(pieces.Count)];
                int turn = TurnCritters && PidUtil.TypeOf(piece.Pid) == (int)ObjectType.Critter ? random.Next(6) : 0;
                IEnumerable<int> covers = place(piece, hex, turn);
                if (covers == null) break;
                taken.Add(hex);
                taken.UnionWith(covers);
                put++;
            }
            Placed += put;
            return put;
        }

        public static bool HasFloor(FalloutMap map, int elevation, int hex)
        {
            return map.HasElevation(elevation) && !GroundFill.IsEmpty(map.Tiles[elevation][HexShift.SquareOf(hex)]);
        }
    }
}
