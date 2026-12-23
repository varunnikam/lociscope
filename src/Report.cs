using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Text;

namespace Lociscope
{
    /// <summary>Puts a result into words, a CSV table and a marked picture.</summary>
    public static class Report
    {
        private static string N(double v, string format) { return v.ToString(format, CultureInfo.InvariantCulture); }

        public static string Where(Signal s, Material material, bool rna)
        {
            if (s.On == null) return material == Material.Nuclei && rna ? "Outside the nucleus" : "Not on stained DNA";
            string n = s.On.Number.ToString(CultureInfo.InvariantCulture);
            if (material == Material.Nuclei)
                return (rna ? s.AtRim ? "Just outside nucleus " : "Inside nucleus " : "Nucleus ") + n + (s.Depth < 0.2 ? ", at the edge" : s.Depth < 0.6 ? ", between edge and centre" : ", near the centre");
            if (material == Material.Threads) return "On thread group " + n;
            if (s.FromEnd < 0) return "On object " + n;
            return "Object " + n + (s.FromEnd < 0.1 ? ", at one end" : s.FromEnd > 0.4 ? ", near the middle" : ", " + N(s.FromEnd * 100, "0") + "% in from the nearer end");
        }

        public static string Overlaps(Signal s)
        {
            List<string> names = new List<string>();
            foreach (Signal t in s.Touching) if (!t.Ignored && !names.Contains(t.Channel.Dye)) names.Add(t.Channel.Dye);
            return string.Join(", ", names.ToArray());
        }

        public static string Size(Signal s, double microns)
        {
            return microns > 0 ? N(s.Area * microns * microns, "0.00") + " \u00B5m\u00B2" : s.Area + " px";
        }

        public static List<Signal> Counted(Result r)
        {
            return r.Signals.FindAll(delegate(Signal s) { return !s.Ignored; });
        }

        /// <summary>How much stained DNA was found.</summary>
        public static string Stain(Picture p, Result r)
        {
            bool one = r.Objects.Count == 1;
            string thing = r.Material == Material.Nuclei ? (one ? "nucleus" : "nuclei") : r.Material == Material.Threads ? (one ? "thread group" : "thread groups")
                : (one ? "chromosome or group" : "chromosomes or groups");
            return "DNA stain: " + (p.Dna == null ? "none" : r.Objects.Count + " " + thing);
        }

        /// <summary>The patterns of the counted nuclei, the most common first.</summary>
        public static List<KeyValuePair<string, int>> Patterns(Picture p, Result r)
        {
            Dictionary<string, int> n = new Dictionary<string, int>();
            foreach (DnaObject o in r.Objects)
            {
                if (o.Ignored) continue;
                string t = Scoring.Pattern(p, r, o);
                int k;
                n.TryGetValue(t, out k);
                n[t] = k + 1;
            }
            List<KeyValuePair<string, int>> list = new List<KeyValuePair<string, int>>(n);
            list.Sort(delegate(KeyValuePair<string, int> a, KeyValuePair<string, int> b) { return a.Value != b.Value ? b.Value.CompareTo(a.Value) : string.CompareOrdinal(a.Key, b.Key); });
            return list;
        }

        public static string NucleiTable(Picture p, Result r, string file)
        {
            StringBuilder b = new StringBuilder();
            b.Append(Csv.Line(new string[] { "file", "nucleus", "counted", "why_not", "pattern", "area_px" })).Append("\r\n");
            foreach (DnaObject o in r.Objects)
                b.Append(Csv.Line(new string[] { file, o.Number.ToString(CultureInfo.InvariantCulture), o.Ignored ? "no" : "yes", o.Problem, Scoring.Pattern(p, r, o), o.Area.ToString(CultureInfo.InvariantCulture) })).Append("\r\n");
            return b.ToString();
        }

