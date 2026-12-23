using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;

namespace Lociscope
{
    public static class Tests
    {
        private static int passed, failed;

        private static void Check(bool ok, string name)
        {
            if (ok) passed++;
            else { failed++; Console.WriteLine("FAIL: " + name); }
        }

        private static Rectangle All(Picture p) { return new Rectangle(0, 0, p.Width, p.Height); }

        private static List<Signal> Of(Result r, string colour)
        {
            return r.Signals.FindAll(delegate(Signal s) { return s.Channel.Colour == colour; });
        }

        /// <summary>Writes a plain little-endian 16-bit TIFF, one page for each plane.</summary>
        private static byte[] Write16(int w, int h, string text, params ushort[][] planes)
        {
            MemoryStream m = new MemoryStream();
            BinaryWriter b = new BinaryWriter(m);
            byte[] words = Encoding.UTF8.GetBytes(text + "\0\0\0\0");
            b.Write(new byte[] { 73, 73, 42, 0 });
            b.Write(8 + words.Length);
            b.Write(words);
            for (int p = 0; p < planes.Length; p++)
            {
                int data = (int)m.Position + 2 + 9 * 12 + 4, next = p == planes.Length - 1 ? 0 : data + w * h * 2;
                b.Write((ushort)9);
                int[,] tags = { { 256, 4, 1, w }, { 257, 4, 1, h }, { 258, 3, 1, 16 }, { 259, 3, 1, 1 }, { 262, 3, 1, 1 }, { 270, 2, words.Length, 8 }, { 273, 4, 1, data }, { 277, 3, 1, 1 }, { 279, 4, 1, w * h * 2 } };
                for (int i = 0; i < 9; i++) { b.Write((ushort)tags[i, 0]); b.Write((ushort)tags[i, 1]); b.Write(tags[i, 2]); b.Write(tags[i, 3]); }
                b.Write(next);
                foreach (ushort v in planes[p]) b.Write(v);
            }
            return m.ToArray();
        }

        private static ushort[] Plane(int w, int h, int back) { ushort[] a = new ushort[w * h]; for (int i = 0; i < a.Length; i++) a[i] = (ushort)(back + i * 7 % 13); return a; }

        private static void Disc(ushort[] a, int w, int cx, int cy, int radius, int add)
        {
            for (int y = cy - radius; y <= cy + radius; y++)
                for (int x = cx - radius; x <= cx + radius; x++)
                    if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= radius * radius) a[y * w + x] = (ushort)(a[y * w + x] + add);
        }

        private static int Pattern(int x, int y) { return (x * 37 + y * 101 + x * y % 997) % 4096; }

        public static int Main(string[] args)
        {
            string data = args.Length > 0 ? args[0] : Path.Combine("tests", "data");
            DrawnTest();
            RealPicture(args.Length > 1 ? args[1] : Path.Combine("src", "example.png"));
            SeparateChannels();
            LargeRaw();
            foreach (string f in new string[] { "lzw16.tif", "lzw16-plain.tif", "deflate16.tif" })
            {
                Tiff t = Tiff.Read(File.ReadAllBytes(Path.Combine(data, f)));
                bool same = t.Pages.Count == 1 && t.Pages[0].Width == 120 && t.Pages[0].Height == 90;
                for (int i = 0; same && i < 120 * 90; i++) same = t.Pages[0].Planes[0][i] == Pattern(i % 120, i / 120);
                Check(same, f + " is read exactly");
            }
            Tiff rgb = Tiff.Read(File.ReadAllBytes(Path.Combine(data, "rgb-lzw.tif")));
            bool match = rgb.Pages[0].Samples == 3;
            for (int i = 0; match && i < 120 * 90; i++)
            {
                int v = Pattern(i % 120, i / 120);
                match = rgb.Pages[0].Planes[0][i] == v % 256 && rgb.Pages[0].Planes[1][i] == v / 3 % 256 && rgb.Pages[0].Planes[2][i] == v / 7 % 256;
            }
            Check(match, "a colour TIFF is read exactly");
            Damaged(Path.Combine(data, "lzw16.tif"));
            DyeNames();
            Console.WriteLine(passed + " passed, " + failed + " failed");
            return failed == 0 ? 0 : 1;
        }

