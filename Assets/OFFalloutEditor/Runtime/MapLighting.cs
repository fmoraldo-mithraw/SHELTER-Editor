using System;
using System.Collections.Generic;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>
    /// How bright every hex of an elevation is, worked out as the game does it (light.cc and object.cc in Fallout 2 CE): a lamp loses the same amount
    /// with each step, walls and closed things keep its light back, and no place is darker than the map's own light. One rule is simpler here: which
    /// hexes lie in the shadow of a blocked one, more than two steps from the lamp.
    /// </summary>
    public sealed class MapLighting
    {
        public const int Full = 65536, Least = Full / 4, Unlit = 655, MostReach = 8;
        /// <summary>The colours of the palette from here on glow: the game never makes them darker.</summary>
        public const int FirstGlowing = 229;
        private const int LightThru = 0x20000000, Hidden = 0x01, Flat = 0x08, Shines = MapObject.Shines;

        /// <summary>The light of the map itself, on every hex and on the roofs.</summary>
        public readonly int Ambient;
        private readonly int[] lamps = new int[MapConstants.HexCount];
        private readonly float[] field;
        private const int FieldStartY = -100, FieldW = 502, FieldH = 302;

        /// <summary>The light for a percentage, as the script command set_light_level takes it.</summary>
        public static int Level(int percent)
        {
            int middle = (Least + Full) / 2, p = Math.Max(0, Math.Min(100, percent));
            return p == 50 ? middle : p > 50 ? Math.Min(Full, middle + p * (Full - middle) / 100) : Least + p * (middle - Least) / 100;
        }

        public MapLighting(FalloutMap map, int elevation, int percent, ProtoDatabase db)
        {
            Ambient = Level(percent);
            for (int i = 0; i < lamps.Length; i++) lamps[i] = Unlit;
            if (map != null && map.HasElevation(elevation)) AddLamps(map.Objects[elevation], db);
            field = MakeField();
        }

        /// <summary>The light on a hex, up to Full.</summary>
        public int On(int hex) { return hex < 0 || hex >= lamps.Length ? Ambient : Math.Max(Ambient, Math.Min(lamps[hex], Full)); }

        private void AddLamps(List<MapObject> objects, ProtoDatabase db)
        {
            var there = new Dictionary<int, List<MapObject>>();
            foreach (MapObject o in objects)
            {
                if ((o.Flags & Hidden) != 0 || o.Tile < 0) continue;
                if (!there.TryGetValue(o.Tile, out List<MapObject> here)) there[o.Tile] = here = new List<MapObject>();
                here.Add(o);
            }
            foreach (MapObject o in objects)
                if ((o.Flags & (Shines | Hidden)) == Shines && o.LightIntensity > 0 && o.Tile >= 0 && o.Tile < MapConstants.HexCount) Shine(o, there, db);
        }

        /// <summary>
        /// Six triangles of hexes, one for each direction. A hex is told by "side" steps towards the next direction and "far" steps in its own.
        /// </summary>
        private void Shine(MapObject lamp, Dictionary<int, List<MapObject>> there, ProtoDatabase db)
        {
            int reach = Math.Min(MostReach, Math.Max(0, lamp.LightDistance)), strength = Math.Min(Full, lamp.LightIntensity);
            int step = (strength - Unlit) / (reach + 1);
            lamps[lamp.Tile] += strength;
            var dark = new bool[6, MostReach, MostReach + 2];
            // Ring by ring, because a triangle asks the one beside it.
            for (int ring = 1; ring <= reach; ring++)
                for (int turn = 0; turn < 6; turn++)
                    for (int side = 0; side < ring; side++)
                    {
                        int far = ring - side;
                        bool shadow = InShadow(dark, turn, side, far), lit = !shadow;
                        int hex = HexLattice.Step(lamp.Tile, LinkBack.Turns[turn] * far + LinkBack.Turns[(turn + 1) % 6] * side);
                        if (!shadow && hex >= 0 && there.TryGetValue(hex, out List<MapObject> here)) shadow = Stops(here, turn, side, far, db, ref lit);
                        if (lit && hex >= 0) lamps[hex] += strength - ring * step;
                        dark[turn, side, far] = shadow;
                    }
        }

        private static bool InShadow(bool[,,] dark, int turn, int side, int far)
        {
            if (side == 0) return far > 1 && dark[turn, 0, far - 1];
            if (far == 1) return dark[turn, side - 1, 1] && dark[(turn + 1) % 6, 0, side];
            return dark[turn, side - 1, far] && dark[turn, side, far - 1] || side > 1 && dark[turn, side - 1, far - 1];
        }

        /// <summary>Whether what stands on a hex keeps the light back, and whether the side we see of it is lit: the back of a wall stays dark.</summary>
        private static bool Stops(List<MapObject> here, int turn, int side, int far, ProtoDatabase db, ref bool lit)
        {
            const int NE = 0, E = 1, SW = 3, W = 4, NW = 5;
            foreach (MapObject o in here)
            {
                bool stops = (o.Flags & LightThru) == 0;
                if ((o.Fid >> 24 & 0xF) != (int)ObjectType.Wall) { if (stops && turn >= E && turn <= SW) lit = false; }
                else if ((o.Flags & Flat) == 0)
                {
                    int kind = db != null && db.TryGet(o.Pid, out ProtoInfo p) ? p.Extended : 0;
                    bool near = side == 0, wide = side > 2 || side == 2 && far > 1, seen;
                    if ((kind & 0x48000000) != 0) seen = turn == W || turn == NW || turn == NE && near || turn == SW && wide;
                    else if ((kind & 0x10000000) != 0) seen = turn == NE || turn == NW;
                    else if ((kind & 0x20000000) != 0) seen = turn == NE || turn == E || turn == W || turn == NW || turn == SW && wide;
                    else seen = turn == NE || turn == E || turn == NW && !near;
                    if (!seen) lit = false;
                }
                if (stops) return true;
            }
            return false;
        }

        /// <summary>
        /// The light of the floor on points 16 apart across and 12 down. Every second one is the middle of a hex, and those between get the mean of
        /// the two beside them, so the floor has no steps, as in the game.
        /// </summary>
        private float[] MakeField()
        {
            var f = new float[FieldW * FieldH];
            var middle = new bool[f.Length];
            for (int hex = 0; hex < lamps.Length; hex++)
            {
                MapScenePainter.HexCenter(hex, out float x, out float y);
                int at = Row(y) * FieldW + (int)(x / 16f);
                middle[at] = true;
                f[at] = On(hex) / (float)Full;
            }
            float night = Ambient / (float)Full;
            for (int i = 0; i < f.Length; i++)
            {
                if (middle[i]) continue;
                bool left = i > 0 && middle[i - 1], right = i + 1 < f.Length && middle[i + 1];
                f[i] = ((left ? f[i - 1] : night) + (right ? f[i + 1] : night)) / 2f;
            }
            return f;
        }

        private static int Row(float y) { return (int)Math.Round((y - 8f) / 12f) - FieldStartY; }

        /// <summary>Darkens a part of the picture that holds only floor so far.</summary>
        internal void DarkenFloor(MapScenePainter.Part part)
        {
            float step = 1f / (part.Zoom * 16f);
            for (int py = 0; py < part.Height; py++)
            {
                float worldY = (part.Y + py + 0.5f - part.ViewCenterY) / part.Zoom + MapScenePainter.WorldCenterY, fy = (worldY - 8f) / 12f - FieldStartY;
                float fx = ((part.X + 0.5f - part.ViewCenterX) / part.Zoom + MapScenePainter.WorldCenterX) / 16f;
                int row = Mathf.Clamp((int)Math.Floor(fy), 0, FieldH - 2) * FieldW, at = py * part.Width;
                float down = Mathf.Clamp01(fy - row / FieldW);
                for (int px = 0; px < part.Width; px++, at++, fx += step)
                {
                    int x = fx < 0f ? 0 : fx >= FieldW - 1 ? FieldW - 2 : (int)fx;
                    float across = Mathf.Clamp01(fx - x), top = field[row + x] + (field[row + x + 1] - field[row + x]) * across;
                    float bottom = field[row + FieldW + x] + (field[row + FieldW + x + 1] - field[row + FieldW + x]) * across;
                    part.Buffer[at] = Shade(part.Buffer[at], (int)((top + (bottom - top) * down) * Full));
                }
            }
        }

        /// <summary>A colour in this much light.</summary>
        public static uint Shade(uint color, int light)
        {
            if (light >= Full) return color;
            uint l = (uint)(light >> 8);
            return color & 0xFF000000u | ((color >> 16 & 0xFF) * l >> 8) << 16 | ((color >> 8 & 0xFF) * l >> 8) << 8 | (color & 0xFF) * l >> 8;
        }
    }
}