        public static string TallyTable(Tally t)
        {
            StringBuilder b = new StringBuilder();
            b.Append(Csv.Line(new string[] { "pattern", "sample_nuclei", "sample_percent", "control_nuclei", "control_percent", "cutoff_nuclei_95", "above_cutoff" })).Append("\r\n");
            foreach (Tally.Line l in t.Lines())
                b.Append(Csv.Line(new string[] { l.Pattern, l.Sample.ToString(CultureInfo.InvariantCulture), N(l.Share * 100, "0.0"), l.Controls.ToString(CultureInfo.InvariantCulture), N(l.ControlShare * 100, "0.00"),
                    l.Cutoff < 0 || l.Usual ? "" : l.Cutoff.ToString(CultureInfo.InvariantCulture), l.Cutoff < 0 || l.Usual ? "" : l.Above ? "yes" : "no" })).Append("\r\n");
            b.Append("\r\n").Append(Csv.Line(new string[] { "picture", "kind", "nuclei_counted", "nuclei_left_out" })).Append("\r\n");
            foreach (Sheet s in t.Sheets)
                b.Append(Csv.Line(new string[] { s.File, s.Control ? "normal control" : "sample", s.Patterns.Count.ToString(CultureInfo.InvariantCulture), s.LeftOut.ToString(CultureInfo.InvariantCulture) })).Append("\r\n");
            return b.ToString();
        }

        public static string Summary(Picture p, Result r)
        {
            StringBuilder b = new StringBuilder();
            b.Append(Stain(p, r)).Append("\r\n");
            foreach (Channel c in p.Channels)
            {
                if (c.IsDna || !c.Used) continue;
                List<Signal> own = Counted(r).FindAll(delegate(Signal s) { return s.Channel == c; });
                if (own.Count == 0) continue;
                int on = own.FindAll(delegate(Signal s) { return s.On != null; }).Count;
                double sum = 0;
                foreach (Signal s in own) sum += s.Mean;
                b.Append(c.Dye).Append(" (").Append(c.Colour.ToLowerInvariant()).Append("): ").Append(own.Count).Append(own.Count == 1 ? " signal, " : " signals, ")
                    .Append(on).Append(" on DNA, average brightness ").Append(N(sum / own.Count, "0")).Append("\r\n");
            }
            return b.ToString();
        }

        /// <summary>Things that make the numbers less trustworthy.</summary>
        public static List<string> Cautions(Picture p, Result r)
        {
            List<string> list = new List<string>();
            if (p.Credit.Length > 0) list.Add(p.Credit);
            if (p.Channels.Exists(delegate(Channel c) { return c.Source == "guess from colour"; }))
                list.Add("Dye names marked \"guess\" come from the colour only. Many dyes share a colour, so please check them against your protocol.");
            if (p.Merged) list.Add("This is a colour picture, so the brightness was changed when it was made. Compare signals inside this picture only.");
            if (p.Lossy) list.Add("JPEG files lose detail. For measurements use the original TIFF files.");
            int clipped = Counted(r).FindAll(delegate(Signal s) { return s.Clipped; }).Count;
            if (clipped > 0) list.Add(clipped + (clipped == 1 ? " signal is" : " signals are") + " overexposed. The true brightness is higher than shown.");
            if (p.Merged && p.BlueDna) list.Add("The DNA is drawn in blue, so a magenta dye would be counted as red.");
            if (p.Dna == null) list.Add("There is no DNA stain, so the program cannot say what lies on DNA.");
            else if (r.Objects.Count == 0) list.Add("No stained DNA was found in this area.");
            if (r.Signals.Count > 60 && r.Material != Material.Nuclei) list.Add("That is a lot of signals. Lines, letters and arrows are counted too: drag a box around the cell only, or lower \"Find faint\".");
            return list;
        }

        public static string Table(Picture p, Result r, string file, bool rna)
        {
            StringBuilder b = new StringBuilder();
            b.Append(Csv.Line(new string[] { "file", "signal", "counted", "dye", "dye_source", "colour", "probe", "probe_target", "x_px", "y_px", "area_px", "area_um2",
                "brightness_mean", "brightness_peak", "brightness_total", "overexposed", "on_dna", "object", "position_from_nearer_end", "depth_in_nucleus", "where", "overlaps_with" })).Append("\r\n");
            foreach (Signal s in r.Signals)
                b.Append(Csv.Line(new string[] {
                    file, s.Number.ToString(CultureInfo.InvariantCulture), s.Ignored ? "no" : "yes", s.Channel.Dye, s.Channel.Source, s.Channel.Colour, s.Channel.Probe, rna ? "RNA" : "DNA",
                    N(s.X, "0.0"), N(s.Y, "0.0"), s.Area.ToString(CultureInfo.InvariantCulture), p.MicronsPerPixel > 0 ? N(s.Area * p.MicronsPerPixel * p.MicronsPerPixel, "0.0000") : "",
                    N(s.Mean, "0.0"), N(s.Peak, "0.0"), N(s.Total, "0"), s.Clipped ? "yes" : "no", s.On == null ? "no" : "yes", s.On == null ? "" : s.On.Number.ToString(CultureInfo.InvariantCulture),
                    s.FromEnd < 0 ? "" : N(s.FromEnd, "0.00"), s.Depth < 0 ? "" : N(s.Depth, "0.00"), Where(s, r.Material, rna), Overlaps(s) })).Append("\r\n");
            return b.ToString();
        }