        private static void DrawnTest()
        {
            Picture p;
            using (Bitmap b = Drawn.Chromosomes()) p = Picture.FromBitmap(b);
            Check(!p.BlueDna, "grey DNA is recognised");
            Check(Analysis.GuessMaterial(p, All(p)) == Material.Chromosomes, "chromosomes are recognised");
            Result r = Analysis.Run(p, All(p), Material.Chromosomes);
            Check(r.Objects.Count == 8, "all 8 chromosomes are found");
            Check(r.Signals.Count == Drawn.Spots.Count, "no signal too many or too few");
            foreach (Drawn.Spot spot in Drawn.Spots)
            {
                Signal s = Of(r, spot.Colour).Find(delegate(Signal t) { return Math.Abs(t.X - spot.X) < 1.5 && Math.Abs(t.Y - spot.Y) < 1.5; });
                string name = spot.Colour + " at " + spot.X.ToString("0") + "," + spot.Y.ToString("0");
                Check(s != null, name + " is found in the right place");
                if (s == null) continue;
                Check(s.On != null, name + " lies on a chromosome");
                Check(Math.Abs(s.FromEnd - spot.Share) < 0.05, name + " has the right position along it, not " + s.FromEnd);
            }

            Result part = Analysis.Run(p, new Rectangle(0, 0, 180, 150), Material.Chromosomes);
            Check(part.Signals.Count == 1 && part.Objects.Count == 1, "only the chosen area is counted");

            string table = Report.Table(p, r, "a, \"b\".png", false);
            List<List<string>> rows = Csv.Parse(table);
            Check(rows.Count == 6 && rows[1].Count == rows[0].Count && rows[1][0] == "a, \"b\".png", "the table has one line for each signal");
            Check(rows[1][rows[0].IndexOf("dye")] == "FITC" && rows[1][rows[0].IndexOf("dye_source")] == "guess from colour", "a guessed dye is marked as a guess");
            r.Signals[0].Ignored = true;
            Check(Report.Summary(p, r).Contains("FITC (green): 1 signal, 1 on DNA"), "an unticked signal is not counted");
            Check(Csv.Parse(Report.Table(p, r, "x", false))[1][2] == "no", "an unticked signal is marked in the table");

            // The same picture with blue DNA.
            using (Bitmap b = Drawn.Chromosomes())
            {
                for (int y = 0; y < b.Height; y++)
                    for (int x = 0; x < b.Width; x++)
                    {
                        Color c = b.GetPixel(x, y);
                        if (c.R == c.G && c.G == c.B) b.SetPixel(x, y, Color.FromArgb(c.R / 6, c.R / 6, Math.Min(255, c.R * 2)));
                    }
                Picture blue = Picture.FromBitmap(b);
                Check(blue.BlueDna, "blue DNA is recognised");
                Result q = Analysis.Run(blue, All(blue), Material.Chromosomes);
                Check(Of(q, "Green").Count == 2 && Of(q, "Red").Count == 3, "signals on blue DNA (magenta counts as red)");
            }

            using (Bitmap empty = new Bitmap(200, 150))
            {
                Picture none = Picture.FromBitmap(empty);
                Result q = Analysis.Run(none, All(none), Material.Nuclei);
                Check(q.Signals.Count == 0 && q.Objects.Count == 0, "nothing is found in a black picture");
            }
        }

        /// <summary>The paper reports one X (red) and one Y (green) signal in each of the three male cells.</summary>
        private static void RealPicture(string file)
        {
            Picture p = Picture.Open(file);
            Result r = Analysis.Run(p, All(p), Material.Chromosomes);
            Check(p.BlueDna, "real picture: blue DNA is recognised");
            Check(Of(r, "Green").Count == 3 && Of(r, "Red").Count == 3, "real picture: 3 green and 3 red signals, as published");
            Check(r.Signals.TrueForAll(delegate(Signal s) { return s.On != null; }), "real picture: all of them lie on DNA");
        }

