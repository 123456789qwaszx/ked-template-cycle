using System;
using System.IO;
using System.IO.Compression;

namespace Ked.ProjectUI
{
    // Launcher DialoguePicture와 같은 행·청크 검증. Unity의 DeflateStream에는 zlib 포장을 제거해 준다.
    internal static class DialoguePng
    {
        private static readonly uint[] Crc = Table();
        private static uint[] Table()
        {
            var table = new uint[256];
            for (uint i = 0; i < table.Length; i++)
            {
                uint x = i;
                for (int j = 0; j < 8; j++) x = (x >> 1) ^ ((x & 1) == 0 ? 0u : 0xedb88320u);
                table[i] = x;
            }
            return table;
        }
        private static uint Big(byte[] b, int i) =>
            (uint)(b[i] << 24 | b[i+1] << 16 | b[i+2] << 8 | b[i+3]);

        internal static void Validate(byte[] png)
        {
            void Require(bool ok, string why)
            {
                if (!ok) throw new InvalidDataException("PNG " + why);
            }
            Require(png.Length >= 8 && Big(png,0) == 0x89504e47 && Big(png,4) == 0x0d0a1a0a, "signature invalid");
            int stride = 0, rows = 0;
            bool ended = false, closed = false, palette = false;
            using var compressed = new MemoryStream();
            for (int i = 8; i <= png.Length - 12;)
            {
                int n = (int)Big(png, i);
                Require(n >= 0 && n <= png.Length - i - 12, "chunk length invalid");
                uint crc = uint.MaxValue;
                for (int j = i + 4; j < i + 8 + n; j++) crc = Crc[(crc ^ png[j]) & 255] ^ (crc >> 8);
                Require(~crc == Big(png, i + 8 + n), "CRC mismatch");
                uint type = Big(png, i + 4);
                int data = i + 8;
                i += 12 + n;
                if (stride == 0)
                {
                    Require(type == 0x49484452 && n == 13, "IHDR missing");
                    int width = (int)Big(png, data);
                    rows = (int)Big(png, data + 4);
                    int color = png[data + 9];
                    Require(width > 0 && width <= 4096 && rows > 0 && rows <= 2048, "dimensions exceed 4096x2048");
                    Require(png[data+8] == 8 && (color == 2 || color == 6) &&
                        (png[data+10] | png[data+11] | png[data+12]) == 0, "requires non-interlaced 8-bit RGB or RGBA");
                    stride = 1 + width * (color == 2 ? 3 : 4);
                }
                else if (type == 0x49444154)
                {
                    Require(!closed, "nonconsecutive IDAT");
                    compressed.Write(png, data, n);
                }
                else if (type == 0x49454e44)
                {
                    Require(n == 0 && i == png.Length, "invalid end");
                    ended = true;
                    break;
                }
                else
                {
                    closed |= compressed.Length != 0;
                    if (type == 0x504c5445)
                    {
                        Require(!palette && !closed && n >= 3 && n <= 768 && n % 3 == 0, "palette invalid");
                        palette = true;
                    }
                    else Require(type != 0x6163544c && (type & 0x20000000) != 0, "animated or unsupported chunk");
                }
            }
            Require(ended, "IEND missing");
            var bytes = compressed.GetBuffer();
            int length = (int)compressed.Length;
            Require(length >= 6 && (bytes[0] & 15) == 8 && bytes[0] <= 120 && (bytes[1] & 32) == 0 &&
                ((bytes[0] << 8) + bytes[1]) % 31 == 0, "zlib header invalid");
            using var stream = new MemoryStream(bytes, 2, length - 6, false);
            using var deflate = new DeflateStream(stream, CompressionMode.Decompress);
            var row = new byte[stride];
            uint a = 1, b = 0;
            for (int y = 0; y < rows; y++)
            {
                for (int start = 0; start < stride;)
                {
                    int read = deflate.Read(row, start, stride - start);
                    Require(read > 0, "incomplete row");
                    start += read;
                }
                Require(row[0] <= 4, "filter invalid");
                foreach (var v in row) { a = (a + v) % 65521; b = (b + a) % 65521; }
            }
            Require(deflate.ReadByte() == -1 && Big(bytes, length - 4) == (b << 16 | a), "data checksum invalid");
        }
    }
}
