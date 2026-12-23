using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace Lociscope
{
    /// <summary>One dye as the microscope or the picture's colour gives it.</summary>
    public class Channel
    {
        public string Colour;       // "Red", "Green", ... or "Grey" when a file does not say
        public string Dye = "";     // what the person says it is
        public string Probe = "";
        public bool IsDna;          // the DNA stain, usually DAPI
        public string Source = "guess from colour"; // or "from the file", "set by you"
        public int Sensitivity = 4;
        public bool Used = true;    // false for a colour that holds no probe
        public float[] Data;
        public float Full = 255;    // the brightest value the file can hold
    }

    public class Picture
    {
        public int Width, Height;
        public readonly List<Channel> Channels = new List<Channel>();
        public Bitmap Shown;
        public bool Merged;         // the dyes were worked out from colours
        public string Credit = "";  // for the example picture
        public bool Lossy;          // a JPEG
        public double MicronsPerPixel; // 0 when not known
        public bool BlueDna;        // DNA drawn in blue instead of grey
        private byte[] rgb;         // kept so that the DNA colour can be changed

        public Channel Dna { get { return Channels.Find(delegate(Channel c) { return c.IsDna; }); } }

        /// <summary>The same dyes and settings as another picture, for reading many pictures of one slide.</summary>
        public void SettingsFrom(Picture other)
        {
            SetBlueDna(other.BlueDna);
            foreach (Channel c in Channels)
                foreach (Channel o in other.Channels)
                    if (o.IsDna == c.IsDna && (c.IsDna || o.Colour == c.Colour)) { c.Dye = o.Dye; c.Probe = o.Probe; c.Source = o.Source; c.Sensitivity = o.Sensitivity; c.Used = o.Used; }
        }

        /// <summary>Sorts files into pictures. Files that differ only in a dye or channel name belong together.</summary>
        public static List<string[]> Group(IList<string> files)
        {
            List<string> keys = new List<string>();
            List<List<string>> groups = new List<List<string>>();
            foreach (string f in files)
            {
                string name = Path.GetFileNameWithoutExtension(f).ToLowerInvariant(), key = name;
                foreach (Dye d in Lociscope.Dye.All) if (d.Name.Length >= 3) key = Regex.Replace(key, "(?<![a-z0-9])" + Regex.Escape(d.Name.ToLowerInvariant()).Replace("\\ ", "[ _-]?") + "(?![a-z0-9])", "");
                key = Regex.Replace(key, "(?<![a-z0-9])((c|ch|channel|w)[ _-]?\\d{1,2}|red|green|blue|cyan|magenta|dna)(?![a-z0-9])", "");
                key = Path.GetDirectoryName(f) + "|" + Path.GetExtension(f).ToLowerInvariant() + "|" + (key == name ? "=" : "~") + key;
                int at = key.Contains("|~") ? keys.IndexOf(key) : -1;
                if (at < 0) { keys.Add(key); groups.Add(new List<string>()); at = groups.Count - 1; }
                groups[at].Add(f);
            }
            return groups.ConvertAll<string[]>(delegate(List<string> g) { return g.ToArray(); });
        }

        /// <summary>A colour that holds nothing is not used.</summary>
        private void FindUsed()
        {
            foreach (Channel c in Channels)
            {
                float low, high;
                Analysis.Range(c.Data, out low, out high);
                c.Used = c.IsDna || high - low >= (Merged ? c.Full * 0.08f : 5);
            }
        }

        public static Color Paint(string colour)
        {
            switch (colour)
            {
                case "Blue": return Color.FromArgb(70, 110, 255);
                case "Green": return Color.FromArgb(0, 255, 0);
                case "Red": return Color.FromArgb(255, 60, 50);
                case "Magenta": return Color.FromArgb(255, 0, 255);
                case "Cyan": return Color.FromArgb(0, 255, 255);
                default: return Color.White;
            }
        }

        public static Picture Open(string file)
        {
            byte[] bytes = File.ReadAllBytes(file);
            string ext = Path.GetExtension(file).ToLowerInvariant();
            if (ext == ".czi" || ext == ".lif" || ext == ".nd2" || ext == ".oib" || ext == ".lsm")
                throw new IOException("Microscope files of this type cannot be opened directly. Please export them as TIFF, one file per channel.");
            if (Tiff.LooksLikeTiff(bytes)) return FromTiff(Tiff.Read(bytes));
            using (MemoryStream m = new MemoryStream(bytes))
            {
                Image img;
                try { img = Image.FromStream(m); }
                catch (ArgumentException) { throw new IOException("This file is not a picture that can be read."); }
                using (img)
                {
                    Picture p = FromBitmap(img);
                    p.Lossy = img.RawFormat.Guid == ImageFormat.Jpeg.Guid;
                    return p;
                }
            }
        }

        public static Picture FromBitmap(Image img)
        {
            Picture p = new Picture();
            p.Width = img.Width;
            p.Height = img.Height;
            p.rgb = new byte[p.Width * p.Height * 3];
            using (Bitmap b = new Bitmap(p.Width, p.Height, PixelFormat.Format24bppRgb))
            {
                using (Graphics g = Graphics.FromImage(b)) g.DrawImage(img, new Rectangle(0, 0, p.Width, p.Height), 0, 0, p.Width, p.Height, GraphicsUnit.Pixel);
                BitmapData d = b.LockBits(new Rectangle(0, 0, p.Width, p.Height), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
                byte[] row = new byte[d.Stride];
                for (int y = 0; y < p.Height; y++)
                {
                    Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), row, 0, d.Stride);
                    for (int x = 0; x < p.Width; x++)
                    {
                        int i = (y * p.Width + x) * 3;
                        p.rgb[i] = row[x * 3 + 2]; p.rgb[i + 1] = row[x * 3 + 1]; p.rgb[i + 2] = row[x * 3];
                    }
                }
                b.UnlockBits(d);
            }
            p.Merged = true;
            p.BlueDna = p.GuessBlueDna(new Rectangle(0, 0, p.Width, p.Height));
            p.Separate();
            p.Redraw();
            return p;
        }

        private static Picture FromTiff(Tiff t)
        {
            Tiff.Page first = t.Pages[0];
            if (t.Pages.Count == 1 && first.Samples >= 3)
            {
                Picture c = new Picture();
                c.Width = first.Width; c.Height = first.Height;
                c.rgb = new byte[c.Width * c.Height * 3];
                int shift = first.Bits - 8;
                for (int s = 0; s < 3; s++)
                    for (int i = 0; i < c.Width * c.Height; i++) c.rgb[i * 3 + s] = (byte)(first.Planes[s][i] >> shift);
                c.Merged = true;
                c.BlueDna = c.GuessBlueDna(new Rectangle(0, 0, c.Width, c.Height));
                c.Separate();
                c.Redraw();
                return c;
            }
            foreach (string axis in new string[] { "SizeZ=\"(\\d+)\"", "SizeT=\"(\\d+)\"", "\\bslices=(\\d+)", "\\bframes=(\\d+)" })
            {
                Match z = Regex.Match(t.Description, axis);
                int n;
                if (z.Success && int.TryParse(z.Groups[1].Value, out n) && n > 1)
                    throw new IOException("This TIFF is a stack through depth or time. Please make one flat picture first (in ImageJ: Image > Stacks > Z Project).");
            }
            if (t.Pages.Count > 6) throw new IOException("This TIFF has " + t.Pages.Count + " pages, too many to be dyes. Please make one flat picture first.");
            Picture p = new Picture();
            p.Width = first.Width; p.Height = first.Height;
            Match size = Regex.Match(t.Description, "\\bPhysicalSizeX=\"([0-9.eE+-]+)\""), unit = Regex.Match(t.Description, "\\bPhysicalSizeXUnit=\"([^\"]+)\"");
            double microns;
            if (size.Success && (!unit.Success || unit.Groups[1].Value == "\u00B5m" || unit.Groups[1].Value == "\u03BCm")
                && double.TryParse(size.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out microns)) p.MicronsPerPixel = microns;
            MatchCollection names = Regex.Matches(t.Description, "<Channel\\b[^>]*>");
            for (int i = 0; i < t.Pages.Count; i++)
            {
                Tiff.Page page = t.Pages[i];
                if (page.Width != p.Width || page.Height != p.Height) throw new IOException("The pages of this TIFF have different sizes.");
                string name = "";
                if (i < names.Count)
                {
                    Match m = Regex.Match(names[i].Value, "\\bFluor=\"([^\"]+)\"");
                    if (!m.Success) m = Regex.Match(names[i].Value, "\\bName=\"([^\"]+)\"");
                    if (m.Success) name = m.Groups[1].Value;
                }
                p.AddPlane(page.Planes[0], page.Bits == 8 ? 255 : 65535, name);
            }
            p.FinishPlanes();
            return p;
        }

        private void AddPlane(ushort[] plane, float full, string name)
        {
            Channel c = new Channel();
            c.Colour = "Grey";
            c.Data = new float[plane.Length];
            int max = 0;
            for (int i = 0; i < plane.Length; i++) { c.Data[i] = plane[i]; if (plane[i] > max) max = plane[i]; }
            // Many cameras give 12 or 14 bits inside a 16-bit file.
            if (full > 255) full = max <= 4095 ? 4095 : max <= 16383 ? 16383 : 65535;
            c.Full = full;
            c.Dye = name;
            Name(c, name);
            Channels.Add(c);
        }

        private void FinishPlanes()
        {
            if (Dna == null && Channels.Count > 1)
            {
                // Without names, the DNA stain is the one covering the most area.
                Channel best = null;
                double most = -1;
                foreach (Channel c in Channels)
                {
                    float[] s = Analysis.Blur(c.Data, Width, Height, 1.5f);
                    double parted;
                    float cut = Analysis.Otsu(s, Width, new Rectangle(0, 0, Width, Height), out parted);
                    double n = 0;
                    foreach (float v in s) if (v > cut) n++;
                    if (parted < 0.68) n /= 1000; // an empty channel: only noise
                    if (n > most) { most = n; best = c; }
                }
                best.IsDna = true;
                best.Colour = "Blue";
            }
            string[] free = { "Green", "Red", "Magenta", "Cyan" };
            foreach (Channel c in Channels)
                if (c.Colour == "Grey" && !c.IsDna)
                    foreach (string f in free)
                        if (!Channels.Exists(delegate(Channel o) { return o.Colour == f; })) { c.Colour = f; break; }
            Guess();
            FindUsed();
            Redraw();
        }

        /// <summary>Puts several single-dye files together.</summary>
        public static Picture Combine(IList<string> files)
        {
            Picture all = new Picture();
            foreach (string f in files)
            {
                Picture one = Open(f);
                if (all.MicronsPerPixel == 0) all.MicronsPerPixel = one.MicronsPerPixel;
                if (all.Channels.Count == 0) { all.Width = one.Width; all.Height = one.Height; }
                if (one.Width != all.Width || one.Height != all.Height) throw new IOException("The pictures have different sizes: " + Path.GetFileName(f));
                Channel c;
                if (one.Merged)
                {
                    // A single dye saved as a colour picture: use the brightest of the three values.
                    c = new Channel();
                    c.Data = new float[all.Width * all.Height];
                    double[] sum = new double[3];
                    for (int i = 0; i < c.Data.Length; i++)
                    {
                        for (int s = 0; s < 3; s++) sum[s] += one.rgb[i * 3 + s];
                        c.Data[i] = Math.Max(one.rgb[i * 3], Math.Max(one.rgb[i * 3 + 1], one.rgb[i * 3 + 2]));
                    }
                    c.Colour = ColourOf(sum[0], sum[1], sum[2]);
                    all.Lossy |= one.Lossy;
                }
                else if (one.Channels.Count == 1)
                {
                    c = one.Channels[0];
                    if (c.Source != "from the file") { c.Dye = ""; c.Colour = "Grey"; }
                }
                else throw new IOException(Path.GetFileName(f) + " already holds several channels. Open it on its own.");
                if (c.Dye.Length == 0)
                {
                    Dye found = Lociscope.Dye.InFileName(Path.GetFileNameWithoutExtension(f));
                    if (found != null) Name(c, found.Name);
                }
                if (all.Dna != null) c.IsDna = false;
                all.Channels.Add(c);
            }
            all.FinishPlanes();
            return all;
        }

        private static string ColourOf(double r, double g, double b)
        {
            double top = Math.Max(r, Math.Max(g, b)) * 0.6;
            bool R = r > top, G = g > top, B = b > top;
            if (R && B && !G) return "Magenta";
            if (G && B && !R) return "Cyan";
            if (R && !G && !B) return "Red";
            if (G && !R && !B) return "Green";
            if (B && !R && !G) return "Blue";
            return "Grey";
        }

        /// <summary>Uses a dye name found in the file or its name.</summary>
        private static void Name(Channel c, string name)
        {
            if (name.Length == 0) return;
            Dye d = Lociscope.Dye.Find(name) ?? Lociscope.Dye.InFileName(name);
            c.Dye = d == null ? name : d.Name;
            c.Source = "from the file";
            c.IsDna = d != null && d.StainsDna;
            if (d != null) c.Colour = d.Colour;
        }

        /// <summary>Colour alone cannot prove a dye, so this is only the most common dye of that colour.</summary>
        private void Guess()
        {
            foreach (Channel c in Channels)
                if (c.Dye.Length == 0) c.Dye = c.IsDna ? "DAPI" : Lociscope.Dye.Names(c.Colour)[0];
        }

        // ---------- merged colour pictures ----------

        /// <summary>Is the DNA drawn in blue, or in grey?</summary>
        public bool GuessBlueDna(Rectangle area)
        {
            double grey = 0, blue = 0;
            for (int y = area.Top; y < area.Bottom; y++)
                for (int x = area.Left; x < area.Right; x++)
                {
                    int i = (y * Width + x) * 3;
                    int r = rgb[i], g = rgb[i + 1], b = rgb[i + 2];
                    int low = Math.Min(r, Math.Min(g, b)), only = b - Math.Max(r, g);
                    if (low > 25) grey += low;
                    if (only > 25) blue += only;
                }
            return blue > grey;
        }

        public void SetBlueDna(bool blue)
        {
            if (!Merged || blue == BlueDna) return;
            BlueDna = blue;
            List<Channel> old = new List<Channel>(Channels);
            Separate();
            foreach (Channel c in Channels)
                foreach (Channel o in old)
                    if (o.Colour == c.Colour || (o.IsDna && c.IsDna)) { c.Dye = o.Dye; c.Probe = o.Probe; c.Source = o.Source; c.Sensitivity = o.Sensitivity; c.Used = o.Used; }
        }

        /// <summary>Splits red, green and blue values into dyes. Grey is what all three share; magenta is what
        /// red and blue share after that. Red with green stays red and green, because yellow means both.</summary>
        private void Separate()
        {
            int n = Width * Height;
            float[] dna = new float[n], red = new float[n], green = new float[n], magenta = new float[n], other = new float[n];
            for (int i = 0; i < n; i++)
            {
                float r = rgb[i * 3], g = rgb[i * 3 + 1], b = rgb[i * 3 + 2];
                if (BlueDna)
                {
                    // Blue is DNA, so a magenta dye cannot be told from red lying on DNA.
                    dna[i] = b;
                    red[i] = r - Math.Min(r, Math.Min(g, b));
                    green[i] = g - Math.Min(r, Math.Min(g, b));
                }
                else
                {
                    float grey = Math.Min(r, Math.Min(g, b));
                    dna[i] = grey;
                    r -= grey; g -= grey; b -= grey;
                    float m = Math.Min(r, b), c = Math.Min(g, b);
                    magenta[i] = m;
                    red[i] = r - m;
                    green[i] = g;
                    other[i] = c > 0 ? c : b - m;
                }
            }
            Channels.Clear();
            Add("Blue", dna, true);
            Add("Green", green, false);
            Add("Red", red, false);
            if (!BlueDna) { Add("Magenta", magenta, false); Add("Cyan", other, false); }
            Guess();
            FindUsed();
        }

        private void Add(string colour, float[] data, bool isDna)
        {
            Channel c = new Channel();
            c.Colour = colour;
            c.Data = data;
            c.IsDna = isDna;
            Channels.Add(c);
        }

        /// <summary>Draws the picture that is shown. Separate channels are added up in their colours.</summary>
        public void Redraw()
        {
            byte[] outRgb = rgb;
            if (!Merged)
            {
                int n = Width * Height;
                float[] sum = new float[n * 3];
                foreach (Channel c in Channels)
                {
                    float low, high;
                    Analysis.Range(c.Data, out low, out high);
                    Color paint = c.IsDna ? Color.FromArgb(150, 150, 150) : Paint(c.Colour);
                    for (int i = 0; i < n; i++)
                    {
                        float v = Math.Max(0, Math.Min(1, (c.Data[i] - low) / Math.Max(1, high - low)));
                        sum[i * 3] += v * paint.R; sum[i * 3 + 1] += v * paint.G; sum[i * 3 + 2] += v * paint.B;
                    }
                }
                outRgb = new byte[n * 3];
                for (int i = 0; i < sum.Length; i++) outRgb[i] = (byte)Math.Min(255, sum[i]);
            }
            Bitmap b = new Bitmap(Width, Height, PixelFormat.Format24bppRgb);
            BitmapData d = b.LockBits(new Rectangle(0, 0, Width, Height), ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb);
            byte[] row = new byte[d.Stride];
            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    int i = (y * Width + x) * 3;
                    row[x * 3 + 2] = outRgb[i]; row[x * 3 + 1] = outRgb[i + 1]; row[x * 3] = outRgb[i + 2];
                }
                Marshal.Copy(row, 0, new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), d.Stride);
            }
            b.UnlockBits(d);
            if (Shown != null) Shown.Dispose();
            Shown = b;
        }
    }
}