        /// <summary>Draws the nuclei with their patterns.</summary>
        public static void DrawNuclei(Graphics g, Picture p, Result r, float scale, DnaObject chosen)
        {
            if (r.Material != Material.Nuclei) return;
            using (Font font = new Font("Tahoma", 9.5f, FontStyle.Bold))
            using (Pen used = new Pen(Color.FromArgb(235, 235, 235), 1.3f))
            using (Pen left = new Pen(Color.FromArgb(120, 125, 130), 1f))
            {
                left.DashStyle = System.Drawing.Drawing2D.DashStyle.Dash;
                foreach (DnaObject o in r.Objects)
                {
                    int n = o.Outline.Length;
                    if (n < 8) continue;
                    int near = Math.Max(3, Math.Min(12, n / 60));
                    PointF[] line = new PointF[n]; // the mean of neighbouring corners, so that the pixel steps do not show
                    for (int i = 0; i < n; i++)
                    {
                        float x = 0, y = 0;
                        for (int k = -near; k <= near; k++) { Point q = o.Outline[((i + k) % n + n) % n]; x += q.X; y += q.Y; }
                        line[i] = new PointF(x / (2 * near + 1) * scale, y / (2 * near + 1) * scale);
                    }
                    if (o == chosen) using (Pen thick = new Pen(Color.White, 2.6f)) g.DrawPolygon(thick, line);
                    else g.DrawPolygon(o.Ignored ? left : used, line);
                    if (o.Ignored) continue;
                    string text = Scoring.Pattern(p, r, o);
                    SizeF size = g.MeasureString(text, font);
                    float tx = (o.Box.Left + o.Box.Width / 2f) * scale - size.Width / 2, ty = o.Box.Bottom * scale - size.Height / 2;
                    using (Brush back = new SolidBrush(Color.FromArgb(200, 0, 0, 0))) g.FillRectangle(back, tx, ty, size.Width, size.Height);
                    g.DrawString(text, font, Brushes.White, tx, ty);
                }
            }
        }

        /// <summary>Draws rings and numbers. "scale" is screen pixels for each picture pixel.</summary>
        public static void Draw(Graphics g, Result r, float scale, Signal chosen)
        {
            using (Font font = new Font("Tahoma", 9.5f, FontStyle.Bold))
            using (Pen shadow = new Pen(Color.Black, 3f))
            {
                using (Font small = new Font("Tahoma", 8f))
                    foreach (DnaObject o in r.Objects)
                    {
                        if (chosen == null || chosen.On != o || r.Material == Material.Nuclei) continue;
                        string label = (r.Material == Material.Nuclei ? "nucleus " : "object ") + o.Number;
                        float lx = o.Box.Left * scale, ly = o.Box.Bottom * scale;
                        g.DrawString(label, small, Brushes.Black, lx + 1, ly + 1);
                        g.DrawString(label, small, Brushes.White, lx, ly);
                    }
                foreach (Signal s in r.Signals)
                {
                    if (s.Ignored && s != chosen) continue;
                    float size = Math.Max(s.Box.Width, s.Box.Height) * scale / 2 + 4;
                    float x = ((float)s.X + 0.5f) * scale, y = ((float)s.Y + 0.5f) * scale;
                    Color c = Picture.Paint(s.Channel.Colour);
                    g.DrawEllipse(shadow, x - size, y - size, 2 * size, 2 * size);
                    using (Pen ring = new Pen(c, s == chosen ? 3f : 1.4f)) g.DrawEllipse(ring, x - size, y - size, 2 * size, 2 * size);
                    // Numbers of different dyes go to different corners, so overlapping signals stay readable.
                    bool left = s.Channel.Colour == "Red" || s.Channel.Colour == "Cyan";
                    string text = s.Number.ToString(CultureInfo.InvariantCulture);
                    float tx = left ? x - size * 0.7f - g.MeasureString(text, font).Width : x + size * 0.7f, ty = y - size * 0.7f - 13;
                    g.DrawString(text, font, Brushes.Black, tx + 1, ty + 1);
                    using (Brush fill = new SolidBrush(c)) g.DrawString(text, font, fill, tx, ty);
                }
            }
        }
    }
}