        private static void SeparateChannels()
        {
            const int w = 300, h = 240;
            ushort[] dna = Plane(w, h, 200), green = Plane(w, h, 300), red = Plane(w, h, 100);
            Disc(dna, w, 150, 120, 70, 1500);
            Disc(green, w, 150, 120, 5, 1000); // centre
            Disc(green, w, 90, 120, 5, 2000);  // near the edge, twice as bright
            Disc(red, w, 150, 120, 5, 900);    // on top of the first green one
            Disc(red, w, 270, 40, 5, 900);     // outside
            string ome = "<OME><Pixels SizeZ=\"1\" SizeT=\"1\" PhysicalSizeX=\"0.1\" PhysicalSizeXUnit=\"\u00B5m\"><Channel ID=\"0\" Name=\"DAPI\"/><Channel ID=\"1\" Name=\"EGFP\"/><Channel ID=\"2\" Fluor=\"Cy3\" Name=\"x\"/></Pixels></OME>";
            string file = Path.Combine(Path.GetTempPath(), "lociscope-" + Guid.NewGuid().ToString("N") + ".tif");
            File.WriteAllBytes(file, Write16(w, h, ome, dna, green, red));
            Picture p = Picture.Open(file);
            Check(p.Channels.Count == 3 && p.Channels[1].Dye == "GFP" && p.Channels[1].Source == "from the file" && p.Channels[2].Dye == "Cy3", "dye names are read from the file");
            Check(p.Dna == p.Channels[0] && Math.Abs(p.MicronsPerPixel - 0.1) < 1e-9, "the DNA stain and the scale are read from the file");
            Check(Analysis.GuessMaterial(p, All(p)) == Material.Nuclei, "a nucleus is recognised");
            Result r = Analysis.Run(p, All(p), Material.Nuclei);
            List<Signal> g = Of(r, "Green"), d = Of(r, "Red");
            Check(r.Objects.Count == 1 && g.Count == 2 && d.Count == 2, "one nucleus, 2 green, 2 red");
            if (g.Count == 2 && d.Count == 2)
            {
                Signal bright = g[0].X < 120 ? g[0] : g[1], middle = g[0].X < 120 ? g[1] : g[0];
                Signal inside = d[0].X < 200 ? d[0] : d[1], outside = d[0].X < 200 ? d[1] : d[0];
                Check(Math.Abs(bright.Peak / middle.Peak - 2) < 0.05, "a signal twice as bright measures twice as bright");
                Check(Math.Abs(middle.Peak - 1000) < 30, "the background is taken off");
                Check(middle.Depth > 0.9 && bright.Depth < 0.25, "centre and edge of the nucleus");
                Check(middle.Touching.Contains(inside) && bright.Touching.Count == 0, "overlapping signals");
                Check(outside.On == null && Report.Where(outside, r.Material, true) == "Outside the nucleus", "a signal outside the nucleus");
                Check(!bright.Clipped, "nothing is overexposed here");
            }
            File.Delete(file);

            // The same dyes as separate files, named by dye.
            string dir = file + "-dir";
            Directory.CreateDirectory(dir);
            string[] names = { "cell1_FITC.tif", "cell1_DAPI.tif", "cell1_Cy5.tif" };
            ushort[][] planes = { green, dna, red };
            List<string> paths = new List<string>();
            for (int i = 0; i < 3; i++) { paths.Add(Path.Combine(dir, names[i])); File.WriteAllBytes(paths[i], Write16(w, h, "", planes[i])); }
            Picture all = Picture.Combine(paths);
            Check(all.Dna == all.Channels[1] && all.Channels[0].Dye == "FITC" && all.Channels[2].Colour == "Magenta", "separate files are named by their file names");
            Check(Analysis.Run(all, All(all), Material.Nuclei).Signals.Count == 4, "separate files give the same signals");
            for (int i = 0; i < 3; i++) File.Move(paths[i], paths[i] = Path.Combine(dir, i + ".tif"));
            Picture plain = Picture.Combine(paths);
            Check(plain.Dna == plain.Channels[1] && plain.Channels[0].Source == "guess from colour", "without names the DNA stain is the one covering most area");

            File.WriteAllBytes(paths[0], Write16(w, h, "ImageJ=1.53\nimages=3\nslices=3\n", dna, dna, dna));
            Check(Refused(paths[0]), "a depth stack is refused");
            File.WriteAllText(paths[0], "hello");
            Check(Refused(paths[0]), "a file that is not a picture is refused");
            Directory.Delete(dir, true);
        }

