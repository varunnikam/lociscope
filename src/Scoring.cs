using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;

namespace Lociscope
{
    /// <summary>How the two probe colours are read together.</summary>
    public enum ProbeKind { Separate, Fusion, BreakApart }

    /// <summary>Counts signals in each nucleus the way they are counted by eye:
    /// only whole nuclei that lie alone, and a split signal counts once.</summary>
    public static class Scoring
    {
        public const string Edge = "Cut off by the edge", Overlap = "Overlaps another", Shape = "Unusual shape", Small = "Much smaller than the others", Large = "Much larger than the others";

        // ---------- which nuclei can be counted ----------

        public static void Judge(Result r, Rectangle area, int w, int h)
        {
            if (r.Objects.Count == 0) return;
            // The size that a typical piece of stained area belongs to, so that dirt does not pull it down.
            List<DnaObject> bySize = new List<DnaObject>(r.Objects);
            bySize.Sort(delegate(DnaObject a, DnaObject b) { return a.Area.CompareTo(b.Area); });
            double all = 0, sum = 0, typical = 0;
            foreach (DnaObject o in bySize) all += o.Area;
            foreach (DnaObject o in bySize) { sum += o.Area; if (sum * 2 >= all) { typical = o.Area; break; } }

            int[] border = new int[r.Objects.Count + 1], shared = new int[r.Objects.Count + 1];
            for (int y = 1; y < h - 1; y++)
                for (int x = 1; x < w - 1; x++)
                {
                    int i = y * w + x, me = r.ObjectMap[i];
                    if (me == 0) continue;
                    bool rim = false, touches = false;
                    foreach (int k in new int[] { i - 1, i + 1, i - w, i + w })
                    {
                        int other = r.ObjectMap[k];
                        if (other == me) continue;
                        rim = true;
                        if (other != 0) touches = true;
                    }
                    if (rim) border[me]++;
                    if (touches) shared[me]++;
                }
            foreach (DnaObject o in r.Objects)
            {
                o.Outline = Trace(r.ObjectMap, w, h, o.Number, o.Box);
                bool cut = o.Box.Left <= area.Left || o.Box.Top <= area.Top || o.Box.Right >= area.Right || o.Box.Bottom >= area.Bottom;
                o.Problem = cut ? Edge : o.Area < typical * 0.35 ? Small : o.Area > typical * 2.5 ? Large
                    : shared[o.Number] > border[o.Number] * 0.25 ? Overlap : o.Area < Hull(o.Outline) * 0.88 ? Shape : "";
                o.Ignored = o.Problem.Length > 0;
            }
        }

        /// <summary>Walks once around an object, along the edges of its pixels.</summary>
        public static Point[] Trace(int[] map, int w, int h, int number, Rectangle box)
        {
            int sx = -1;
            for (int x = box.Left; x < box.Right && sx < 0; x++) if (map[box.Top * w + x] == number) sx = x;
            List<Point> path = new List<Point>();
            if (sx < 0) return path.ToArray();
            int[] dx = { 1, 0, -1, 0 }, dy = { 0, 1, 0, -1 };
            int px = sx, py = box.Top, d = 0; // along the top edge of the first pixel, with the object on the right
            do
            {
                path.Add(new Point(px, py));
                px += dx[d]; py += dy[d];
                // The two pixels ahead of this corner, seen in the direction of travel.
                int rx = px + (d == 0 || d == 3 ? 0 : -1), ry = py + (d == 0 || d == 1 ? 0 : -1);
                int lx = px + (d == 0 || d == 1 ? 0 : -1), ly = py + (d == 1 || d == 2 ? 0 : -1);
                bool right = rx >= 0 && ry >= 0 && rx < w && ry < h && map[ry * w + rx] == number;
                bool left = lx >= 0 && ly >= 0 && lx < w && ly < h && map[ly * w + lx] == number;
                if (left) d = (d + 3) % 4;
                else if (!right) d = (d + 1) % 4;
            } while ((px != sx || py != box.Top || d != 0) && path.Count < 4 * w * h);
            return path.ToArray();
        }

        /// <summary>Area of the tightest shape without dents around the points.</summary>
        public static double Hull(Point[] points)
        {
            if (points.Length < 3) return 0;
            Point[] p = (Point[])points.Clone();
            Array.Sort(p, delegate(Point a, Point b) { return a.X != b.X ? a.X.CompareTo(b.X) : a.Y.CompareTo(b.Y); });
            Point[] hull = new Point[2 * p.Length];
            int k = 0;
            for (int i = 0; i < p.Length; i++) { while (k >= 2 && Turn(hull[k - 2], hull[k - 1], p[i]) <= 0) k--; hull[k++] = p[i]; }
            for (int i = p.Length - 2, low = k + 1; i >= 0; i--) { while (k >= low && Turn(hull[k - 2], hull[k - 1], p[i]) <= 0) k--; hull[k++] = p[i]; }
            double twice = 0;
            for (int i = 0; i < k - 1; i++) twice += (double)hull[i].X * hull[i + 1].Y - (double)hull[i + 1].X * hull[i].Y;
            return Math.Abs(twice) / 2;
        }

