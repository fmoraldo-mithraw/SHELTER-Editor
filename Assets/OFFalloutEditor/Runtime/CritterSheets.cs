using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>
    /// The moves of a critter as sprite sheets: a row for each of the six sides, a column for each frame, and beside each picture a
    /// small file with its numbers. New character takes such a sheet back with all its settings. The idea is from M.U.C.K.
    /// </summary>
    public static class CritterSheets
    {
        public sealed class Sheet
        {
            public string Code;
            public int CellW, CellH, FootX, FootY, Frames, Fps, Action, Step;
            public uint[] Pixels;
            public int Width { get { return CellW * Frames; } }
            public int Height { get { return CellH * FrmAnimation.Directions; } }
            /// <summary>New character can take it back: the limits of SpriteSheet and SheetPicture.</summary>
            public bool Fits
            {
                get
                {
                    return Frames <= SpriteSheet.MaxFrames && CellW <= SpriteSheet.MaxCell && CellH <= SpriteSheet.MaxCell
                        && Width <= SheetPicture.MaxSide && Height <= SheetPicture.MaxSide;
                }
            }
        }

        /// <summary>Makes the sheet of one move. The animation is placed, see CritterPlace. Null when it shows nothing.</summary>
        public static Sheet Make(string code, FrmAnimation a, uint[] palette)
        {
            if (a == null || a.Count == 0 || palette == null) return null;
            var sheet = new Sheet { Code = code, Frames = a.Count, Fps = a.Fps, Action = Math.Min(a.Action, a.Count - 1) };
            // The way a walk covers is a number, not a part of the pictures: the feet stay on one spot in every cell.
            sheet.Step = CritterCodes.IsWalk(code) ? Math.Max(0, a.Dirs[1].Sum(f => f.OffsetX)) : 0;
            var corners = new Vector2Int[FrmAnimation.Directions][];
            int x0 = int.MaxValue, y0 = int.MaxValue, x1 = int.MinValue, y1 = int.MinValue;
            for (int d = 0; d < corners.Length; d++)
            {
                corners[d] = Corners(a.Dirs[d], sheet.Step > 0 ? SheetTravel.Moves(d, sheet.Step, a.Count) : null);
                for (int i = 0; i < a.Count; i++)
                {
                    x0 = Math.Min(x0, corners[d][i].x); x1 = Math.Max(x1, corners[d][i].x + a.Dirs[d][i].Width);
                    y0 = Math.Min(y0, corners[d][i].y); y1 = Math.Max(y1, corners[d][i].y + a.Dirs[d][i].Height);
                }
            }
            // One empty pixel all round: a figure that touches its cell looks cut off.
            sheet.CellW = x1 - x0 + 2; sheet.CellH = y1 - y0 + 2;
            sheet.FootX = 1 - x0; sheet.FootY = 1 - y0;
            sheet.Pixels = new uint[sheet.Width * sheet.Height];
            for (int d = 0; d < corners.Length; d++)
                for (int i = 0; i < a.Count; i++)
                    Paint(sheet, a.Dirs[d][i], i * sheet.CellW + corners[d][i].x + sheet.FootX, d * sheet.CellH + corners[d][i].y + sheet.FootY, palette);
            return sheet;
        }

        /// <summary>The top left corner of each frame, counted from the middle of the hex.</summary>
        private static Vector2Int[] Corners(FrmFrame[] frames, Vector2Int[] travel)
        {
            Vector2Int[] at = CritterPlace.Places(frames);
            Vector2Int gone = Vector2Int.zero;
            for (int i = 0; i < at.Length; i++)
            {
                if (travel != null) gone += travel[i];
                at[i] += new Vector2Int(-(frames[i].Width / 2), 1 - frames[i].Height) - gone;
            }
            return at;
        }

        private static void Paint(Sheet sheet, FrmFrame f, int left, int top, uint[] palette)
        {
            for (int y = 0; y < f.Height; y++)
                for (int x = 0; x < f.Width; x++)
                {
                    byte colour = f.Pixels[y * f.Width + x];
                    if (colour != 0) sheet.Pixels[(top + y) * sheet.Width + left + x] = palette[colour] | 0xFF000000u;
                }
        }

        /// <summary>The numbers of a sheet, as JSON.</summary>
        public static string Numbers(Sheet s, string critter)
        {
            var text = new StringBuilder("{\r\n");
            void Add(string key, string value) { text.Append("  \"").Append(key).Append("\": ").Append(value).Append(",\r\n"); }
            Add("critter", "\"" + critter + "\"");
            Add("move", "\"" + s.Code + "\"");
            Add("name", "\"" + (CritterCodes.Find(s.Code)?.Name ?? s.Code) + "\"");
            Add("rows", "[" + string.Join(", ", SpriteSheet.DirectionNames.Select(n => "\"" + n + "\"")) + "]");
            foreach (KeyValuePair<string, int> n in new Dictionary<string, int>
            {
                ["cellWidth"] = s.CellW, ["cellHeight"] = s.CellH, ["frames"] = s.Frames, ["footX"] = s.FootX, ["footY"] = s.FootY,
                ["framesPerSecond"] = s.Fps, ["actionFrame"] = s.Action
            }) Add(n.Key, n.Value.ToString());
            return text.Append("  \"stepLength\": ").Append(s.Step).Append("\r\n}\r\n").ToString();
        }

        /// <summary>Takes the numbers beside a picture into the settings of a sheet. False when they are not there or do not fit the picture.</summary>
        public static bool Read(string json, CharacterSheet into, int width, int height)
        {
            int Number(string key)
            {
                Match m = Regex.Match(json ?? "", "\"" + key + "\"\\s*:\\s*(-?\\d{1,6})\\b");
                return m.Success ? int.Parse(m.Groups[1].Value) : int.MinValue;
            }
            int w = Number("cellWidth"), h = Number("cellHeight"), frames = Number("frames"), x = Number("footX"), y = Number("footY");
            if (w < 1 || h < 1 || frames < 1 || frames > SpriteSheet.MaxFrames || x == int.MinValue || y == int.MinValue) return false;
            if (w * frames != width || h * FrmAnimation.Directions != height) return false;
            SpriteSheet.UseLayout(into, 0);
            into.MarginX = into.MarginY = into.GapX = into.GapY = into.FirstColumn = 0;
            into.CellW = w; into.CellH = h; into.Frames = frames; into.FootX = x; into.FootY = y; into.Scale = 100;
            int fps = Number("framesPerSecond"), action = Number("actionFrame"), step = Number("stepLength");
            if (fps >= 1 && fps <= 60) into.Fps = fps;
            if (action >= 0 && action < frames) into.Action = action;
            if (step > 0 && step <= frames * 32) into.Step = step;
            return true;
        }

        public static string NumbersBeside(string png) { return Path.ChangeExtension(png, ".json"); }

        /// <summary>Writes every move the critter has into a folder. Returns the names of the moves, and those that are too large to be taken back.</summary>
        public static List<string> Save(GameFileSystem fs, string critter, uint[] palette, string folder, out List<string> large)
        {
            var saved = new List<string>();
            large = new List<string>();
            foreach (CritterMove move in CritterCodes.All)
            {
                Sheet s = Make(move.Code, CritterPlace.ReadPlaced(fs, critter, move.Code), palette);
                if (s == null) continue;
                Directory.CreateDirectory(folder);
                string png = Path.Combine(folder, critter + move.Code + ".png");
                File.WriteAllBytes(png, PngFile.Write(s.Pixels, s.Width, s.Height, true));
                File.WriteAllText(NumbersBeside(png), Numbers(s, critter));
                saved.Add(move.Name);
                if (!s.Fits) large.Add(move.Name);
            }
            return saved;
        }

        /// <summary>The six letters a critter's files start with, from the name of its standing picture; "" when it is no critter.</summary>
        public static string NameOf(GameArt art, int fid)
        {
            if (art == null || (fid >> 24 & 0x0F) != (int)ObjectType.Critter) return "";
            string file = art.NameOf(fid & 0x01000FFF);
            return file.Length > 2 ? file.Substring(0, file.Length - 2) : "";
        }
    }
}
