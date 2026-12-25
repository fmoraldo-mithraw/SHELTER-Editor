using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>What is on a map before a town is built on it, in cells as TownPlan counts them.</summary>
    public sealed class TownGround
    {
        /// <summary>A place inside walls that is larger is not a house, but the land itself, as between the cliffs of a valley.</summary>
        private const int LargestHouse = 900;

        /// <summary>Something stands here, or the player starts here.</summary>
        public readonly HashSet<int> Closed = new HashSet<int>();
        /// <summary>Walls, roofs and the rooms inside. New houses keep a distance.</summary>
        public readonly HashSet<int> Houses = new HashSet<int>();
        /// <summary>There is no floor, while the rest of the map has some.</summary>
        public readonly HashSet<int> Bare = new HashSet<int>();

        public static TownGround Of(FalloutMap map, int level, ProtoDatabase db)
        {
            var g = new TownGround();
            if (map.EnteringElevation == level && map.EnteringTile >= 0)
                foreach (int h in HexLattice.Disc(map.EnteringTile, 3)) g.Closed.Add(TownPlan.CellOfHex(h));
            if (!map.HasElevation(level)) return g;
            var walls = new HashSet<int>();
            foreach (MapObject o in map.Objects[level].Where(o => o.Tile >= 0 && o.Tile < MapConstants.HexCount))
            {
                int cell = TownPlan.CellOfHex(o.Tile);
                g.Closed.Add(cell);
                if (o.ObjectType == ObjectType.Wall || db != null && BuildingTemplate.IsDoor(db, o.Pid)) walls.Add(cell);
            }
            g.Houses.UnionWith(walls);
            g.Houses.UnionWith(Rooms(walls));
            uint[] tiles = map.Tiles[level];
            bool ground = !tiles.All(GroundFill.IsEmpty);
            for (int s = 0; s < tiles.Length; s++)
            {
                if ((tiles[s] >> 16 & 0x0FFF) > MapConstants.NoTile) g.Houses.Add(TownPlan.Mirror(s));
                if (ground && GroundFill.IsEmpty(tiles[s])) g.Bare.Add(TownPlan.Mirror(s));
            }
            return g;
        }

        /// <summary>The cells that walls and doors close in, as long as they are no more than a house has.</summary>
        private static IEnumerable<int> Rooms(HashSet<int> walls)
        {
            var seen = new HashSet<int>(walls);
            for (int start = 0; start < TownPlan.Size * TownPlan.Size; start++)
            {
                if (!seen.Add(start)) continue;
                var room = new List<int> { start };
                bool open = false;
                for (int i = 0; i < room.Count; i++)
                {
                    int x = room[i] % TownPlan.Size, y = room[i] / TownPlan.Size;
                    open |= x == 0 || y == 0 || x == TownPlan.Size - 1 || y == TownPlan.Size - 1;
                    foreach (var (nx, ny) in new[] { (x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1) })
                        if (TownPlan.Inside(nx, ny) && seen.Add(TownPlan.Cell(nx, ny))) room.Add(TownPlan.Cell(nx, ny));
                }
                if (!open && room.Count <= LargestHouse) foreach (int c in room) yield return c;
            }
        }
    }
}
