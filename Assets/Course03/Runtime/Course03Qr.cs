using System;
using System.Text;
using UnityEngine;

namespace KartUnity.Courses
{
    // Minimal QR Code encoder for the phone-controller address: byte mode, error correction level L,
    // versions 1-5 (up to 106 bytes, a single Reed-Solomon block each). Follows ISO/IEC 18004.
    public static class Course03Qr
    {
        static readonly int[] DataCodewords = { 0, 19, 34, 55, 80, 108 };
        static readonly int[] EccCodewords = { 0, 7, 10, 15, 20, 26 };

        public static bool[,] Encode(string text)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(text);
            int version = 1;
            while (version <= 5 && 4 + 8 + bytes.Length * 8 > DataCodewords[version] * 8) version++;
            if (version > 5) throw new ArgumentException("Text too long for the controller QR code");
            int size = 17 + 4 * version, capacity = DataCodewords[version] * 8;

            // Data bits: byte mode, 8-bit count, payload, terminator, byte padding, pad codewords.
            var bits = new System.Collections.Generic.List<bool>();
            void Append(int value, int length) { for (int i = length - 1; i >= 0; i--) bits.Add(((value >> i) & 1) != 0); }
            Append(0b0100, 4); Append(bytes.Length, 8);
            foreach (byte b in bytes) Append(b, 8);
            Append(0, Math.Min(4, capacity - bits.Count));
            Append(0, (8 - bits.Count % 8) % 8);
            for (int pad = 0xEC; bits.Count < capacity; pad ^= 0xEC ^ 0x11) Append(pad, 8);
            var data = new byte[DataCodewords[version]];
            for (int i = 0; i < bits.Count; i++) if (bits[i]) data[i >> 3] |= (byte)(0x80 >> (i & 7));
            byte[] ecc = Remainder(data, Divisor(EccCodewords[version]));
            var codewords = new byte[data.Length + ecc.Length];
            data.CopyTo(codewords, 0); ecc.CopyTo(codewords, data.Length);

            var modules = new bool[size, size];      // [row, column]
            var function = new bool[size, size];
            void Set(int x, int y, bool dark) { modules[y, x] = dark; function[y, x] = true; }
            for (int i = 0; i < size; i++) { Set(6, i, i % 2 == 0); Set(i, 6, i % 2 == 0); }
            void Finder(int cx, int cy)
            {
                for (int dy = -4; dy <= 4; dy++)
                    for (int dx = -4; dx <= 4; dx++)
                    {
                        int dist = Math.Max(Math.Abs(dx), Math.Abs(dy)), x = cx + dx, y = cy + dy;
                        if (x >= 0 && x < size && y >= 0 && y < size) Set(x, y, dist != 2 && dist != 4);
                    }
            }
            Finder(3, 3); Finder(size - 4, 3); Finder(3, size - 4);
            if (version >= 2)
                for (int dy = -2; dy <= 2; dy++)
                    for (int dx = -2; dx <= 2; dx++) Set(size - 7 + dx, size - 7 + dy, Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1);
            DrawFormat(0, Set, size);                  // reserve the format areas

            // Codeword placement in the two-column zigzag, skipping the vertical timing column.
            int bit = 0;
            for (int right = size - 1; right >= 1; right -= 2)
            {
                if (right == 6) right = 5;
                for (int vert = 0; vert < size; vert++)
                    for (int j = 0; j < 2; j++)
                    {
                        int x = right - j;
                        bool upward = ((right + 1) & 2) == 0;
                        int y = upward ? size - 1 - vert : vert;
                        if (function[y, x] || bit >= codewords.Length * 8) continue;
                        modules[y, x] = ((codewords[bit >> 3] >> (7 - (bit & 7))) & 1) != 0;
                        bit++;
                    }
            }

            // Pick the mask with the lowest penalty.
            bool[,] best = null; int bestPenalty = int.MaxValue;
            for (int mask = 0; mask < 8; mask++)
            {
                var candidate = (bool[,])modules.Clone();
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                        if (!function[y, x] && MaskBit(mask, x, y)) candidate[y, x] = !candidate[y, x];
                DrawFormat(mask, (x, y, dark) => candidate[y, x] = dark, size);
                int penalty = Penalty(candidate, size);
                if (penalty < bestPenalty) { bestPenalty = penalty; best = candidate; }
            }
            return best;
        }

        static void DrawFormat(int mask, Action<int, int, bool> set, int size)
        {
            int data = 1 << 3 | mask;                  // level L = 01
            int rem = data;
            for (int i = 0; i < 10; i++) rem = (rem << 1) ^ ((rem >> 9) * 0x537);
            int bits = (data << 10 | rem) ^ 0x5412;
            bool B(int i) => ((bits >> i) & 1) != 0;
            for (int i = 0; i <= 5; i++) set(8, i, B(i));
            set(8, 7, B(6)); set(8, 8, B(7)); set(7, 8, B(8));
            for (int i = 9; i < 15; i++) set(14 - i, 8, B(i));
            for (int i = 0; i < 8; i++) set(size - 1 - i, 8, B(i));
            for (int i = 8; i < 15; i++) set(8, size - 15 + i, B(i));
            set(8, size - 8, true);                    // dark module
        }

