using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Self tests for the map at night: the light of lamps, the shadow of walls, and the picture.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestNight()
        {
            Check(MapLighting.Level(100) == 65536 && MapLighting.Level(50) == 40960 && MapLighting.Level(40) == 26214 && MapLighting.Level(0) == 16384 && MapLighting.Level(60) == 55705,
                "Night: a percentage gives the light that the game's script command gives");
            FalloutMap map = FalloutMap.CreateNew("NIGHT.MAP", FalloutGame.Fallout2);
            for (int i = 0; i < MapConstants.SquareCount; i++) map.Tiles[0][i] = 0x00010000u | 7u;
            int id = 1, mid = BuildingGeometry.Tile(100, 100);
            MapObject Put(ObjectType type, int hex)
            {
                var o = new MapObject { Id = id++, Pid = (int)type << 24 | 1, Fid = (int)type << 24 | 1, Tile = hex, Data = new int[0] };
                map.Objects[0].Add(o);
                return o;
            }
            MapObject lamp = Put(ObjectType.Scenery, mid);
            lamp.LightDistance = 4; lamp.LightIntensity = 65536; lamp.Flags = 0x20 | 0x20000000;
            int[] Row(int turn) { return Enumerable.Range(1, 5).Select(n => HexLattice.Step(mid, LinkBack.Turns[turn] * n)).ToArray(); }
            var open = new MapLighting(map, 0, 0, null);
            int step = (65536 - 655) / 5;
            int[] fades = Row(1).Select(open.On).ToArray();
            Check(open.On(mid) == 65536 && fades.SequenceEqual(new[] { 65536 - step + 655, 65536 - 2 * step + 655, 65536 - 3 * step + 655, 16384, 16384 }) && open.On(5) == 16384,
                "Night: a lamp loses the same light with every step, and it is never darker than the light of the map (" + string.Join(", ", fades) + ")");
            // A wall to the west: the hexes behind it stay dark. Its own hex is the back we see, so it is dark too.
            MapObject wall = Put(ObjectType.Wall, Row(4)[0]);
            foreach (int turn in new[] { 3, 5 }) Put(ObjectType.Wall, HexLattice.Step(wall.Tile, LinkBack.Turns[turn]));
            var walled = new MapLighting(map, 0, 0, null);
            Check(walled.On(Row(4)[1]) == 16384 && open.On(Row(4)[1]) > 16384 && walled.On(wall.Tile) == 16384 && walled.On(Row(1)[1]) == open.On(Row(1)[1]), "Night: a wall keeps the light back on its side only");
            lamp.Flags = 0x20000000;
            Check(new MapLighting(map, 0, 0, null).On(mid) == 16384, "Night: an object whose light is switched off gives none");
            lamp.Flags |= 0x20;
            TestNightPicture(map, mid);
        }

        private static void TestNightPicture(FalloutMap map, int mid)
        {
            const int W = 320, H = 200;
            MapScenePainter.HexCenter(mid, out float cx, out float cy);
            uint[] Draw(MapLighting light, out MapScene scene)
            {
                var buffer = new uint[W * H];
                scene = new MapScene { Light = light };
                MapScenePainter.Render(buffer, W, H, map, 0, null, 1f, W / 2f - (cx - MapScenePainter.WorldCenterX), H / 2f - (cy - MapScenePainter.WorldCenterY), out _, out _, scene: scene);
                return buffer;
            }
            int Bright(uint c) { return (int)(c >> 16 & 0xFF) + (int)(c >> 8 & 0xFF) + (int)(c & 0xFF); }
            uint[] day = Draw(null, out _), full = Draw(new MapLighting(map, 0, 100, null), out _), night = Draw(new MapLighting(map, 0, 40, null), out MapScene at);
            int near = (H / 2 - 12) * W + W / 2 + 20, far = 12 * W + 12;
            float byLamp = Bright(night[near]) / (float)Bright(day[near]), away = Bright(night[far]) / (float)Bright(day[far]);
            Check(day.SequenceEqual(full) && byLamp > 0.75f && away > 0.36f && away < 0.42f, "Night: full light changes nothing; at night the ground is bright by the lamp and dark away from it (" + byLamp + ", " + away + ")");
            // Critters that move are drawn as small boxes over the picture: those must have the same light.
            var box = new uint[60 * 40];
            at.DrawBox(box, 130, 80, 60, 40, null);
            bool same = Enumerable.Range(0, 60 * 40).All(i => box[i] == night[(80 + i / 60) * W + 130 + i % 60]);
            Check(same, "Night: a part of the picture that is drawn again has the same light");
        }
    }
}
