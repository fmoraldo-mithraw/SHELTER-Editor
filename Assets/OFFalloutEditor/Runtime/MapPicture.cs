using System;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>A whole level as a PNG file, for a forum, a guide or a wiki. It shows what the Hide and Show switches show.</summary>
    public static class MapPicture
    {
        /// <summary>Room round the floor for walls and roofs that stand higher than it, in pixels of the map.</summary>
        private const float Rim = 96f;

        public sealed class Layers
        {
            public bool Walls = true, Roofs = true, Objects = true, Critters = true;
            public MapLighting Light;
        }

        /// <summary>The part of the world that has a floor or a roof. False when the level is empty.</summary>
        public static bool Bounds(uint[] tiles, out float x0, out float y0, out float x1, out float y1)
        {
            x0 = y0 = float.MaxValue;
            x1 = y1 = float.MinValue;
            for (int s = 0; tiles != null && s < MapConstants.SquareCount; s++)
            {
                if ((tiles[s] & 0x0FFF) <= 1 && (tiles[s] >> 16 & 0x0FFF) <= 1) continue;
                MapScenePainter.SquareTopLeft(s, out float x, out float y);
                x0 = Mathf.Min(x0, x); y0 = Mathf.Min(y0, y);
                x1 = Mathf.Max(x1, x + 80f); y1 = Mathf.Max(y1, y + 36f);
            }
            return x0 <= x1;
        }

        /// <summary>Draws the level at a zoom of 1 or less. Null when it has no floor.</summary>
        public static uint[] Draw(FalloutMap map, int elevation, GameArt art, float zoom, Layers layers, out int width, out int height)
        {
            width = height = 0;
            if (map == null || !map.HasElevation(elevation) || !Bounds(map.Tiles[elevation], out float x0, out float y0, out float x1,
                out float y1)) return null;
            x0 -= Rim; y0 -= Rim; x1 += Rim; y1 += Rim;
            width = Mathf.CeilToInt((x1 - x0) * zoom);
            height = Mathf.CeilToInt((y1 - y0) * zoom);
            var pixels = new uint[width * height];
            var scene = new MapScene { Light = layers.Light };
            float centerX = (MapScenePainter.WorldCenterX - x0) * zoom, centerY = (MapScenePainter.WorldCenterY - y0) * zoom;
            MapScenePainter.Render(pixels, width, height, map, elevation, art, zoom, centerX, centerY, out _, out _,
                layers.Roofs, layers.Walls, layers.Objects, layers.Critters, scene);
            return pixels;
        }

        public static byte[] Png(FalloutMap map, int elevation, GameArt art, float zoom, Layers layers, out int width, out int height)
        {
            uint[] pixels = Draw(map, elevation, art, zoom, layers, out width, out height);
            return pixels == null ? null : PngFile.Write(pixels, width, height, false);
        }
    }
}
