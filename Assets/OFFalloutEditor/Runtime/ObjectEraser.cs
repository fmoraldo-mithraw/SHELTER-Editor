using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// The Erase objects tool: a round brush that takes only what can be seen. A layer that is hidden is safe, and the things the
    /// game never draws go only while their Show switch is on. The rule is from the eraser of M.U.C.K.
    /// </summary>
    public sealed class ObjectEraser
    {
        public const int MaxSize = 10;
        private const int ScrollBlockerPid = 0x0500000C;
        public int Size = 2;
        public bool Walls = true, Things = true, Critters = true, ScrollBlockers, WallBlockers, ExitGrids;

        public void Resize(int by) { Size = Math.Max(1, Math.Min(MaxSize, Size + by)); }

        /// <summary>Size 1 is the hex under the mouse, and each size more is one more ring.</summary>
        public HashSet<int> Reach(int hex) { return HexLattice.Disc(hex, Size - 1); }

        public bool Takes(MapObject o, ProtoDatabase db)
        {
            if (o.Pid == ScrollBlockerPid) return ScrollBlockers;
            if (PidUtil.IsExitGrid(o.Pid)) return ExitGrids;
            if (BuildingTemplate.IsBlocker(db, o.Pid)) return WallBlockers;
            return o.ObjectType == ObjectType.Wall ? Walls : o.ObjectType == ObjectType.Critter ? Critters : Things;
        }

        public List<MapObject> Under(FalloutMap map, int elevation, ICollection<int> hexes, ProtoDatabase db)
        {
            return map.Objects[elevation].Where(o => hexes.Contains(o.Tile) && Takes(o, db)).ToList();
        }

        /// <summary>What stays, for the line under the tool. Empty when everything that stands on the map goes.</summary>
        public string Spares()
        {
            var safe = new List<string>();
            if (!Walls) safe.Add("walls");
            if (!Things) safe.Add("objects");
            if (!Critters) safe.Add("critters");
            return string.Join(", ", safe);
        }
    }
}
