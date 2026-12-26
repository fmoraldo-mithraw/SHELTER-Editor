using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>
    /// What a drag of the Fence tool puts on the map: a piece for every hex, and new pieces where the fence meets one that stands
    /// there. A hex with another wall stays as it is, so a fence can end at a house.
    /// </summary>
    public sealed class FencePlan
    {
        /// <summary>Two hexes on along a column, and along a row. In a row the hex between is one of two.</summary>
        private static readonly Vector2Int DownTwo = new Vector2Int(32, 24), RightTwo = new Vector2Int(48, -12);

        public readonly FencePath Path;
        /// <summary>Hex and prototype of every piece to lay. A hex whose picture comes from the piece beside it is in Bare.</summary>
        public readonly List<(int hex, int pid)> Pieces = new List<(int, int)>();
        public readonly List<int> Bare = new List<int>();
        /// <summary>The door in the gate and its hex, or a hex of -1.</summary>
        public (int hex, int pid) Door = (-1, 0);
        /// <summary>Hexes of the path that hold another wall already.</summary>
        public int Walled;

        private FencePlan(FencePath path) { Path = path; }

        /// <summary>A fence of a style of the game.</summary>
        public static FencePlan Of(FalloutMap map, int elevation, ProtoDatabase db, FencePath path, FenceStyle style)
        {
            var plan = new FencePlan(path);
            HashSet<int> solid = Solid(map, elevation, db);
            var there = new Dictionary<int, int>();
            var walls = new HashSet<int>();
            foreach (MapObject o in map.HasElevation(elevation) ? map.Objects[elevation] : new List<MapObject>())
            {
                if (o == null || o.Tile < 0 || o.ObjectType != ObjectType.Wall) continue;
                if (style.Pieces.Contains(o.Pid)) there[o.Tile] = o.Pid; else walls.Add(o.Tile);
            }
            // The gate also opens a fence of this style that runs there.
            foreach (int hex in path.Gate) there.Remove(hex);
            HashSet<int> old = WithGaps(there.Keys, solid), fence = new HashSet<int>(old);
            fence.ExceptWith(path.Gate);
            var fresh = path.Hexes.Where(h => !walls.Contains(h)).ToList();
            plan.Walled = path.Hexes.Count - fresh.Count;
            fence.UnionWith(fresh);
            var change = new HashSet<int>(fresh);
            // A standing piece where the new fence ends on it becomes a corner.
            foreach (int hex in fresh.Concat(path.Gate).SelectMany(HexLattice.Ring1))
                if (there.ContainsKey(hex) && FenceStyle.Arms(hex, old) != FenceStyle.Arms(hex, fence)) change.Add(hex);
            int At(int hex) { return there.TryGetValue(hex, out int pid) ? pid : FenceStyle.Nothing; }
            foreach (int hex in change.OrderBy(Left).ThenBy(h => h))
            {
                int pid = style.Pick(hex, fence, At);
                if (pid == FenceStyle.Nothing) { there.Remove(hex); plan.Bare.Add(hex); }
                else { there[hex] = pid; plan.Pieces.Add((hex, pid)); }
            }
            return plan;
        }

        /// <summary>One object again and again along the path, such as sandbags, barrels or stones.</summary>
        public static FencePlan Row(FalloutMap map, int elevation, FencePath path, ProtoInfo piece, int every)
        {
            var plan = new FencePlan(path);
            var walls = new HashSet<int>(map.HasElevation(elevation)
                ? map.Objects[elevation].Where(o => o != null && o.ObjectType == ObjectType.Wall).Select(o => o.Tile) : new int[0]);
            var left = new HashSet<int>(path.Hexes);
            // Round the box from hex to hex, so that the distance is the same on every side.
            int at = path.Hexes.Count == 0 ? -1 : path.Hexes.FirstOrDefault(h => HexLattice.Ring1(h).Count(left.Contains) == 1);
            if (at == 0) at = path.Hexes[0];
            for (int n = 0; left.Count > 0; n++)
            {
                left.Remove(at);
                if (walls.Contains(at)) plan.Walled++;
                else if (n % Math.Max(1, every) == 0) plan.Pieces.Add((at, piece.Pid));
                int next = HexLattice.Ring1(at).Where(left.Contains).DefaultIfEmpty(-1).First();
                at = next >= 0 ? next : left.Count == 0 ? -1 : left.First();
            }
            return plan;
        }

        /// <summary>Hangs a door in the gate. False when there is no gate.</summary>
        public bool Hang(FenceDoor door)
        {
            if (door == null || Path.Gate.Count == 0) return false;
            // A short side has a narrower gate than the door asked for.
            Door = (Path.Gate[Math.Min(door.At, Path.Gate.Count - 1)], door.Pid);
            return true;
        }

        private static float Left(int hex)
        {
            MapScenePainter.HexCenter(hex, out float x, out _);
            return x;
        }

        /// <summary>Hexes with a wall or a blocker.</summary>
        public static HashSet<int> Solid(FalloutMap map, int elevation, ProtoDatabase db)
        {
            if (!map.HasElevation(elevation)) return new HashSet<int>();
            return new HashSet<int>(map.Objects[elevation].Where(o => o != null && o.Tile >= 0
                && (o.ObjectType == ObjectType.Wall || BuildingTemplate.IsBlocker(db, o.Pid))).Select(o => o.Tile));
        }

        /// <summary>The hexes where a fence can go on from a hex, with one hex between or none.</summary>
        internal static IEnumerable<int> Next(int hex)
        {
            foreach (Vector2Int by in new[] { HexLattice.Offsets[0], HexLattice.Offsets[1], HexLattice.Offsets[5], DownTwo, RightTwo })
            {
                int n = HexLattice.Step(hex, by);
                if (n >= 0) yield return n;
            }
        }

        /// <summary>The hexes of the pieces, and the single hexes between them that a wide picture covers.</summary>
        internal static HashSet<int> WithGaps(IEnumerable<int> pieces, HashSet<int> solid)
        {
            var own = new HashSet<int>(pieces);
            var fence = new HashSet<int>(own);
            foreach (int hex in own)
            {
                int down = HexLattice.Step(hex, HexLattice.Offsets[1]);
                int right = HexLattice.Step(hex, HexLattice.Offsets[0]), up = HexLattice.Step(hex, HexLattice.Offsets[5]);
                if (down >= 0 && !own.Contains(down) && own.Contains(HexLattice.Step(hex, DownTwo))) fence.Add(down);
                if (right < 0 || up < 0 || own.Contains(right) || own.Contains(up) || !own.Contains(HexLattice.Step(hex, RightTwo))) continue;
                bool upper = solid.Contains(up) != solid.Contains(right) ? solid.Contains(up) : (BuildingGeometry.Hx(hex) & 1) == 1;
                fence.Add(upper ? up : right);
            }
            return fence;
        }
    }
}
