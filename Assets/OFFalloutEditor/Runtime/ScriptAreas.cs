using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// The script areas of a map (spatial scripts in the game's words): a middle hex and how far it reaches. The game runs the script at every
    /// step that somebody takes inside. They are not objects, so nothing of them shows in the game.
    /// </summary>
    public static class ScriptAreas
    {
        public const int MostReach = 50;

        public static IEnumerable<MapScriptRecord> On(FalloutMap map, int level)
        {
            return map.Scripts[(int)ScriptType.Spatial].Where(z => LevelOf(z) == level);
        }

        public static int HexOf(MapScriptRecord z) { return z.BuiltTile & 0x03FFFFFF; }
        public static int LevelOf(MapScriptRecord z) { return (int)((uint)z.BuiltTile >> 29); }

        /// <summary>The area with this number; an Undo makes all of them anew, so they are found by it.</summary>
        public static MapScriptRecord Find(FalloutMap map, int sid) { return map.Scripts[(int)ScriptType.Spatial].Find(z => z.Sid == sid); }

        /// <summary>A new area. It has no script yet: that is an error until it gets one.</summary>
        public static MapScriptRecord Add(FalloutMap map, int hex, int level, int reach)
        {
            List<MapScriptRecord> all = map.Scripts[(int)ScriptType.Spatial];
            var used = new HashSet<int>(all.Select(z => PidUtil.Low24(z.Sid)));
            int number = 0;
            while (used.Contains(number)) number++;
            var made = new MapScriptRecord
            {
                Sid = (int)ScriptType.Spatial << 24 | number, Index = -1, BuiltTile = PidUtil.PackBuiltTile(hex, level, 0), Radius = Clamp(reach)
            };
            all.Add(made);
            return made;
        }

        public static void Move(MapScriptRecord z, int hex, int level) { z.BuiltTile = PidUtil.PackBuiltTile(hex, level, z.BuiltTile >> 26 & 7); }
        /// <summary>Gives an area another script. Its room for local variables was that of the old one, so the game makes new room.</summary>
        public static void SetScript(MapScriptRecord z, int line)
        {
            if (z.Index == line) return;
            z.Index = line;
            NewRoom(z);
        }

        /// <summary>Lets the game make new room for the local variables of an area. False when it would do that already.</summary>
        public static bool NewRoom(MapScriptRecord z)
        {
            if (z.LocalVarsOffset == -1 && z.LocalVarsCount == 0) return false;
            z.LocalVarsOffset = -1;
            z.LocalVarsCount = 0;
            return true;
        }

        public static void Remove(FalloutMap map, MapScriptRecord z) { map.Scripts[(int)ScriptType.Spatial].Remove(z); }
        public static int Clamp(int reach) { return Math.Max(0, Math.Min(MostReach, reach)); }

        /// <summary>The area a click means: one whose middle is there, or else the smallest one that covers the hex.</summary>
        public static MapScriptRecord At(FalloutMap map, int hex, int level)
        {
            List<MapScriptRecord> here = On(map, level).ToList();
            return here.LastOrDefault(z => HexOf(z) == hex) ?? here.Where(z => z.Radius > 0 && Hexes(z).Contains(hex)).OrderBy(z => z.Radius).FirstOrDefault();
        }

        private static readonly Dictionary<long, HashSet<int>> discs = new Dictionary<long, HashSet<int>>();

        /// <summary>Every hex where the script runs. The game counts steps from hex to hex, as here.</summary>
        public static HashSet<int> Hexes(MapScriptRecord z) { return Hexes(HexOf(z), z.Radius); }

        public static HashSet<int> Hexes(int hex, int reach)
        {
            if (hex < 0 || hex >= MapConstants.HexCount) return new HashSet<int>();
            reach = Clamp(reach);
            long key = (long)hex << 8 | (long)reach;
            if (discs.TryGetValue(key, out HashSet<int> known)) return known;
            if (discs.Count > 200) discs.Clear();
            return discs[key] = HexLattice.Disc(hex, reach);
        }

        /// <summary>The outermost ring, to draw an area without covering what is in it.</summary>
        public static IEnumerable<int> Edge(int hex, int reach)
        {
            if (reach < 1) return Hexes(hex, 0);
            HashSet<int> inner = Hexes(hex, reach - 1);
            return Hexes(hex, reach).Where(h => !inner.Contains(h));
        }

        /// <summary>How many steps apart two hexes are, up to the largest reach.</summary>
        public static int Steps(int from, int to)
        {
            var seen = new HashSet<int> { from };
            var ring = new List<int> { from };
            for (int n = 0; n <= MostReach; n++)
            {
                if (ring.Contains(to)) return n;
                ring = ring.SelectMany(HexLattice.Ring1).Where(seen.Add).ToList();
            }
            return MostReach;
        }
    }
}
