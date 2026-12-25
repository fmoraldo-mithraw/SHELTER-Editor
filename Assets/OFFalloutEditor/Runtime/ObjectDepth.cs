using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    public enum DepthStep { Front, Forward, Backward, Back }

    /// <summary>
    /// Brings an object before or behind the ones it overlaps. The game draws by hex number, so an object has to stand on another
    /// hex for that. Its own shift in pixels takes the picture back to where it was. The idea is from M.U.C.K.
    /// </summary>
    public sealed class ObjectDepth
    {
        private const int FlatFlag = 0x08, FarHexes = 14, WideHex = 0x800;
        private const int LightThru = 0x20000000, ShootThru = unchecked((int)0x80000000);
        private const int PictureOnly = WallBlockers.NoBlockFlag | LightThru | ShootThru;

        public enum Outcome { Found, Already, NoHex }
        public Outcome Result;
        /// <summary>The new hex, the new shift, and the place in the list of the level, counted without the object.</summary>
        public int Tile, X, Y, Index;

        private struct Box { public FrmFrame Frame; public int Left, Top; }

        /// <summary>Doors, ladders, people and exits work by their hex, so they stay on it.</summary>
        public static bool CanMove(MapObject o, ProtoDatabase db)
        {
            if (o == null || db == null || BuildingTemplate.IsBlocker(db, o.Pid)) return false;
            if (o.ObjectType == ObjectType.Wall || o.ObjectType == ObjectType.Item) return true;
            return o.ObjectType == ObjectType.Scenery && db.TryGet(o.Pid, out ProtoInfo p) && (p.Subtype ?? 5) == 5;
        }

        /// <summary>
        /// Looks for the nearest hex where the game draws the object as the step asks. "shown" says which other objects count, and
        /// "closed" on which hexes nothing may be put.
        /// </summary>
        public static ObjectDepth Plan(FalloutMap map, MapObject o, DepthStep step, Func<MapObject, FrmFrame> art, Func<MapObject, bool> shown,
            Func<int, bool> closed)
        {
            var plan = new ObjectDepth { Result = Outcome.Already, Tile = o.Tile, X = o.X, Y = o.Y };
            List<MapObject> rest = map.Objects[o.Elevation].Where(x => x != o).ToList();
            int own = map.Objects[o.Elevation].IndexOf(o);
            plan.Index = own;
            if (!Place(o, art, out Box mine)) return plan;
            // The objects under or over it, as numbers in the list without it.
            var near = new List<int>();
            for (int i = 0; i < rest.Count; i++)
                if (IsFlat(rest[i]) == IsFlat(o) && rest[i].Tile >= 0 && shown(rest[i]) && Place(rest[i], art, out Box other)
                    && Touch(mine, other)) near.Add(i);
            bool Under(int i) { return rest[i].Tile != o.Tile ? rest[i].Tile < o.Tile : i < own; }
            near = near.OrderBy(i => rest[i].Tile).ThenBy(i => i).ToList();
            int under = near.Count(Under), want = Wanted(step, under, near.Count);
            if (want == under) return plan;

            // The first "want" of them must be drawn before it, and the others after it.
            int low = want > 0 ? near[want - 1] : -1, high = want < near.Count ? near[want] : -1;
            MapScenePainter.HexCenter(o.Tile, out float cx, out float cy);
            foreach (int hex in HexLattice.Disc(o.Tile, FarHexes).OrderBy(h => Far(h, cx, cy)).ThenBy(h => h))
            {
                if (low >= 0 && rest[low].Tile > hex || high >= 0 && rest[high].Tile < hex || hex != o.Tile && closed(hex)) continue;
                bool afterLow = low >= 0 && rest[low].Tile == hex, beforeHigh = high >= 0 && rest[high].Tile == hex;
                MapScenePainter.HexCenter(hex, out float hx, out float hy);
                plan.Result = Outcome.Found;
                plan.Tile = hex;
                plan.X = o.X + (int)(cx - hx);
                plan.Y = o.Y + (int)(cy - hy);
                plan.Index = afterLow ? low + 1 : beforeHigh ? high : own;
                return plan;
            }
            plan.Result = Outcome.NoHex;
            return plan;
        }

        private static int Wanted(DepthStep step, int under, int all)
        {
            switch (step)
            {
                case DepthStep.Front: return all;
                case DepthStep.Forward: return Math.Min(all, under + 1);
                case DepthStep.Backward: return Math.Max(0, under - 1);
                default: return 0;
            }
        }

        /// <summary>
        /// Moves the object there. What blocked the way still blocks it: the old hex gets an invisible blocker, and the object itself
        /// becomes a picture only. Returns the blocker, or null when none was needed.
        /// </summary>
        public MapObject Apply(FalloutMap map, MapObject o, ProtoInfo blocker)
        {
            List<MapObject> list = map.Objects[o.Elevation];
            list.Remove(o);
            list.Insert(Math.Min(Index, list.Count), o);
            int old = o.Tile;
            o.Tile = Tile; o.X = X; o.Y = Y;
            bool solid = o.ObjectType == ObjectType.Wall || o.ObjectType == ObjectType.Scenery;
            // Grass, rugs and the like never stopped anybody, so nothing has to stand in for them.
            if (old == Tile || !solid || (o.Flags & (WallBlockers.NoBlockFlag | WideHex)) == WallBlockers.NoBlockFlag) return null;
            MapObject stands = null;
            if (blocker != null)
            {
                const int kept = PictureOnly | WideHex;
                stands = MapObjectFactory.CreateFromProto(map, blocker, old, o.Elevation, 0, false);
                stands.Flags = stands.Flags & ~kept | o.Flags & kept;
                list.Insert(0, stands);
            }
            o.Flags = (o.Flags | PictureOnly) & ~WideHex;
            return stands;
        }

        private static bool IsFlat(MapObject o) { return (o.Flags & FlatFlag) != 0; }

        private static float Far(int hex, float x, float y)
        {
            MapScenePainter.HexCenter(hex, out float hx, out float hy);
            return Math.Abs(hx - x) + Math.Abs(hy - y);
        }

        private static bool Place(MapObject o, Func<MapObject, FrmFrame> art, out Box box)
        {
            FrmFrame f = o.Tile < 0 || o.Tile >= MapConstants.HexCount ? null : art(o);
            box = new Box { Frame = f };
            if (f == null || f.Pixels == null) return false;
            MapScenePainter.FramePlace(o, f, f.OffsetX, f.OffsetY, out float left, out float top);
            box.Left = (int)Math.Floor(left);
            box.Top = (int)Math.Floor(top);
            return true;
        }

        /// <summary>True when both have a painted pixel on the same spot.</summary>
        private static bool Touch(Box a, Box b)
        {
            int x0 = Math.Max(a.Left, b.Left), x1 = Math.Min(a.Left + a.Frame.Width, b.Left + b.Frame.Width);
            int y0 = Math.Max(a.Top, b.Top), y1 = Math.Min(a.Top + a.Frame.Height, b.Top + b.Frame.Height);
            for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++)
                    if (a.Frame.Pixels[(y - a.Top) * a.Frame.Width + x - a.Left] != 0
                        && b.Frame.Pixels[(y - b.Top) * b.Frame.Width + x - b.Left] != 0) return true;
            return false;
        }
    }
}