        private static long Turn(Point o, Point a, Point b) { return (long)(a.X - o.X) * (b.Y - o.Y) - (long)(a.Y - o.Y) * (b.X - o.X); }

        // ---------- signals in one nucleus ----------

        /// <summary>One locus: a signal, or the two halves of a split signal.</summary>
        public class Locus
        {
            public readonly List<Signal> Parts = new List<Signal>();
            public double X, Y, Width;
        }

        /// <summary>Width at half height. Signals are measured after a light smoothing (sigma 1 pixel), which is taken off again.</summary>
        private static double Width(Signal s) { return Math.Sqrt(Math.Max(1, s.Area * 4 / Math.PI - 5.5)); }

        private static double Gap(Signal a, Signal b)
        {
            return Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y)) - (Width(a) + Width(b)) / 2;
        }

        /// <summary>Signals of one dye in one nucleus. Two that are less than one signal width apart count as one.</summary>
        public static List<Locus> Loci(Result r, DnaObject o, Channel c)
        {
            List<Locus> all = new List<Locus>();
            foreach (Signal s in r.Signals)
            {
                if (s.Ignored || s.On != o || s.Channel != c) continue;
                List<Locus> near = r.JoinSplit ? all.FindAll(delegate(Locus l) { return l.Parts.Exists(delegate(Signal t) { return Gap(s, t) < (Width(s) + Width(t)) / 2; }); }) : new List<Locus>();
                Locus home = new Locus();
                home.Parts.Add(s);
                foreach (Locus l in near) { home.Parts.AddRange(l.Parts); all.Remove(l); }
                all.Add(home);
            }
            foreach (Locus l in all)
            {
                foreach (Signal s in l.Parts) { l.X += s.X / l.Parts.Count; l.Y += s.Y / l.Parts.Count; l.Width += Width(s) / l.Parts.Count; }
            }
            return all;
        }

        /// <summary>The probe channels in the order they are written: red first, then green, then the others.</summary>
        public static List<Channel> Probes(Picture p)
        {
            List<Channel> list = p.Channels.FindAll(delegate(Channel c) { return !c.IsDna && c.Used; });
            List<string> order = new List<string>(new string[] { "Red", "Green", "Magenta", "Cyan" });
            list.Sort(delegate(Channel a, Channel b)
            {
                int i = order.IndexOf(a.Colour), j = order.IndexOf(b.Colour);
                return i != j ? (i < 0 ? 9 : i).CompareTo(j < 0 ? 9 : j) : p.Channels.IndexOf(a).CompareTo(p.Channels.IndexOf(b));
            });
            return list;
        }

        /// <summary>For example 2R2G, or 1R1G1F when a red and a green signal lie together.</summary>
        public static string Pattern(Picture p, Result r, DnaObject o)
        {
            List<Channel> probes = Probes(p);
            List<List<Locus>> loci = probes.ConvertAll<List<Locus>>(delegate(Channel c) { return Loci(r, o, c); });
            int together = 0;
            if (r.Kind != ProbeKind.Separate && probes.Count >= 2)
            {
                // Touching counts as fused, with a little room because sizes are measured in whole pixels. Break-apart probes lie side by side on normal DNA too, so there the
                // colours are apart only when two signal widths fit between them.
                while (true)
                {
                    Locus a = null, b = null;
                    double best = double.MaxValue;
                    foreach (Locus l in loci[0])
                        foreach (Locus m in loci[1])
                        {
                            double width = (l.Width + m.Width) / 2, gap = Math.Sqrt((l.X - m.X) * (l.X - m.X) + (l.Y - m.Y) * (l.Y - m.Y)) - width;
                            if (gap > (r.Kind == ProbeKind.Fusion ? Math.Max(1.5, width / 4) : 2 * width) || gap >= best) continue;
                            best = gap; a = l; b = m;
                        }
                    if (a == null) break;
                    loci[0].Remove(a);
                    loci[1].Remove(b);
                    together++;
                }
            }
            string text = "";
            for (int i = 0; i < probes.Count; i++) text += loci[i].Count.ToString(CultureInfo.InvariantCulture) + probes[i].Colour[0];
            return r.Kind == ProbeKind.Separate ? text : text + together.ToString(CultureInfo.InvariantCulture) + "F";
        }

        // ---------- many pictures ----------

        /// <summary>The largest number of nuclei with a pattern that is still expected by chance: the smallest k for which
        /// a binomial count is k or less with the given confidence. The same as CRITBINOM in Excel.</summary>
        public static int Cutoff(int nuclei, double chance, double confidence)
        {
            if (nuclei <= 0 || chance <= 0) return 0;
            if (chance >= 1) return nuclei;
            double term = nuclei * Math.Log(1 - chance), step = Math.Log(chance / (1 - chance)), sum = 0;
            for (int k = 0; k < nuclei; k++)
            {
                sum += Math.Exp(term);
                if (sum >= confidence) return k;
                term += Math.Log((double)(nuclei - k) / (k + 1)) + step;
            }
            return nuclei;
        }
    }

    /// <summary>The nuclei of one picture, as they were when it was added.</summary>
    public class Sheet
    {
        public string File, Path;
        public bool Control;
        public int LeftOut;
        public readonly List<string> Patterns = new List<string>();
    }

    /// <summary>Adds up the nuclei of many pictures.</summary>
    public class Tally
    {
        public readonly List<Sheet> Sheets = new List<Sheet>();

        public class Line
        {
            public string Pattern;
            public int Sample, Controls;
            public double Share, ControlShare;
            public bool Usual;     // the most common pattern of the controls
            public int Cutoff = -1; // -1 without controls
            public bool Above { get { return Cutoff >= 0 && !Usual && Sample > Cutoff; } }
        }

        public static Sheet Read(Picture p, Result r, string path, bool control)
        {
            Sheet s = new Sheet();
            s.Path = path;
            s.File = System.IO.Path.GetFileName(path);
            s.Control = control;
            foreach (DnaObject o in r.Objects) if (o.Ignored) s.LeftOut++; else s.Patterns.Add(Scoring.Pattern(p, r, o));
            return s;
        }

        /// <summary>The same picture is never counted twice.</summary>
        public void Add(Sheet s)
        {
            int at = Sheets.FindIndex(delegate(Sheet t) { return string.Equals(t.Path, s.Path, StringComparison.OrdinalIgnoreCase); });
            if (at >= 0) Sheets[at] = s; else Sheets.Add(s);
        }

        public int Nuclei(bool control)
        {
            int n = 0;
            foreach (Sheet s in Sheets) if (s.Control == control) n += s.Patterns.Count;
            return n;
        }

        public int LeftOut(bool control)
        {
            int n = 0;
            foreach (Sheet s in Sheets) if (s.Control == control) n += s.LeftOut;
            return n;
        }

        public List<Line> Lines()
        {
            Dictionary<string, Line> found = new Dictionary<string, Line>();
            foreach (Sheet s in Sheets)
                foreach (string p in s.Patterns)
                {
                    Line l;
                    if (!found.TryGetValue(p, out l)) { found[p] = l = new Line(); l.Pattern = p; }
                    if (s.Control) l.Controls++; else l.Sample++;
                }
            List<Line> all = new List<Line>(found.Values);
            int n = Nuclei(false), m = Nuclei(true);
            Line usual = null;
            foreach (Line l in all)
            {
                l.Share = n == 0 ? 0 : (double)l.Sample / n;
                l.ControlShare = m == 0 ? 0 : (double)l.Controls / m;
                // A pattern never seen in the controls may still turn up by chance, so it is taken as one in all of them.
                if (m > 0) l.Cutoff = Scoring.Cutoff(n, Math.Max(1, l.Controls) / (double)m, 0.95);
                if (m > 0 && (usual == null || l.Controls > usual.Controls)) usual = l;
            }
            if (usual != null) usual.Usual = true;
            all.Sort(delegate(Line a, Line b) { return a.Sample != b.Sample ? b.Sample.CompareTo(a.Sample) : a.Controls != b.Controls ? b.Controls.CompareTo(a.Controls) : string.CompareOrdinal(a.Pattern, b.Pattern); });
            return all;
        }

        public List<string> Cautions()
        {
            List<string> list = new List<string>();
            int n = Nuclei(false), m = Nuclei(true);
            if (n > 0 && n < 100) list.Add("Only " + n + (n == 1 ? " nucleus" : " nuclei") + " so far. For interphase FISH, at least 50 and better 100 to 300 are usual.");
            if (m == 0) list.Add("Add pictures of normal controls to get a cutoff. It must come from your own controls, made with the same probe and the same kind of sample.");
            else if (m < 1000) list.Add("The cutoff rests on " + m + " control nuclei. That is few: published validation studies use about 20 people with 500 nuclei each.");
            foreach (Sheet s in Sheets)
                foreach (Sheet t in Sheets)
                    if (s.Patterns.Count > 0 && t.Patterns.Count > 0 && Letters(s.Patterns[0]) != Letters(t.Patterns[0]))
                    {
                        list.Add("These pictures do not all have the same dyes or probe type, so their patterns cannot be added up: " + s.File + " and " + t.File + ".");
                        return list;
                    }
            return list;
        }

        private static string Letters(string pattern)
        {
            string t = "";
            foreach (char c in pattern) if (!char.IsDigit(c)) t += c;
            return t;
        }
    }
}