        /// <summary>A large raw picture with camera noise, small weak spots and one empty channel.</summary>
        private static void LargeRaw()
        {
            const int w = 1600, h = 1400;
            Random random = new Random(3);
            ushort[][] planes = new ushort[3][];
            for (int k = 0; k < 3; k++)
            {
                planes[k] = new ushort[w * h];
                for (int i = 0; i < w * h; i++) planes[k][i] = (ushort)(200 + random.Next(-20, 21) + random.Next(-20, 21));
            }
            for (int i = 0; i < 12; i++) Disc(planes[0], w, 150 + 110 * i, 700, 9, 900);  // small round chromosomes
            for (int i = 0; i < 12; i++) Disc(planes[1], w, 150 + 110 * i, 700, 2, 400);  // 13 pixels each
            string file = Path.Combine(Path.GetTempPath(), "lociscope-" + Guid.NewGuid().ToString("N") + ".tif");
            File.WriteAllBytes(file, Write16(w, h, "", planes));
            Picture p = Picture.Open(file);
            File.Delete(file);
            Check(p.Dna == p.Channels[0], "an empty channel is not taken for the DNA stain");
            Result r = Analysis.Run(p, All(p), Material.Chromosomes);
            Check(r.Objects.Count == 12, "small chromosomes in a large picture, found " + r.Objects.Count);
            Check(Of(r, "Green").Count == 12 && Of(r, "Red").Count == 0, "small weak spots in a large raw picture, found " + r.Signals.Count);
            Check(r.Signals.TrueForAll(delegate(Signal s) { return s.On != null; }), "each of them lies on a chromosome");
        }

        private static bool Refused(string file)
        {
            try { Picture.Open(file); return false; }
            catch (IOException) { return true; }
        }

        private static void Damaged(string file)
        {
            byte[] good = File.ReadAllBytes(file);
            Random random = new Random(1);
            string problem = "";
            for (int i = 0; i < 1500; i++)
            {
                byte[] bad = (byte[])good.Clone();
                if (i % 3 == 0) Array.Resize(ref bad, random.Next(bad.Length));
                else for (int k = 0; k < 4; k++) bad[i % 3 == 1 ? random.Next(200) : random.Next(bad.Length)] = (byte)random.Next(256);
                try { Tiff.Read(bad); }
                catch (IOException) { }
                catch (Exception e) { problem = e.GetType().Name; }
            }
            Check(problem.Length == 0, "damaged files give a message, not a crash: " + problem);
        }

        private static void DyeNames()
        {
            Check(Dye.Find("alexa-fluor 488").Emission == 520 && Dye.Find("eGFP").Name == "GFP" && Dye.Find("nothing") == null, "dye names are found");
            Check(Dye.InFileName("slide 3_Cy3.5").Name != null && Dye.InFileName("DAPI-01").Name == "DAPI" && Dye.InFileName("holiday") == null, "dyes in file names");
            foreach (Dye d in Dye.All) Check(d.Emission == 0 || d.Emission > d.Excitation, d.Name + " glows at a longer wavelength than it takes up");
        }
    }
}
