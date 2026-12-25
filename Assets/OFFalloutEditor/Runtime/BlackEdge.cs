using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>
    /// A black border: two pieces of black scenery hide the ragged end of the floor, so the map stops on a straight line. One piece
    /// lies above and below, the other left and right. The maps of the Restoration Project have it. The idea is from M.U.C.K.
    /// </summary>
    public sealed class BlackEdge
    {
        /// <summary>The names of the two pictures, and their numbers in the Restoration Project, which brings them.</summary>
        public const string SideArt = "black002", FlatArt = "black003";
        public const int SidePid = 0x020008F8, FlatPid = 0x020008F9;
        public const string Missing = "This game does not have the black edge pieces, black002 and black003. Fallout 2 with the Restoration Project has them.";

        public struct Piece
        {
            public int Hex;
            public ProtoInfo Proto;
        }

        public readonly ProtoInfo Side, Flat;
        private readonly FrmFrame sideArt, flatArt;

        public BlackEdge(ProtoInfo side, FrmFrame sideArt, ProtoInfo flat, FrmFrame flatArt)
        {
            Side = side; Flat = flat;
            this.sideArt = sideArt; this.flatArt = flatArt;
        }

        /// <summary>Null when the game does not have the pieces: Fallout 1, and Fallout 2 without the Restoration Project.</summary>
        public static BlackEdge Find(ProtoDatabase db, GameArt art)
        {
            if (db == null || art == null) return null;
            ProtoInfo side = Named(db, art, SidePid, SideArt), flat = Named(db, art, FlatPid, FlatArt);
            FrmFrame a = side == null ? null : art.GetObjectFrame(side.Fid, 0, 0), b = flat == null ? null : art.GetObjectFrame(flat.Fid, 0, 0);
            return a == null || b == null ? null : new BlackEdge(side, a, flat, b);
        }

        /// <summary>The scenery with this picture. The usual number first, but another mod can have it under another one.</summary>
        private static ProtoInfo Named(ProtoDatabase db, GameArt art, int pid, string name)
        {
            bool Has(ProtoInfo p)
            {
                string file = System.IO.Path.GetFileNameWithoutExtension(art.ResolveObjectArt(p.Fid) ?? "");
                return file.Equals(name, StringComparison.OrdinalIgnoreCase);
            }
            if (db.TryGet(pid, out ProtoInfo usual) && Has(usual)) return usual;
            return db.Catalog.FirstOrDefault(p => PidUtil.TypeOf(p.Pid) == (int)ObjectType.Scenery && Has(p));
        }

        public FrmFrame ArtOf(ProtoInfo p) { return p == Side ? sideArt : flatArt; }

        /// <summary>
        /// Black all round a box. The box is straight on the screen, from one corner hex to the other. More rows cover more of the
        /// floor outside it.
        /// </summary>
        public List<Piece> Round(int a, int b, int rows = 1)
        {
            var pieces = new List<Piece>();
            if (a < 0 || b < 0 || a == b) return pieces;
            MapScenePainter.HexCenter(a, out float ax, out float ay);
            MapScenePainter.HexCenter(b, out float bx, out float by);
            float left = Mathf.Min(ax, bx), right = Mathf.Max(ax, bx), top = Mathf.Min(ay, by), bottom = Mathf.Max(ay, by);
            // The flat pieces go past the corners by the width of the sides, and a little more for the rounding to hexes.
            float past = sideArt.Width * rows + 16f;
            for (int i = 0; i < rows; i++)
            {
                Cover(pieces, true, true, top - Next(flatArt.Height, i), left - past, right + past);
                Cover(pieces, true, false, bottom + Next(flatArt.Height, i), left - past, right + past);
                Cover(pieces, false, true, left - Next(sideArt.Width, i), top - 12f, bottom + 12f);
                Cover(pieces, false, false, right + Next(sideArt.Width, i), top - 12f, bottom + 12f);
            }
            return Once(pieces);
        }

        /// <summary>One straight line, across or down the screen, whichever the drag is longer in. The black lies away from the middle.</summary>
        public List<Piece> Line(int a, int b, Vector2 middle, bool otherSide, int rows = 1)
        {
            var pieces = new List<Piece>();
            if (a < 0 || b < 0 || a == b) return pieces;
            MapScenePainter.HexCenter(a, out float ax, out float ay);
            MapScenePainter.HexCenter(b, out float bx, out float by);
            bool flat = Mathf.Abs(bx - ax) >= Mathf.Abs(by - ay);
            float line = flat ? ay : ax;
            bool before = line < (flat ? middle.y : middle.x) != otherSide;
            float from = flat ? ax : ay, to = flat ? bx : by;
            for (int i = 0; i < rows; i++)
            {
                float far = Next(flat ? flatArt.Height : sideArt.Width, i);
                Cover(pieces, flat, before, before ? line - far : line + far, Mathf.Min(from, to), Mathf.Max(from, to));
            }
            return Once(pieces);
        }

        /// <summary>How far out a row starts. Rows lie a little over each other, because each is rounded to the hexes by itself.</summary>
        private static float Next(int depth, int row) { return row * (depth - 16f); }

        /// <summary>The middle of all squares with a floor; the middle of the map when there is none.</summary>
        public static Vector2 MiddleOf(FalloutMap map, int elevation)
        {
            float x = 0f, y = 0f;
            int n = 0;
            for (int s = 0; map.HasElevation(elevation) && s < MapConstants.SquareCount; s++)
            {
                if (GroundFill.IsEmpty(map.Tiles[elevation][s])) continue;
                MapScenePainter.SquareTopLeft(s, out float sx, out float sy);
                x += sx + 40f; y += sy + 18f; n++;
            }
            return n == 0 ? new Vector2(MapScenePainter.WorldCenterX, MapScenePainter.WorldCenterY) : new Vector2(x / n, y / n);
        }

        /// <summary>
        /// Lays pieces side by side along a line, from lo to hi. "before" puts them above a flat line or left of an upright one. Two
        /// pieces next to each other never leave a gap; the last is moved back to end at hi.
        /// </summary>
        private void Cover(List<Piece> into, bool flat, bool before, float line, float lo, float hi)
        {
            FrmFrame art = flat ? flatArt : sideArt;
            // From the middle of its hex to the top left corner of a piece.
            float cornerX = art.ArtOffsetX + art.OffsetX - art.Width * 0.5f, cornerY = art.ArtOffsetY + art.OffsetY - art.Height + 1f;
            float along = flat ? cornerX : cornerY, across = flat ? cornerY : cornerX;
            int length = flat ? art.Width : art.Height, depth = flat ? art.Height : art.Width;
            // Hexes lie on a grid of 16 by 12 pixels, on every second point: row and column are both even or both odd.
            float unit = flat ? 16f : 12f, start = flat ? 16f : 8f;
            int fixedAt = Mathf.RoundToInt(((before ? line - depth : line) - across - (flat ? 8f : 16f)) / (flat ? 12f : 16f));
            int at = Even(Mathf.FloorToInt((lo - along - start) / unit), fixedAt, -1);
            int end = Even(Mathf.CeilToInt((hi - length - along - start) / unit), fixedAt, 1);
            int step = Mathf.Max(2, Mathf.FloorToInt(length / (unit * 2f)) * 2);
            while (true)
            {
                int hex = flat ? HexAt(at, fixedAt) : HexAt(fixedAt, at);
                if (hex >= 0) into.Add(new Piece { Hex = hex, Proto = flat ? Flat : Side });
                if (at >= end) return;
                at = Mathf.Min(at + step, end);
            }
        }

        private static int Even(int value, int with, int by) { return ((value ^ with) & 1) == 0 ? value : value + by; }

        /// <summary>The hex at a point of the 16 by 12 grid, or -1 off the map.</summary>
        private static int HexAt(int column, int row)
        {
            int hx = (column - row) / 2, hy = row + (hx >> 1);
            if (column - row < 0 || hx >= MapConstants.HexWidth || hy < 0 || hy >= MapConstants.HexHeight) return -1;
            return hy * MapConstants.HexWidth + (MapConstants.HexWidth - 1 - hx);
        }

        private static List<Piece> Once(List<Piece> pieces) { return pieces.GroupBy(p => (p.Hex, p.Proto.Pid)).Select(g => g.First()).ToList(); }

        /// <summary>Puts the pieces on the map. One that lies there already is not laid twice.</summary>
        public static int Lay(FalloutMap map, int elevation, IEnumerable<Piece> pieces)
        {
            var there = new HashSet<(int, int)>(map.Objects[elevation].Select(o => (o.Tile, o.Pid)));
            int laid = 0;
            foreach (Piece p in pieces)
            {
                if (!there.Add((p.Hex, p.Proto.Pid))) continue;
                map.Objects[elevation].Add(MapObjectFactory.CreateFromProto(map, p.Proto, p.Hex, elevation, 0, false));
                laid++;
            }
            return laid;
        }
    }
}