        static bool MaskBit(int mask, int x, int y)
        {
            switch (mask)
            {
                case 0: return (x + y) % 2 == 0;
                case 1: return y % 2 == 0;
                case 2: return x % 3 == 0;
                case 3: return (x + y) % 3 == 0;
                case 4: return (x / 3 + y / 2) % 2 == 0;
                case 5: return x * y % 2 + x * y % 3 == 0;
                case 6: return (x * y % 2 + x * y % 3) % 2 == 0;
                default: return ((x + y) % 2 + x * y % 3) % 2 == 0;
            }
        }

        static int Penalty(bool[,] m, int size)
        {
            int score = 0, dark = 0;
            for (int pass = 0; pass < 2; pass++)
                for (int a = 0; a < size; a++)
                {
                    int run = 1;
                    for (int b = 1; b <= size; b++)
                    {
                        bool same = b < size && Get(m, pass, a, b) == Get(m, pass, a, b - 1);
                        if (same) { run++; continue; }
                        if (run >= 5) score += run - 2;
                        run = 1;
                    }
                    for (int b = 0; b + 10 < size; b++)
                    {
                        bool f1 = Get(m, pass, a, b) && !Get(m, pass, a, b + 1) && Get(m, pass, a, b + 2) && Get(m, pass, a, b + 3) && Get(m, pass, a, b + 4) && !Get(m, pass, a, b + 5) && Get(m, pass, a, b + 6);
                        if (f1 && !Get(m, pass, a, b + 7) && !Get(m, pass, a, b + 8) && !Get(m, pass, a, b + 9) && !Get(m, pass, a, b + 10)) score += 40;
                        bool f2 = Get(m, pass, a, b + 4) && !Get(m, pass, a, b + 5) && Get(m, pass, a, b + 6) && Get(m, pass, a, b + 7) && Get(m, pass, a, b + 8) && !Get(m, pass, a, b + 9) && Get(m, pass, a, b + 10);
                        if (f2 && !Get(m, pass, a, b) && !Get(m, pass, a, b + 1) && !Get(m, pass, a, b + 2) && !Get(m, pass, a, b + 3)) score += 40;
                    }
                }
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    if (m[y, x]) dark++;
                    if (x < size - 1 && y < size - 1 && m[y, x] == m[y, x + 1] && m[y, x] == m[y + 1, x] && m[y, x] == m[y + 1, x + 1]) score += 3;
                }
            int percent = dark * 100 / (size * size);
            return score + Math.Abs(percent - 50) / 5 * 10;
        }

        static bool Get(bool[,] m, int pass, int a, int b) => pass == 0 ? m[a, b] : m[b, a];

        static byte[] Divisor(int degree)
        {
            var result = new byte[degree];
            result[degree - 1] = 1;
            int root = 1;
            for (int i = 0; i < degree; i++)
            {
                for (int j = 0; j < degree; j++)
                {
                    result[j] = Multiply(result[j], root);
                    if (j + 1 < degree) result[j] ^= result[j + 1];
                }
                root = Multiply(root, 0x02);
            }
            return result;
        }

        public static byte[] Remainder(byte[] data, byte[] divisor)
        {
            var result = new byte[divisor.Length];
            foreach (byte b in data)
            {
                int factor = b ^ result[0];
                Array.Copy(result, 1, result, 0, result.Length - 1);
                result[result.Length - 1] = 0;
                for (int i = 0; i < result.Length; i++) result[i] ^= Multiply(divisor[i], factor);
            }
            return result;
        }

        public static byte[] Ecc(byte[] data, int degree) => Remainder(data, Divisor(degree));

        static byte Multiply(int x, int y)
        {
            int z = 0;
            for (int i = 7; i >= 0; i--)
            {
                z = (z << 1) ^ ((z >> 7) * 0x11D);
                z ^= ((y >> i) & 1) * x;
            }
            return (byte)z;
        }

        // A crisp texture with a 4-module quiet zone, `scale` pixels per module.
        public static Texture2D Texture(string text, int scale = 6)
        {
            var m = Encode(text);
            int size = m.GetLength(0), quiet = 4, px = (size + quiet * 2) * scale;
            var tex = new Texture2D(px, px, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[px * px];
            var light = new Color32(255, 255, 255, 255); var dark = new Color32(46, 52, 64, 255);
            for (int py = 0; py < px; py++)
                for (int pxx = 0; pxx < px; pxx++)
                {
                    int x = pxx / scale - quiet, y = py / scale - quiet;
                    bool on = x >= 0 && y >= 0 && x < size && y < size && m[y, x];
                    pixels[(px - 1 - py) * px + pxx] = on ? dark : light;   // texture rows run bottom-up
                }
            tex.SetPixels32(pixels); tex.Apply(false, false);
            return tex;
        }
    }
}
