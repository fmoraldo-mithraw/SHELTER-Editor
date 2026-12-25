using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>
    /// The variables of a map (map_var in a script). A new map keeps them in its own file. When the game has a file maps\NAME.gam, it takes the
    /// variables from there and not from the map, so both must have room.
    /// </summary>
    public static class MapVars
    {
        private static readonly Encoding Latin = Encoding.GetEncoding(28591);

        public static string FileOf(FalloutMap map) { return "maps/" + Path.GetFileNameWithoutExtension(MapNaming.Normalize(map.Name)).ToLowerInvariant() + ".gam"; }

        /// <summary>How many the list in a .gam file has, counted as the game counts them: every line that is not empty and not a note.</summary>
        public static int CountIn(byte[] gam)
        {
            return Rows(gam).Count(l => l.Length > 0 && !l.StartsWith("//", StringComparison.Ordinal));
        }

        private static IEnumerable<string> Rows(byte[] gam)
        {
            string[] lines = Latin.GetString(gam).Replace("\r", "").Split('\n');
            int head = Array.FindIndex(lines, l => l.StartsWith("MAP_GLOBAL_VARS:", StringComparison.Ordinal));
            return head < 0 ? new string[0] : lines.Skip(head + 1);
        }

        /// <summary>How many variables the map has in the game.</summary>
        public static int Count(GameFileSystem fs, FalloutMap map)
        {
            byte[] gam = fs == null ? null : fs.ReadFile(FileOf(map));
            return gam == null ? map.GlobalVars.Count : CountIn(gam);
        }

        /// <summary>Gives a script its numbers to remember things in. They stay where they are when there is room for them.</summary>
        public static void Reserve(GameFileSystem fs, FalloutMap map, SceneryScript s)
        {
            int need = PlaceRules.Slots(s), have = Count(fs, map);
            bool last = s.Memory >= 0 && s.Memory + s.MemorySlots >= have;
            if (s.Memory < 0 || need > s.MemorySlots && !last) s.Memory = have;
            s.MemorySlots = Math.Max(need, s.Memory == have ? 0 : s.MemorySlots);
            Grow(fs, map, s.Memory + s.MemorySlots, s.Name);
        }

        private static void Grow(GameFileSystem fs, FalloutMap map, int count, string why)
        {
            byte[] gam = fs == null ? null : fs.ReadFile(FileOf(map));
            int listed = gam == null ? 0 : CountIn(gam);
            if (gam != null && listed < count)
            {
                var text = new StringBuilder(Latin.GetString(gam).TrimEnd());
                for (int i = listed; i < count; i++) text.Append("\r\nMVAR_").Append(why).Append('_').Append(i).Append("  :=0;   //  (").Append(i).Append(")");
                GameList.Write(fs, FileOf(map), Latin.GetBytes(text.Append("\r\n").ToString()), true, false);
            }
            while (map.GlobalVars.Count < count) map.GlobalVars.Add(0);
        }
    }
}
