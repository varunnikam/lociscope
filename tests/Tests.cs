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
            RealPicture(Path.Combine(data, "published.png"));
            PatchyNucleus(args.Length > 1 ? args[1] : Path.Combine("src", "example.png"));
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
            Nuclei();
            Counting();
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

        /// <summary>Counted by eye: two red signals, and two green ones, of which one has come apart into several spots.</summary>
        private static void PatchyNucleus(string file)
        {
            Picture p = Picture.Open(file);
            Check(Analysis.GuessMaterial(p, All(p)) == Material.Nuclei, "a patchy nucleus is recognised as one");
            Result r = Analysis.Run(p, All(p), Material.Nuclei);
            List<DnaObject> used = r.Objects.FindAll(delegate(DnaObject o) { return !o.Ignored; });
            Check(used.Count == 1 && r.Objects.Count == 1, "a patchy nucleus stays in one piece, found " + r.Objects.Count);
            Check(used.Count == 1 && Scoring.Pattern(p, r, used[0]) == "2R2G", "and has the pattern counted by eye");
            Check(Of(r, "Green").Count == 4, "with a split green signal");
            Result two = Analysis.Run(Picture.Open(Path.Combine("tests", "data", "published.png")), new Rectangle(0, 0, 537, 369), Material.Nuclei);
            Check(two.Objects.FindAll(delegate(DnaObject o) { return !o.Ignored; }).Count == 2, "two nuclei that touch are not mended into one");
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

        /// <summary>A raw picture with DNA, green and red planes. Nuclei are x, y, radius; spots are x, y.</summary>
        private static Picture Cells(int w, int h, int[,] cells, int[,] red, int[,] green)
        {
            ushort[] dna = Plane(w, h, 200), g = Plane(w, h, 200), r = Plane(w, h, 200);
            for (int i = 0; i < cells.GetLength(0); i++)
                for (int y = Math.Max(0, cells[i, 1] - cells[i, 2]); y <= Math.Min(h - 1, cells[i, 1] + cells[i, 2]); y++)
                    for (int x = Math.Max(0, cells[i, 0] - cells[i, 2]); x <= Math.Min(w - 1, cells[i, 0] + cells[i, 2]); x++)
                        if ((x - cells[i, 0]) * (x - cells[i, 0]) + (y - cells[i, 1]) * (y - cells[i, 1]) <= cells[i, 2] * cells[i, 2]) dna[y * w + x] = 6000;
            for (int i = 0; i < red.GetLength(0); i++) Disc(r, w, red[i, 0], red[i, 1], 3, 8000);
            for (int i = 0; i < green.GetLength(0); i++) Disc(g, w, green[i, 0], green[i, 1], 3, 8000);
            string file = Path.Combine(Path.GetTempPath(), "lociscope-" + Guid.NewGuid().ToString("N") + ".tif");
            File.WriteAllBytes(file, Write16(w, h, "", dna, g, r));
            Picture p = Picture.Open(file);
            File.Delete(file);
            return p;
        }

        private static DnaObject At(Picture p, Result r, int x, int y) { int n = r.ObjectMap[y * p.Width + x]; return n == 0 ? null : r.Objects[n - 1]; }

        private static void Nuclei()
        {
            // 1: two red and two green. 2: one red, one green. 3 and 4 touch. 5 is cut off by the edge. 6 is dirt.
            int[,] cells = { { 70, 70, 32 }, { 190, 70, 32 }, { 80, 200, 32 }, { 134, 200, 32 }, { 290, 200, 32 }, { 240, 140, 7 } };
            int[,] red = { { 55, 60 }, { 85, 60 }, { 190, 55 }, { 70, 200 } }, green = { { 55, 85 }, { 85, 85 }, { 190, 88 }, { 145, 200 } };
            Picture p = Cells(300, 260, cells, red, green);
            Check(p.Dna != null && Scoring.Probes(p).Count == 2 && Scoring.Probes(p)[0].Colour == "Red", "red is written before green");
            Result r = Analysis.Run(p, All(p), Material.Nuclei);
            DnaObject one = At(p, r, 70, 70), two = At(p, r, 190, 70), three = At(p, r, 80, 200), four = At(p, r, 134, 200), five = At(p, r, 290, 200), six = At(p, r, 240, 140);
            Check(one != null && !one.Ignored && Scoring.Pattern(p, r, one) == "2R2G", "a normal nucleus is 2R2G");
            Check(two != null && !two.Ignored && Scoring.Pattern(p, r, two) == "1R1G", "a nucleus with one of each is 1R1G");
            Check(three != null && four != null && three != four, "two touching nuclei are taken apart");
            Check(three != four && Scoring.Pattern(p, r, three) == "1R0G" && Scoring.Pattern(p, r, four) == "0R1G", "each touching nucleus keeps its own signals");
            Check(five != null && five.Ignored && five.Problem == Scoring.Edge, "a nucleus cut off by the edge is left out");
            Check(six == null || six.Problem == Scoring.Small, "dirt is left out");
            Check(Math.Abs(Scoring.Hull(one.Outline) - one.Area) < one.Area * 0.05, "the outline of a round nucleus holds its area");

            Signal gone = r.Signals.Find(delegate(Signal s) { return s.On == two && s.Channel.Colour == "Red"; });
            gone.Ignored = true;
            Check(Scoring.Pattern(p, r, two) == "0R1G", "an unticked signal is not in the pattern");
            Sheet sheet = Tally.Read(p, r, "a.tif", false);
            Check(sheet.Patterns.Count + sheet.LeftOut == r.Objects.Count && sheet.Patterns.Contains("2R2G"), "a picture is added with its nuclei");

            r.Signals.Remove(gone);
            Signal back = Analysis.AddAt(p, r, 192, 56);
            Check(back != null && back.Channel.Colour == "Red" && back.On == two && Math.Abs(back.X - 190.5) < 1 && Math.Abs(back.Y - 55.5) < 1, "a missed signal is added by pointing at it");
            Check(Scoring.Pattern(p, r, two) == "1R1G" && Analysis.AddAt(p, r, 192, 56) == null, "and only once");
            Check(Analysis.AddAt(p, r, 230, 30) == null && Analysis.AddAt(p, r, -5, 9999) == null, "nothing is added where there is nothing");

            // Signals of very different brightness, one at the rim, and a very bright speck of dirt beside the nuclei.
            Picture weak = Cells(420, 140, new int[,] { { 60, 70, 34 }, { 160, 70, 34 }, { 260, 70, 34 }, { 360, 70, 34 } },
                new int[,] { { 50, 60 }, { 70, 85 }, { 150, 60 }, { 170, 85 }, { 260, 35 }, { 270, 85 }, { 350, 60 }, { 370, 85 } }, new int[0, 2]);
            Channel wr = weak.Channels.Find(delegate(Channel k) { return k.Colour == "Red"; });
            for (int y = 0; y < 140; y++)
                for (int x = 0; x < 420; x++)
                {
                    if (weak.Dna.Data[y * 420 + x] > 3000) wr.Data[y * 420 + x] += 400; // the nuclei glow a little
                    if (y > 75 && wr.Data[y * 420 + x] > 6000) wr.Data[y * 420 + x] -= 4000;
                    if ((x - 210) * (x - 210) + (y - 15) * (y - 15) < 12) wr.Data[y * 420 + x] = 60000;
                }
            Result wk = Analysis.Run(weak, All(weak), Material.Nuclei);
            string got = "";
            foreach (int x in new int[] { 60, 160, 260, 360 }) got += Scoring.Pattern(weak, wk, At(weak, wk, x, 70)) + " ";
            Check(got.Replace("0G", "") == "2R 2R 2R 2R ", "weak signals and signals at the rim are found beside bright dirt, " + got);

            // An L shape is not a nucleus that can be counted.
            Picture bent = Cells(400, 260, new int[,] { { 60, 60, 30 }, { 160, 60, 30 }, { 260, 60, 30 } }, new int[0, 2], new int[0, 2]);
            for (int y = 130; y < 220; y++) for (int x = 60; x < 150; x++) if (x < 85 || y > 195) bent.Dna.Data[y * 400 + x] = 6000;
            Result br = Analysis.Run(bent, All(bent), Material.Nuclei);
            DnaObject l = At(bent, br, 70, 210);
            Check(l != null && l.Ignored, "a bent shape is left out");

            // Split signals and probe types. All signals are 7 pixels wide.
            int[,] row = { { 60, 60, 40 }, { 170, 60, 40 }, { 280, 60, 40 } };
            // 1: a split red (gap 2). 2: red and green touching. 3: red and green 9 pixels apart, edge to edge.
            Picture q = Cells(340, 120, row, new int[,] { { 45, 50 }, { 54, 50 }, { 60, 80 }, { 170, 50 }, { 150, 75 }, { 270, 60 } }, new int[,] { { 40, 70 }, { 80, 60 }, { 177, 50 }, { 190, 75 }, { 286, 60 } });
            Result qr = Analysis.Run(q, All(q), Material.Nuclei);
            DnaObject a = At(q, qr, 60, 60), b = At(q, qr, 170, 60), c = At(q, qr, 280, 60);
            Check(Scoring.Pattern(q, qr, a) == "2R2G", "a split signal counts once, " + Scoring.Pattern(q, qr, a));
            qr.JoinSplit = false;
            Check(Scoring.Pattern(q, qr, a) == "3R2G", "or twice, if chosen");
            qr.JoinSplit = true;
            qr.Kind = ProbeKind.Fusion;
            Check(Scoring.Pattern(q, qr, b) == "1R1G1F" && Scoring.Pattern(q, qr, c) == "1R1G0F", "fusion: only touching colours, " + Scoring.Pattern(q, qr, b) + " " + Scoring.Pattern(q, qr, c));
            qr.Kind = ProbeKind.BreakApart;
            Check(Scoring.Pattern(q, qr, b) == "1R1G1F" && Scoring.Pattern(q, qr, c) == "0R0G1F", "break-apart: a short gap is not a break, " + Scoring.Pattern(q, qr, c));
            q.Channels.Find(delegate(Channel k) { return k.Colour == "Green"; }).Used = false;
            Check(Scoring.Pattern(q, qr, b) == "2R0F" && Analysis.Run(q, All(q), Material.Nuclei).Signals.TrueForAll(delegate(Signal s) { return s.Channel.Colour == "Red"; }), "a colour without a probe is not read");
        }

        private static Sheet Page(string path, bool control, params object[] patternsAndCounts)
        {
            Sheet s = new Sheet();
            s.Path = s.File = path;
            s.Control = control;
            for (int i = 0; i < patternsAndCounts.Length; i += 2) for (int k = 0; k < (int)patternsAndCounts[i + 1]; k++) s.Patterns.Add((string)patternsAndCounts[i]);
            return s;
        }

        private static void Counting()
        {
            // The worked numbers of a binomial table: chance 1.3%, 95% one-sided.
            Check(Scoring.Cutoff(100, 0.013, 0.95) == 3 && Scoring.Cutoff(200, 0.013, 0.95) == 5 && Scoring.Cutoff(500, 0.013, 0.95) == 11, "cutoffs match CRITBINOM");
            Check(Scoring.Cutoff(20, 0.5, 0.95) == 14 && Scoring.Cutoff(0, 0.5, 0.95) == 0 && Scoring.Cutoff(9, 0, 0.95) == 0 && Scoring.Cutoff(9, 1, 0.95) == 9, "cutoffs at the ends");
            Check(Scoring.Cutoff(20000, 0.5, 0.95) == 10116, "a cutoff for very many nuclei, " + Scoring.Cutoff(20000, 0.5, 0.95));
            Tally t = new Tally();
            t.Add(Page("s1", false, "2R2G", 90, "1R1G1F", 6, "2R1G", 4));
            Check(t.Lines()[0].Cutoff == -1 && !t.Lines()[1].Above && t.Cautions().Count == 1, "no cutoff without controls");
            t.Add(Page("c1", true, "2R2G", 987, "2R1G", 13));
            List<Tally.Line> l = t.Lines();
            Check(l.Count == 3 && l[0].Pattern == "2R2G" && l[0].Usual && !l[0].Above, "the usual pattern is never above the cutoff");
            Check(l[1].Pattern == "1R1G1F" && l[1].Cutoff == 1 && l[1].Above, "a pattern that the controls do not have");
            Check(l[2].Pattern == "2R1G" && l[2].Cutoff == 3 && l[2].Above, "four are above a cutoff of three");
            t.Add(Page("S1", false, "2R2G", 97, "2R1G", 3));
            Check(t.Sheets.Count == 2 && t.Nuclei(false) == 100 && !t.Lines()[1].Above, "a picture added again replaces the first, and three are within the cutoff");
            t.Add(Page("s2", false, "2R1M", 3));
            Check(t.Cautions().Exists(delegate(string c) { return c.Contains("cannot be added up"); }), "pictures with other dyes are not mixed quietly");
            Check(Report.TallyTable(t).Contains("2R1G,3,"), "the table of many pictures is written");

            List<string[]> g = Picture.Group(new string[] { "/a/s1_DAPI.tif", "/a/s1_FITC.tif", "/a/s2_DAPI.tif", "/a/s2_FITC.tif", "/a/cell 1.tif", "/a/cell 2.tif", "/b/s1_DAPI.tif", "/a/x_C1.tif", "/a/x_C2.tif" });
            Check(g.Count == 6 && g[0].Length == 2 && g[1].Length == 2 && g[2].Length == 1 && g[5].Length == 2, "files of one picture are put together, " + g.Count);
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
