using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Puts a planned fence on the map. What stands there of the same kind makes room, and the gate stays free.</summary>
    public static class FenceLayer
    {
        public struct Result
        {
            public int Laid, Blockers;
        }

        /// <summary>
        /// addBlockers gives an object the blockers it needs, removeBlockers takes them away with it. "closer" closes the hexes that
        /// have no piece of their own; null leaves them open.
        /// </summary>
        public static Result Lay(FalloutMap map, int elevation, ProtoDatabase db, FencePlan plan, ICollection<int> kind, ProtoInfo closer,
            Action<MapObject> addBlockers, Action<MapObject> removeBlockers)
        {
            var result = new Result();
            List<MapObject> objects = map.Objects[elevation];
            var wanted = plan.Pieces.ToDictionary(p => p.hex, p => p.pid);
            var clear = new HashSet<int>(wanted.Keys.Concat(plan.Bare).Concat(plan.Path.Gate));
            foreach (MapObject o in objects.Where(o => o != null && clear.Contains(o.Tile) && kind.Contains(o.Pid)).ToList())
            {
                // The same piece in its place stays, with its number and its settings.
                if (wanted.TryGetValue(o.Tile, out int pid) && pid == o.Pid) { wanted.Remove(o.Tile); continue; }
                removeBlockers(o);
                map.RemoveObject(o);
            }
            var before = new HashSet<MapObject>(objects);
            foreach (var piece in plan.Pieces.Where(p => wanted.ContainsKey(p.hex)))
            {
                if (!db.TryGet(piece.pid, out ProtoInfo proto)) continue;
                MapObject o = MapObjectFactory.CreateFromProto(map, proto, piece.hex, elevation, 0, true);
                objects.Add(o);
                addBlockers(o);
                result.Laid++;
            }
            foreach (int hex in plan.Bare.Where(h => closer != null && !WallBlockers.IsBlocked(map, elevation, h)))
                objects.Add(MapObjectFactory.CreateFromProto(map, closer, hex, elevation, 0, false));
            // The blockers of the last pieces may reach into the gate.
            var gate = new HashSet<int>(plan.Path.Gate);
            foreach (MapObject o in objects.Where(o => !before.Contains(o) && gate.Contains(o.Tile)).ToList()) map.RemoveObject(o);
            result.Blockers = objects.Count(o => !before.Contains(o)) - result.Laid;
            return result;
        }
    }
}
