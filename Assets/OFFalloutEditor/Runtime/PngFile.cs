using System;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>Writes PNG pictures without Unity, so that large ones need no texture and the tests can run anywhere.</summary>
    public static class PngFile
    {
        private static readonly uint[] table = MakeTable();

        /// <summary>Rows run from the top, colours are 0xAARRGGBB. Without holes the picture is written without see-through pixels.</summary>
        public static byte[] Write(uint[] pixels, int width, int height, bool holes)
        {
            if (width <= 0 || height <= 0 || pixels == null || pixels.Length < width * height) throw new ArgumentException("The picture has no pixels.");
            using (var file = new MemoryStream())
            {
                file.Write(new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G', 13, 10, 26, 10 }, 0, 8);
                var head = new byte[13];
                FrmPicture.Be(head, 0, width, 4);
                FrmPicture.Be(head, 4, height, 4);
                head[8] = 8;
                head[9] = (byte)(holes ? 6 : 2);
                Chunk(file, "IHDR", head);
                Chunk(file, "IDAT", Packed(pixels, width, height, holes));
                Chunk(file, "IEND", new byte[0]);
                return file.ToArray();
            }
        }

        private static byte[] Packed(uint[] pixels, int width, int height, bool holes)
        {
            uint a = 1, b = 0;
            using (var packed = new MemoryStream())
            {
                packed.WriteByte(0x78);
                packed.WriteByte(0x9C);
                using (var deflate = new DeflateStream(packed, CompressionLevel.Optimal, true))
                {
                    // Every row starts with the number of its filter: 0, none.
                    var row = new byte[1 + width * (holes ? 4 : 3)];
                    for (int y = 0; y < height; y++)
                    {
                        int at = 1;
                        for (int x = 0; x < width; x++)
                        {
                            uint c = pixels[y * width + x];
                            row[at++] = (byte)(c >> 16);
                            row[at++] = (byte)(c >> 8);
                            row[at++] = (byte)c;
                            if (holes) row[at++] = (byte)(c >> 24);
                        }
                        foreach (byte v in row) { a = (a + v) % 65521; b = (b + a) % 65521; }
                        deflate.Write(row, 0, row.Length);
                    }
                }
                var sum = new byte[4];
                FrmPicture.Be(sum, 0, unchecked((int)(b << 16 | a)), 4);
                packed.Write(sum, 0, 4);
                return packed.ToArray();
            }
        }

        private static void Chunk(Stream file, string kind, byte[] data)
        {
            byte[] name = Encoding.ASCII.GetBytes(kind);
            var number = new byte[4];
            FrmPicture.Be(number, 0, data.Length, 4);
            file.Write(number, 0, 4);
            file.Write(name, 0, 4);
            file.Write(data, 0, data.Length);
            FrmPicture.Be(number, 0, unchecked((int)~Sum(Sum(0xFFFFFFFF, name), data)), 4);
            file.Write(number, 0, 4);
        }

        private static uint Sum(uint crc, byte[] data)
        {
            foreach (byte v in data) crc = table[(crc ^ v) & 0xFF] ^ crc >> 8;
            return crc;
        }

        private static uint[] MakeTable()
        {
            var t = new uint[256];
            for (uint n = 0; n < 256; n++)
            {
                uint c = n;
                for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ c >> 1 : c >> 1;
                t[n] = c;
            }
            return t;
        }
    }
}
