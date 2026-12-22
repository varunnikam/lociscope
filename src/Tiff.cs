using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace Lociscope
{
    /// <summary>Reads microscope TIFF files at full depth. Windows itself reduces 16-bit pictures to 8 bits.
    /// Supports 8 and 16 bit, grey or RGB, one or many pages, stored plain or packed with LZW or Deflate.</summary>
    public class Tiff
    {
        public class Page
        {
            public int Width, Height, Samples, Bits;
            public ushort[][] Planes; // one array per sample
        }

        public readonly List<Page> Pages = new List<Page>();
        public string Description = "";

        private const int MaxPixels = 100000000;
        private byte[] d;
        private bool little;

        public static bool LooksLikeTiff(byte[] b)
        {
            return b.Length > 8 && ((b[0] == 'I' && b[1] == 'I' && b[2] == 42 && b[3] == 0) || (b[0] == 'M' && b[1] == 'M' && b[2] == 0 && b[3] == 42));
        }

        public static Tiff Read(byte[] data)
        {
            if (!LooksLikeTiff(data)) throw new IOException("This is not a TIFF file that can be read here.");
            Tiff t = new Tiff();
            t.d = data;
            t.little = data[0] == 'I';
            try
            {
                HashSet<long> seen = new HashSet<long>();
                long at = t.U32(4);
                while (at != 0 && seen.Add(at) && t.Pages.Count < 64) at = t.ReadPage(at);
            }
            catch (IndexOutOfRangeException) { throw new IOException("The TIFF file is damaged or cut off."); }
            catch (ArgumentException) { throw new IOException("The TIFF file is damaged or cut off."); }
            catch (InvalidDataException) { throw new IOException("The TIFF file is damaged or cut off."); }
            t.d = null;
            if (t.Pages.Count == 0) throw new IOException("The TIFF file has no picture in it.");
            return t;
        }

        private int U16(long p) { return little ? d[p] | d[p + 1] << 8 : d[p] << 8 | d[p + 1]; }
        private uint U32(long p)
        {
            return little ? (uint)(d[p] | d[p + 1] << 8 | d[p + 2] << 16 | d[p + 3] << 24)
                          : (uint)(d[p] << 24 | d[p + 1] << 16 | d[p + 2] << 8 | d[p + 3]);
        }

        private long ReadPage(long at)
        {
            int n = U16(at);
            Dictionary<int, long[]> tags = new Dictionary<int, long[]>();
            for (int i = 0; i < n; i++)
            {
                long e = at + 2 + 12 * i;
                int tag = U16(e), type = U16(e + 2);
                long count = U32(e + 4);
                int size = type == 3 ? 2 : type == 4 ? 4 : type == 1 || type == 2 ? 1 : 0;
                if (size == 0 || count > d.Length) continue;
                long p = size * count <= 4 ? e + 8 : U32(e + 8);
                if (tag == 270)
                {
                    if (Pages.Count == 0) Description = Encoding.UTF8.GetString(d, (int)p, (int)count).TrimEnd('\0');
                    continue;
                }
                long[] v = new long[count];
                for (int k = 0; k < count; k++) v[k] = size == 2 ? (long)U16(p + 2 * k) : size == 4 ? (long)U32(p + 4 * k) : (long)d[p + k];
                tags[tag] = v;
            }
            long next = U32(at + 2 + 12 * n);

            Page g = new Page();
            g.Width = (int)One(tags, 256, 0);
            g.Height = (int)One(tags, 257, 0);
            g.Samples = (int)One(tags, 277, 1);
            g.Bits = (int)One(tags, 258, 1);
            long compression = One(tags, 259, 1), planar = One(tags, 284, 1), predictor = One(tags, 317, 1);
            if (g.Width <= 0 || g.Height <= 0 || (long)g.Width * g.Height > MaxPixels) throw new IOException("The picture is empty or too large.");
            if ((One(tags, 254, 0) & 1) != 0) return next; // a thumbnail
            if (tags.ContainsKey(322)) throw new IOException("This TIFF is stored in tiles. Please save it again as a normal TIFF, for example in ImageJ.");
            if (g.Bits != 8 && g.Bits != 16) throw new IOException("Only 8-bit and 16-bit TIFF files can be read. This one has " + g.Bits + " bits.");
            if (One(tags, 339, 1) != 1) throw new IOException("This TIFF holds decimal or signed numbers. Please save it as 16-bit.");
            if (g.Samples < 1 || g.Samples > 8) throw new IOException("This TIFF has too many samples per pixel.");
            if (!tags.ContainsKey(273)) throw new IOException("The TIFF file is damaged or cut off.");

            long photometric = One(tags, 262, 1);
            if (photometric == 3 || photometric == 6) throw new IOException("This TIFF uses a colour table or JPEG colours. Please save it as RGB or grey.");
            int bytes = g.Bits / 8, perPlane = planar == 2 ? 1 : g.Samples;
            long rowsPerStrip = Math.Min(One(tags, 278, g.Height), g.Height);
            long[] offsets = tags[273], counts = tags.ContainsKey(279) ? tags[279] : null;
            g.Planes = new ushort[g.Samples][];
            for (int s = 0; s < g.Samples; s++) g.Planes[s] = new ushort[g.Width * g.Height];
            int stripsPerPlane = (int)((g.Height + rowsPerStrip - 1) / rowsPerStrip), rowBytes = g.Width * perPlane * bytes;

            for (int strip = 0; strip < offsets.Length; strip++)
            {
                int plane = planar == 2 ? strip / stripsPerPlane : 0;
                int firstRow = (int)((planar == 2 ? strip % stripsPerPlane : strip) * rowsPerStrip);
                if (plane >= g.Samples || firstRow >= g.Height) break;
                int rows = (int)Math.Min(rowsPerStrip, g.Height - firstRow);
                int length = counts == null ? rows * rowBytes : (int)counts[strip];
                byte[] raw = Unpack((int)offsets[strip], length, rows * rowBytes, compression);
                for (int y = 0; y < rows; y++)
                {
                    int row = y * rowBytes, target = (firstRow + y) * g.Width;
                    for (int x = 0; x < g.Width; x++)
                        for (int s = 0; s < perPlane; s++)
                        {
                            int i = row + (x * perPlane + s) * bytes;
                            int v = bytes == 1 ? raw[i] : little ? raw[i] | raw[i + 1] << 8 : raw[i] << 8 | raw[i + 1];
                            ushort[] to = g.Planes[plane + s];
                            if (predictor == 2 && x > 0) v = (v + to[target + x - 1]) & (bytes == 1 ? 255 : 65535);
                            to[target + x] = (ushort)v;
                        }
                }
            }
            if (photometric == 0) // white is zero
                foreach (ushort[] p in g.Planes)
                    for (int i = 0; i < p.Length; i++) p[i] = (ushort)((g.Bits == 8 ? 255 : 65535) - p[i]);
            Pages.Add(g);
            return next;
        }

        private static long One(Dictionary<int, long[]> tags, int tag, long otherwise)
        {
            long[] v;
            return tags.TryGetValue(tag, out v) && v.Length > 0 ? v[0] : otherwise;
        }

        private byte[] Unpack(int offset, int length, int expected, long compression)
        {
            byte[] result = new byte[expected];
            if (compression == 1) Array.Copy(d, offset, result, 0, Math.Min(expected, length));
            else if (compression == 5) Lzw(offset, length, result);
            else if (compression == 8 || compression == 32946)
            {
                using (MemoryStream m = new MemoryStream(d, offset + 2, length - 2)) // skip the zlib header
                using (DeflateStream z = new DeflateStream(m, CompressionMode.Decompress))
                {
                    int got = 0, n;
                    while (got < expected && (n = z.Read(result, got, expected - got)) > 0) got += n;
                }
            }
            else throw new IOException("This TIFF is compressed in a way that cannot be read here (type " + compression + "). Please save it without compression.");
            return result;
        }

        private void Lzw(int offset, int length, byte[] result)
        {
            int[] prefix = new int[4097];
            byte[] last = new byte[4097];
            int[] size = new int[4097];
            for (int i = 0; i < 256; i++) { prefix[i] = -1; last[i] = (byte)i; size[i] = 1; }
            int next = 258, width = 9, previous = -1, at = 0, bits = 0, have = 0, p = offset, end = Math.Min(d.Length, offset + length);
            while (at < result.Length)
            {
                while (have < width) { if (p >= end) return; bits = (bits << 8 | d[p++]) & 0xFFFFFF; have += 8; }
                int code = (bits >> (have - width)) & ((1 << width) - 1);
                have -= width;
                if (code == 257) return;
                if (code == 256) { next = 258; width = 9; previous = -1; continue; }
                if (code > next || (code == next && previous < 0)) throw new InvalidDataException();
                int source = code < next ? code : previous;
                int n = size[source], total = code < next ? n : n + 1;
                int c = source;
                for (int i = n - 1; i >= 0; i--) { if (at + i < result.Length) result[at + i] = last[c]; if (i > 0) c = prefix[c]; }
                byte first = last[c];
                if (total > n && at + n < result.Length) result[at + n] = first;
                at += total;
                if (previous >= 0 && next < 4096) { prefix[next] = previous; last[next] = first; size[next] = size[previous] + 1; next++; }
                if (next >= 2047) width = 12; else if (next >= 1023) width = 11; else if (next >= 511) width = 10; else width = 9;
                previous = code;
            }
        }
    }
}
