using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// Finds the fences on the game's maps. A piece is a fence when its picture or its name says so. Pieces that stand beside each
    /// other are one style.
    /// </summary>
    public sealed class FenceLearner
    {
        /// <summary>Fewer pieces than this on all maps say too little.</summary>
        private const int FewestUses = 6;
        /// <summary>Two pieces side by side once can be chance.</summary>
        private const int FewestMeetings = 2;
        private static readonly string[] Passable = { "door", "gate", "arch", "entrance" };

        private readonly ProtoDatabase db;
        /// <summary>Each fence piece, and the letters its picture begins with.</summary>
        private readonly Dictionary<int, string> family = new Dictionary<int, string>();
        private readonly Dictionary<int, string> pictures = new Dictionary<int, string>();
        private readonly List<Level> levels = new List<Level>();

        private sealed class Level
        {
            /// <summary>The fence pieces and the doors by their hex.</summary>
            public Dictionary<int, int> pieces, doors;
            public HashSet<int> solid;
        }

        /// <summary>pictureOf gives the art file of a prototype.</summary>
        public FenceLearner(ProtoDatabase db, Func<ProtoInfo, string> pictureOf)
        {
            this.db = db;
            foreach (ProtoInfo p in db.Catalog)
            {
                if (PidUtil.TypeOf(p.Pid) != (int)ObjectType.Wall) continue;
                string file = Path.GetFileNameWithoutExtension(pictureOf(p) ?? "").ToLowerInvariant();
                if (!IsFence(p.KindName, file)) continue;
                family[p.Pid] = BuildingGeometry.StylePrefix(file) ?? "";
                pictures[p.Pid] = file;
            }
        }

        public static bool IsFence(string name, string picture)
        {
            string n = (name ?? "").ToLowerInvariant();
            return (n.Contains("fence") || (picture ?? "").StartsWith("fen", StringComparison.Ordinal)) && !Passable.Any(n.Contains);
        }

        public static List<FenceStyle> Learn(GameFileSystem vfs, ProtoDatabase db, GameArt art)
        {
            var learner = new FenceLearner(db, p => art.ResolveObjectArt(p.Fid));
            if (learner.family.Count == 0) return new List<FenceStyle>();
            foreach (string name in vfs.ListMapNames())
            {
                FalloutMap map;
                try
                {
                    byte[] data = vfs.ReadMapForEdit(name);
                    if (data == null) continue;
                    map = FalloutMapIO.ReadBytes(data, db.SubtypeOf);
                }
                catch (Exception) { continue; }
                for (int e = 0; e < MapConstants.ElevationCount; e++) if (map.HasElevation(e)) learner.Add(map, e);
            }
            return learner.Styles();
        }

        public void Add(FalloutMap map, int elevation)
        {
            Dictionary<int, int> pieces = new Dictionary<int, int>(), doors = new Dictionary<int, int>();
            foreach (MapObject o in map.Objects[elevation])
            {
                if (o == null || o.Tile < 0) continue;
                if (family.ContainsKey(o.Pid)) pieces[o.Tile] = o.Pid;
                else if (BuildingTemplate.IsDoor(db, o.Pid)) doors[o.Tile] = o.Pid;
            }
            if (pieces.Count < 2) return;
            levels.Add(new Level { pieces = pieces, doors = doors, solid = FencePlan.Solid(map, elevation, db) });
        }

        public List<FenceStyle> Styles()
        {
            var result = new List<FenceStyle>();
            foreach (HashSet<int> look in Looks())
            {
                var style = new FenceStyle();
                var doors = new List<FenceDoor>();
                foreach (Level level in levels)
                {
                    var own = level.pieces.Where(p => look.Contains(p.Value)).ToDictionary(p => p.Key, p => p.Value);
                    if (own.Count < 2) continue;
                    HashSet<int> fence = FencePlan.WithGaps(own.Keys, level.solid);
                    foreach (int hex in fence) style.Learn(hex, fence, h => own.TryGetValue(h, out int pid) ? pid : FenceStyle.Nothing);
                    doors.AddRange(level.doors.Select(d => FenceDoor.Read(d.Key, d.Value, new HashSet<int>(own.Keys))).Where(d => d != null));
                }
                if (style.Uses < FewestUses || !style.GoesBothWays) continue;
                style.Doors = FenceDoor.Count(doors);
                style.Finish();
                string name = db.TryGet(style.Sample, out ProtoInfo p) && !string.IsNullOrEmpty(p.Name) ? p.Name : "Fence";
                style.Label = name + " (" + pictures[style.Sample] + ")";
                result.Add(style);
            }
            return result.OrderByDescending(s => s.Uses).ThenBy(s => s.Label, StringComparer.Ordinal).ToList();
        }

        /// <summary>Sorts the pieces into styles: those of one family that stand side by side on the maps.</summary>
        private List<HashSet<int>> Looks()
        {
            var meetings = new Dictionary<(int, int), int>();
            foreach (Level level in levels)
                foreach (var piece in level.pieces)
                    foreach (int n in FencePlan.Next(piece.Key))
                    {
                        if (!level.pieces.TryGetValue(n, out int other) || family[other] != family[piece.Value]) continue;
                        var pair = (Math.Min(piece.Value, other), Math.Max(piece.Value, other));
                        meetings[pair] = meetings.TryGetValue(pair, out int m) ? m + 1 : 1;
                    }
            var looks = levels.SelectMany(l => l.pieces.Values).Distinct().OrderBy(p => p).Select(p => new HashSet<int> { p }).ToList();
            foreach (var pair in meetings.Where(m => m.Value >= FewestMeetings).Select(m => m.Key))
            {
                HashSet<int> a = looks.First(l => l.Contains(pair.Item1)), b = looks.First(l => l.Contains(pair.Item2));
                if (a == b) continue;
                a.UnionWith(b);
                looks.Remove(b);
            }
            return looks;
        }
    }

    /// <summary>The fences of the game, kept together so they can be cached as one value.</summary>
    public sealed class FenceStyleCache
    {
        public List<FenceStyle> Styles = new List<FenceStyle>();
    }
}
