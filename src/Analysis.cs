using System;
using System.Collections.Generic;
using System.Drawing;

namespace Lociscope
{
    public enum Material { Chromosomes, Threads, Nuclei }

    public class DnaObject
    {
        public int Number, Area;
        public Rectangle Box;
        public double Aspect;       // length divided by width
        public double CentreX, CentreY, AxisX, AxisY, Low, High;
        public bool Straight;       // simple enough to measure a position along it
        public float Deepest;       // largest distance to its edge
        public string Problem = ""; // why a nucleus should not be counted
        public bool Ignored;
        public Point[] Outline = new Point[0];
    }

    public class Signal
    {
        public int Number;
        public Channel Channel;
        public double X, Y;
        public int Area;
        public float Peak;          // brightest value above the local background
        public float Mean;          // average above the local background
        public double Total;        // everything above the local background
        public bool Clipped;        // reached the brightest value the file can hold
        public DnaObject On;        // null when it is not on DNA
        public double FromEnd = -1; // 0 is the end of the chromosome, 0.5 the middle
        public double Depth = -1;   // 0 is the edge of the nucleus, 1 the deepest point
        public readonly List<Signal> Touching = new List<Signal>();
        public bool Ignored, ByHand;
        public bool AtRim;         // just outside the outline of its nucleus
        internal HashSet<int> Pixels;
        public Rectangle Box;
    }

    public class Result
    {
        public readonly List<DnaObject> Objects = new List<DnaObject>();
        public readonly List<Signal> Signals = new List<Signal>();
        public int[] ObjectMap;     // 0 is background
        public Material Material;
        public bool JoinSplit = true;
        public ProbeKind Kind;
        internal float[] Depth;     // distance of each stained pixel to the edge
        internal int[] Reach;     // the nuclei with a narrow rim
    }

    public static class Analysis
    {
        public static Result Run(Picture p, Rectangle area, Material material)
        {
            area.Intersect(new Rectangle(0, 0, p.Width, p.Height));
            Result r = new Result();
            r.Material = material;
            r.ObjectMap = new int[p.Width * p.Height];
            foreach (Channel c in p.Channels) if (!c.IsDna && c.Used) FindSignals(p, c, area, r, 1);
            if (p.Dna != null)
            {
                r.Depth = FindDna(p, area, r);
                if (material == Material.Nuclei)
                {
                    Scoring.Judge(r, area, p.Width, p.Height);
                    int whole = r.Objects.FindAll(delegate(DnaObject o) { return !o.Ignored; }).Count;
                    if (r.Objects.Count > 0)
                    {
                        List<int> sizes = r.Objects.ConvertAll<int>(delegate(DnaObject o) { return o.Area; });
                        sizes.Sort();
                        r.Reach = Widen(r.ObjectMap, p.Width, p.Height, Math.Max(2, Math.Min(8, (int)Math.Round(0.06 * Math.Sqrt(sizes[sizes.Count / 2])))));
                    }
                    if (whole > 1)
                    {
                        // Once more, now that the number of nuclei is known.
                        r.Signals.Clear();
                        foreach (Channel c in p.Channels) if (!c.IsDna && c.Used) FindSignals(p, c, area, r, whole);
                    }
                }
            }
            if (p.Dna != null) foreach (Signal s in r.Signals) Locate(s, r, r.Depth, p.Width, p.Height);

            for (int i = 0; i < r.Signals.Count; i++)
                for (int j = i + 1; j < r.Signals.Count; j++) Touch(r.Signals[i], r.Signals[j]);
            for (int i = 0; i < r.Signals.Count; i++) r.Signals[i].Number = i + 1;
            return r;
        }

        private static void Touch(Signal a, Signal b)
        {
            if (a.Channel == b.Channel || !a.Box.IntersectsWith(b.Box)) return;
            int shared = 0;
            foreach (int k in a.Pixels) if (b.Pixels.Contains(k)) shared++;
            if (shared * 4 >= Math.Min(a.Area, b.Area)) { a.Touching.Add(b); b.Touching.Add(a); }
        }

        /// <summary>A signal that was missed, added by pointing at it. Null when nothing there is brighter than its surroundings.</summary>
        public static Signal AddAt(Picture p, Result r, float x, float y)
        {
            int w = p.Width, h = p.Height, cx = (int)x, cy = (int)y;
            if (cx < 0 || cy < 0 || cx >= w || cy >= h) return null;
            Channel best = null;
            int at = 0;
            double most = 0;
            float cut = 0;
            foreach (Channel c in p.Channels)
            {
                if (c.IsDna || !c.Used) continue;
                float lowest, highest;
                Range(c.Data, out lowest, out highest);
                List<float> around = new List<float>();
                int top = cy * w + cx;
                for (int yy = Math.Max(0, cy - 12); yy <= Math.Min(h - 1, cy + 12); yy++)
                    for (int xx = Math.Max(0, cx - 12); xx <= Math.Min(w - 1, cx + 12); xx++)
                    {
                        int i = yy * w + xx, d = Math.Max(Math.Abs(xx - cx), Math.Abs(yy - cy));
                        if (d > 7) around.Add(c.Data[i]);
                        if (d <= 4 && c.Data[i] > c.Data[top]) top = i;
                    }
                around.Sort();
                float back = around.Count == 0 ? 0 : around[around.Count / 2], spread = around.Count == 0 ? 0 : around[around.Count * 84 / 100] - back;
                double stands = (c.Data[top] - back) / Math.Max(1f, highest - lowest);
                if (c.Data[top] - back < Math.Max(3 * spread, c.Full * 0.01f) || stands <= most) continue;
                if (r.Signals.Exists(delegate(Signal s) { return s.Channel == c && s.Pixels.Contains(top); })) continue;
                most = stands; best = c; at = top; cut = back + (c.Data[top] - back) / 2;
            }
            if (best == null) return null;
            List<int> g = new List<int>();
            int[] label = new int[w * h];
            foreach (Signal s in r.Signals) if (s.Channel == best) foreach (int i in s.Pixels) label[i] = 1;
            g.Add(at);
            label[at] = 2;
            for (int n = 0; n < g.Count; n++)
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int xx = g[n] % w + dx, yy = g[n] / w + dy, i = yy * w + xx;
                        if (xx < 0 || yy < 0 || xx >= w || yy >= h || Math.Max(Math.Abs(xx - at % w), Math.Abs(yy - at / w)) > 10) continue;
                        if (label[i] != 0 || best.Data[i] < cut) continue;
                        label[i] = 2;
                        g.Add(i);
                    }
            Signal made = Measure(p, best, g, label);
            made.ByHand = true;
            if (r.Depth != null) Locate(made, r, r.Depth, w, h);
            foreach (Signal s in r.Signals) Touch(made, s);
            made.Number = r.Signals.Count + 1;
            r.Signals.Add(made);
            return made;
        }

        // ---------- DNA ----------

        /// <summary>One large round object means a nucleus. Long threads have to be chosen by hand.</summary>
        public static Material GuessMaterial(Picture p, Rectangle area)
        {
            if (p.Dna == null) return Material.Nuclei;
            Result r = new Result();
            r.Material = Material.Nuclei;
            r.ObjectMap = new int[p.Width * p.Height];
            FindDna(p, area, r);
            foreach (DnaObject o in r.Objects)
                if (o.Area > area.Width * area.Height * 0.03 && o.Deepest > 0.38 * Math.Sqrt(o.Area)) return Material.Nuclei;
            return Material.Chromosomes;
        }

        private static float[] FindDna(Picture p, Rectangle area, Result r)
        {
            int w = p.Width, h = p.Height;
            List<List<int>> parts;
            bool[] mask = Stained(p, area, r, 1f, out parts);
            if (r.Material == Material.Nuclei && parts.Count > 0)
            {
                // The stain of a large nucleus is patchy, with dark holes in it. Seen from as far away as a small one, it is whole again.
                double all = 0, sum = 0, typical = 0;
                parts.Sort(delegate(List<int> a, List<int> b) { return a.Count.CompareTo(b.Count); });
                foreach (List<int> g in parts) all += g.Count;
                foreach (List<int> g in parts) { sum += g.Count; if (sum * 2 >= all) { typical = g.Count; break; } }
                float width = (float)Math.Sqrt(typical * 4 / Math.PI);
                if (width > 52) mask = Stained(p, area, r, Math.Min(12f, width / 40), out parts);
                if (width > 60) Mend(mask, w, h, area, width * 0.08f, parts);
            }

            int smallest = Math.Max(20, Math.Min(150, area.Width * area.Height / 4000));
            if (r.Material == Material.Nuclei) // specks beside a nucleus are not nuclei
                foreach (List<int> part in parts) smallest = Math.Max(smallest, part.Count / 20);
            foreach (List<int> part in parts)
            {
                if (part.Count < smallest) { foreach (int i in part) mask[i] = false; continue; }
                DnaObject o = new DnaObject();
                o.Number = r.Objects.Count + 1;
                o.Area = part.Count;
                foreach (int i in part) r.ObjectMap[i] = o.Number;
                Shape(o, part, w);
                r.Objects.Add(o);
            }
            float[] depth = Distance(mask, w, h);
            for (int i = 0; i < depth.Length; i++)
                if (r.ObjectMap[i] > 0) { DnaObject o = r.Objects[r.ObjectMap[i] - 1]; if (depth[i] > o.Deepest) o.Deepest = depth[i]; }
            return depth;
        }

        /// <summary>The stained pixels, and the pieces they fall into. Nothing when there is no stain.</summary>
        private static bool[] Stained(Picture p, Rectangle area, Result r, float soft, out List<List<int>> parts)
        {
            int w = p.Width, h = p.Height;
            bool[] mask = new bool[w * h];
            parts = new List<List<int>>();
            float[] s = Blur(p.Dna.Data, w, h, r.Material == Material.Nuclei ? soft : 1.2f);
            double parted;
            float cut = Otsu(s, w, area, out parted);
            if (r.Material == Material.Threads) cut *= 0.6f; // thin threads are much fainter than their knots
            float low, high;
            Range(p.Dna.Data, out low, out high);
            if (r.Material == Material.Nuclei)
            {
                cut = low + 0.5f * (cut - low);
                float[] even = new float[s.Length]; // so that one very bright nucleus does not make the rest look like noise
                for (int i = 0; i < s.Length; i++) even[i] = (float)Math.Sqrt(Math.Max(0, s[i] - low));
                double again;
                Otsu(even, w, area, out again);
                parted = Math.Max(parted, again);
            }
            if (p.Merged ? high - low < p.Dna.Full * 0.02f : parted < 0.68) return mask; // nothing stained
            for (int y = area.Top; y < area.Bottom; y++)
                for (int x = area.Left; x < area.Right; x++) mask[y * w + x] = s[y * w + x] > cut;
            if (p.Merged) foreach (Signal t in r.Signals) CoverSignal(t, mask, w, h);
            if (r.Material == Material.Nuclei) Tighten(mask, s, w, h, area);
            parts = r.Material == Material.Nuclei ? Nuclei(mask, w, h) : Parts(mask, w, h);
            return mask;
        }

        /// <summary>A patchy nucleus can have a gap that opens to the outside, and then it looks bent or falls apart. When closing
        /// such gaps turns a bent piece into a round one, the round one is used. Whole nuclei stay as they are, so two that touch stay apart.</summary>
        private static void Mend(bool[] mask, int w, int h, Rectangle area, float by, List<List<int>> parts)
        {
            if (!parts.Exists(delegate(List<int> g) { return Solid(g, w) < 0.88; })) return;
            bool[] closed = (bool[])mask.Clone();
            Close(closed, w, h, area, by);
            FillHoles(closed, w, area);
            // The same for the dark: this takes off thin spikes that closing left behind.
            for (int i = 0; i < closed.Length; i++) closed[i] = !closed[i];
            Close(closed, w, h, area, by);
            for (int i = 0; i < closed.Length; i++) closed[i] = !closed[i];
            foreach (List<int> whole in Nuclei(closed, w, h))
            {
                HashSet<int> inside = new HashSet<int>(whole);
                List<List<int>> pieces = parts.FindAll(delegate(List<int> g) { return g.FindAll(inside.Contains).Count * 2 > g.Count; });
                if (pieces.Count == 0 || Solid(whole, w) < 0.88) continue;
                List<int> largest = pieces[0];
                int sum = 0;
                foreach (List<int> g in pieces) { sum += g.Count; if (g.Count > largest.Count) largest = g; }
                if (Solid(largest, w) >= 0.88 || largest.Count * 2 < sum || whole.Count > sum * 1.6) continue;
                List<int> free = new List<int>(whole);
                foreach (List<int> g in parts) if (!pieces.Contains(g)) { HashSet<int> theirs = new HashSet<int>(g); free.RemoveAll(theirs.Contains); }
                foreach (List<int> g in pieces) { parts.Remove(g); foreach (int i in g) mask[i] = false; }
                foreach (int i in free) mask[i] = true;
                parts.Add(free);
            }
        }

        /// <summary>How much of the tightest shape without dents is filled.</summary>
        private static double Solid(List<int> part, int w)
        {
            Dictionary<int, int> first = new Dictionary<int, int>(), last = new Dictionary<int, int>();
            foreach (int i in part)
            {
                int y = i / w, x = i % w, k;
                if (!first.TryGetValue(y, out k) || x < k) first[y] = x;
                if (!last.TryGetValue(y, out k) || x > k) last[y] = x;
            }
            List<Point> corners = new List<Point>();
            foreach (KeyValuePair<int, int> k in first)
            {
                corners.Add(new Point(k.Value, k.Key)); corners.Add(new Point(k.Value, k.Key + 1));
                corners.Add(new Point(last[k.Key] + 1, k.Key)); corners.Add(new Point(last[k.Key] + 1, k.Key + 1));
            }
            return part.Count / Scoring.Hull(corners.ToArray());
        }

        /// <summary>Closes gaps narrower than twice "by", also those that are open to the outside.</summary>
        private static void Close(bool[] mask, int w, int h, Rectangle area, float by)
        {
            bool[] other = new bool[w * h];
            for (int i = 0; i < other.Length; i++) other[i] = !mask[i];
            float[] away = Distance(other, w, h);
            for (int i = 0; i < other.Length; i++) other[i] = away[i] <= by;
            away = Distance(other, w, h);
            for (int y = area.Top; y < area.Bottom; y++)
                for (int x = area.Left; x < area.Right; x++) if (away[y * w + x] > by) mask[y * w + x] = true;
        }

        /// <summary>In a colour picture a bright signal hides the DNA colour below it. When stained DNA
        /// surrounds enough of the signal, the DNA is taken to go on below it.</summary>
        private static void CoverSignal(Signal t, bool[] mask, int w, int h)
        {
            HashSet<int> ring = new HashSet<int>();
            foreach (int i in t.Pixels)
            {
                if (t.Pixels.Contains(i - 1) && t.Pixels.Contains(i + 1) && t.Pixels.Contains(i - w) && t.Pixels.Contains(i + w)) continue; // not at its edge
                for (int dy = -3; dy <= 3; dy++)
                    for (int dx = -3; dx <= 3; dx++)
                    {
                        int x = i % w + dx, y = i / w + dy;
                        if (x >= 0 && y >= 0 && x < w && y < h && !t.Pixels.Contains(y * w + x)) ring.Add(y * w + x);
                    }
            }
            int on = 0;
            foreach (int i in ring) if (mask[i]) on++;
            if (on * 5 >= ring.Count) foreach (int i in t.Pixels) mask[i] = true;
        }

        /// <summary>One very bright nucleus must not hide faint ones, so the first cut is low. Then each nucleus
        /// gets a cut of its own, halfway between the background and its own brightness.</summary>
        private static void Tighten(bool[] mask, float[] s, int w, int h, Rectangle area)
        {
            List<float> dark = new List<float>();
            for (int y = area.Top; y < area.Bottom; y++)
                for (int x = area.Left; x < area.Right; x++) if (!mask[y * w + x]) dark.Add(s[y * w + x]);
            dark.Sort();
            float back = dark.Count == 0 ? 0 : dark[dark.Count / 2];
            FillHoles(mask, w, area);
            foreach (List<int> g in Nuclei(mask, w, h))
            {
                List<float> own = new List<float>();
                foreach (int i in g) own.Add(s[i]);
                own.Sort();
                float cut = back + 0.5f * (own[own.Count * 3 / 4] - back);
                foreach (int i in g) if (s[i] < cut) mask[i] = false;
            }
            FillHoles(mask, w, area);
        }

        /// <summary>Parts the stained area into nuclei. Two nuclei that touch are joined by a neck, so the distance
        /// to the edge is smaller there than in the middle of each.</summary>
        private static List<List<int>> Nuclei(bool[] mask, int w, int h)
        {
            float[] height = Blur(Distance(mask, w, h), w, h, 1f);
            List<int> order = new List<int>();
            for (int i = 0; i < mask.Length; i++) if (mask[i]) order.Add(i);
            int[] label;
            return Flood(order, height, w, h, 0.88f, out label);
        }

        private static void Shape(DnaObject o, List<int> part, int w)
        {
            double sx = 0, sy = 0;
            int x0 = int.MaxValue, y0 = int.MaxValue, x1 = 0, y1 = 0;
            foreach (int i in part)
            {
                int x = i % w, y = i / w;
                sx += x; sy += y;
                x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y);
            }
            o.Box = Rectangle.FromLTRB(x0, y0, x1 + 1, y1 + 1);
            o.CentreX = sx / part.Count; o.CentreY = sy / part.Count;
            double xx = 0, yy = 0, xy = 0;
            foreach (int i in part)
            {
                double dx = i % w - o.CentreX, dy = i / w - o.CentreY;
                xx += dx * dx; yy += dy * dy; xy += dx * dy;
            }
            double angle = 0.5 * Math.Atan2(2 * xy, xx - yy);
            o.AxisX = Math.Cos(angle); o.AxisY = Math.Sin(angle);
            double low = double.MaxValue, high = double.MinValue, side0 = double.MaxValue, side1 = double.MinValue;
            foreach (int i in part)
            {
                double dx = i % w - o.CentreX, dy = i / w - o.CentreY;
                double along = dx * o.AxisX + dy * o.AxisY, across = dy * o.AxisX - dx * o.AxisY;
                low = Math.Min(low, along); high = Math.Max(high, along);
                side0 = Math.Min(side0, across); side1 = Math.Max(side1, across);
            }
            o.Low = low; o.High = high;
            double length = high - low + 1, width = side1 - side0 + 1;
            o.Aspect = length / width;
            // A bent chromosome, or two lying across each other, leaves much of its box empty.
            o.Straight = o.Aspect >= 1.7 && part.Count / (length * width) >= 0.6;
        }

        // ---------- signals ----------

        private static void FindSignals(Picture p, Channel c, Rectangle area, Result r, int nuclei)
        {
            int w = p.Width, h = p.Height;
            float darkest, brightest;
            Range(c.Data, out darkest, out brightest);
            if (brightest - darkest < 5) return; // empty
            float[] s = Blur(c.Data, w, h, 1f);
            float wide = Math.Max(8f, Math.Min(area.Width, area.Height) / 20f);
            float[] back = WideBlur(c.Data, w, h, wide);

            if (nuclei > 1) LevelNuclei(s, back, r, w * h);

            // Background noise, measured in a way that a few bright spots cannot upset.
            List<float> values = new List<float>();
            float top = 0;
            int every = 1 + area.Width * area.Height / 200000, count = 0; // a sample is enough, and much faster to sort
            for (int y = area.Top; y < area.Bottom; y++)
                for (int x = area.Left; x < area.Right; x++)
                {
                    if (nuclei > 1 && r.ObjectMap[y * w + x] == 0) continue;
                    float v = s[y * w + x] - back[y * w + x];
                    if (count++ % every == 0) values.Add(v);
                    if (v > top) top = v;
                }
            if (values.Count == 0) return;
            values.Sort();
            float middle = values[values.Count / 2];
            float spread = values[(int)(values.Count * 0.84)] - middle;
            // In small nuclei the signals themselves fill much of the upper half. The lower half holds none.
            if (nuclei > 1) spread = Math.Min(spread, middle - values[(int)(values.Count * 0.16)]);
            float noise = Math.Max(spread, p.Merged ? c.Full / 255f : 1f);
            // Sensitivity runs from strict (1) to generous (10). A signal must stand out from the noise and be a fair fraction
            // of the brightest signal in its own channel. In a colour picture it must also be visible, which means nothing for
            // raw values, because a good raw picture may use only a small part of the scale.
            float step = (10 - Math.Max(1, Math.Min(10, c.Sensitivity))) / 9f;
            float cut = Math.Max(middle + noise * (4f + 8f * step), p.Merged ? c.Full * (0.04f + 0.13f * step) : 0);
            if (top < cut) return;

            float[] height = new float[w * h];
            for (int y = area.Top; y < area.Bottom; y++)
                for (int x = area.Left; x < area.Right; x++) height[y * w + x] = s[y * w + x] - back[y * w + x];
            // With many nuclei, one bright speck of dirt must not hide the signals of all of them. So the brightest signal
            // gives way to the middle one of as many signals as there are nuclei.
            int[] label;
            List<List<int>> groups;
            if (nuclei > 1)
            {
                groups = Flood(Above(height, cut, w, area), height, w, h, 0.75f, out label);
                List<float> peaks = new List<float>();
                foreach (List<int> g in groups) if (g.Count >= 4) peaks.Add(height[g[0]]);
                peaks.Sort();
                if (peaks.Count > 0) top = peaks[Math.Max(0, peaks.Count - 1 - nuclei / 2)];
            }
            cut = Math.Max(cut, top * (0.08f + 0.40f * step));
            groups = Flood(Above(height, cut, w, area), height, w, h, 0.75f, out label);
            foreach (List<int> g in groups)
            {
                // The size at half of its own height does not depend on how bright it is. A single hot pixel stays below 6.
                Grow(g, height, label, w, area);
                if (g.Count < 6) continue;
                r.Signals.Add(Measure(p, c, g, label));
            }
        }

        /// <summary>A nucleus glows a little by itself. What is usual inside each one is its background, so that this glow
        /// does not pass for noise and hide weak signals.</summary>
        private static void LevelNuclei(float[] s, float[] back, Result r, int size)
        {
            List<float>[] inside = new List<float>[r.Objects.Count + 1];
            float[] level = new float[inside.Length];
            for (int k = 1; k < inside.Length; k++) inside[k] = new List<float>();
            for (int i = 0; i < size; i++) if (r.ObjectMap[i] > 0) inside[r.ObjectMap[i]].Add(s[i]);
            for (int k = 1; k < inside.Length; k++) { inside[k].Sort(); if (inside[k].Count > 0) level[k] = inside[k][inside[k].Count / 2]; }
            for (int i = 0; i < size; i++) if (r.Reach[i] > 0) back[i] = Math.Min(back[i], level[r.Reach[i]]);
        }

        private static List<int> Above(float[] height, float cut, int w, Rectangle area)
        {
            List<int> order = new List<int>();
            for (int y = area.Top; y < area.Bottom; y++)
                for (int x = area.Left; x < area.Right; x++)
                    if (height[y * w + x] >= cut) order.Add(y * w + x);
            return order;
        }

        /// <summary>A weak spot reaches above the common cut only with its tip. This adds the rest, down to half its height.</summary>
        private static void Grow(List<int> g, float[] height, int[] label, int w, Rectangle area)
        {
            int top = g[0]; // the flood starts at the highest pixel
            float half = height[top] / 2;
            for (int n = 0; n < g.Count; n++)
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int x = g[n] % w + dx, y = g[n] / w + dy, i = y * w + x;
                        if (!area.Contains(x, y) || label[i] != 0 || height[i] < half || height[i] > height[g[n]]) continue; // only downhill, not up the next spot
                        label[i] = label[top];
                        g.Add(i);
                    }
        }

        /// <summary>Floods from the highest pixel down. Two hills that meet stay apart only if there is a real dip
        /// between them: lower than "dip" times the smaller hill.</summary>
        private static List<List<int>> Flood(List<int> order, float[] height, int w, int h, float dip, out int[] label)
        {
            order.Sort(delegate(int a, int b) { int k = height[b].CompareTo(height[a]); return k != 0 ? k : a.CompareTo(b); });
            label = new int[w * h];
            List<int> parent = new List<int>(); parent.Add(0);
            List<float> peak = new List<float>(); peak.Add(0);
            foreach (int i in order)
            {
                int x = i % w, y = i / w, mine = 0;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int nx = x + dx, ny = y + dy;
                        if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                        int other = label[ny * w + nx];
                        if (other == 0) continue;
                        other = Root(parent, other);
                        if (mine == 0) { mine = other; continue; }
                        if (mine == other) continue;
                        int big = peak[mine] >= peak[other] ? mine : other, small = big == mine ? other : mine;
                        if (height[i] > peak[small] * dip) parent[small] = big;
                        mine = big;
                    }
                if (mine == 0) { mine = parent.Count; parent.Add(mine); peak.Add(height[i]); }
                label[i] = mine;
            }
            Dictionary<int, List<int>> groups = new Dictionary<int, List<int>>();
            List<List<int>> all = new List<List<int>>();
            foreach (int i in order)
            {
                int k = Root(parent, label[i]);
                List<int> g;
                if (!groups.TryGetValue(k, out g)) { groups[k] = g = new List<int>(); all.Add(g); }
                g.Add(i);
            }
            return all;
        }

        private static int Root(List<int> parent, int k)
        {
            while (parent[k] != k) { parent[k] = parent[parent[k]]; k = parent[k]; }
            return k;
        }

        private static Signal Measure(Picture p, Channel c, List<int> g, int[] label)
        {
            int w = p.Width, h = p.Height;
            Signal s = new Signal();
            s.Channel = c;
            s.Pixels = new HashSet<int>(g);
            s.Area = g.Count;
            int x0 = int.MaxValue, y0 = int.MaxValue, x1 = 0, y1 = 0;
            foreach (int i in g)
            {
                x0 = Math.Min(x0, i % w); x1 = Math.Max(x1, i % w); y0 = Math.Min(y0, i / w); y1 = Math.Max(y1, i / w);
            }
            s.Box = Rectangle.FromLTRB(x0, y0, x1 + 1, y1 + 1);

            // Local background: the middle value of a ring around the signal, without other signals.
            List<float> ring = new List<float>();
            for (int y = Math.Max(0, y0 - 6); y <= Math.Min(h - 1, y1 + 6); y++)
                for (int x = Math.Max(0, x0 - 6); x <= Math.Min(w - 1, x1 + 6); x++)
                    if (label[y * w + x] == 0 && (x < x0 - 2 || x > x1 + 2 || y < y0 - 2 || y > y1 + 2)) ring.Add(c.Data[y * w + x]);
            ring.Sort();
            float back = ring.Count == 0 ? 0 : ring[ring.Count / 2];

            double sx = 0, sy = 0, weight = 0;
            foreach (int i in g)
            {
                float raw = c.Data[i], v = Math.Max(0, raw - back);
                if (raw >= c.Full * 0.995f) s.Clipped = true;
                if (p.Merged && !p.BlueDna && raw + p.Dna.Data[i] >= 253) s.Clipped = true;
                s.Peak = Math.Max(s.Peak, v);
                s.Total += v;
                sx += v * (i % w); sy += v * (i / w); weight += v;
            }
            if (weight <= 0) { sx = x0 + x1; sy = y0 + y1; weight = 2; }
            s.X = sx / weight; s.Y = sy / weight;
            s.Mean = (float)(s.Total / g.Count);
            return s;
        }

        /// <summary>Which stained object the signal lies on, and where on it.</summary>
        /// <summary>The object that at least a quarter of the signal lies on, or 0.</summary>
        private static int Under(Signal s, int[] map)
        {
            Dictionary<int, int> on = new Dictionary<int, int>();
            foreach (int i in s.Pixels)
            {
                int o = map[i];
                if (o > 0) { int n; on.TryGetValue(o, out n); on[o] = n + 1; }
            }
            int best = 0, count = 0;
            foreach (KeyValuePair<int, int> k in on) if (k.Value > count) { best = k.Key; count = k.Value; }
            return count * 4 < s.Pixels.Count ? 0 : best;
        }

        /// <summary>The nuclei with a narrow rim added. The stain fades towards the edge, so a signal just outside
        /// the outline still belongs to the nucleus.</summary>
        private static int[] Widen(int[] map, int w, int h, int by)
        {
            int[] wide = (int[])map.Clone();
            for (int n = 0; n < by; n++)
            {
                int[] last = (int[])wide.Clone();
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int i = y * w + x;
                        if (last[i] != 0) continue;
                        wide[i] = x > 0 && last[i - 1] > 0 ? last[i - 1] : x < w - 1 && last[i + 1] > 0 ? last[i + 1]
                            : y > 0 && last[i - w] > 0 ? last[i - w] : y < h - 1 ? last[i + w] : 0;
                    }
            }
            return wide;
        }

        private static void Locate(Signal s, Result r, float[] depth, int w, int h)
        {
            int best = Under(s, r.ObjectMap);
            if (best == 0 && r.Reach != null) { best = Under(s, r.Reach); s.AtRim = best > 0; }
            if (best == 0) return;
            DnaObject d = s.On = r.Objects[best - 1];
            if (r.Material == Material.Chromosomes && d.Straight)
            {
                double along = (s.X - d.CentreX) * d.AxisX + (s.Y - d.CentreY) * d.AxisY;
                double t = Math.Max(0, Math.Min(1, (along - d.Low) / Math.Max(1, d.High - d.Low)));
                s.FromEnd = Math.Min(t, 1 - t);
            }
            if (r.Material == Material.Nuclei && d.Deepest > 0)
            {
                int cx = Math.Max(0, Math.Min(w - 1, (int)Math.Round(s.X))), cy = Math.Max(0, Math.Min(h - 1, (int)Math.Round(s.Y)));
                s.Depth = r.ObjectMap[cy * w + cx] == best ? Math.Min(1, depth[cy * w + cx] / d.Deepest) : 0;
            }
        }

        // ---------- picture tools ----------

        public static float[] Blur(float[] data, int w, int h, float sigma)
        {
            int n = Math.Max(1, (int)Math.Ceiling(sigma * 3));
            float[] k = new float[2 * n + 1];
            float sum = 0;
            for (int i = -n; i <= n; i++) sum += k[i + n] = (float)Math.Exp(-i * i / (2.0 * sigma * sigma));
            for (int i = 0; i < k.Length; i++) k[i] /= sum;
            float[] a = new float[w * h], b = new float[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float v = 0;
                    for (int i = -n; i <= n; i++) { int q = x + i; v += k[i + n] * data[y * w + (q < 0 ? 0 : q >= w ? w - 1 : q)]; }
                    a[y * w + x] = v;
                }
            for (int y = 0; y < h; y++)
                for (int i = -n; i <= n; i++)
                {
                    int q = y + i;
                    int row = (q < 0 ? 0 : q >= h ? h - 1 : q) * w;
                    float f = k[i + n];
                    for (int x = 0; x < w; x++) b[y * w + x] += f * a[row + x];
                }
            return b;
        }

        /// <summary>The same as Blur for a large sigma, worked out on a smaller copy because it is much faster.</summary>
        private static float[] WideBlur(float[] data, int w, int h, float sigma)
        {
            int f = Math.Max(1, (int)(sigma / 4)), sw = (w + f - 1) / f, sh = (h + f - 1) / f;
            float[] small = new float[sw * sh];
            int[] n = new int[sw * sh];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++) { int i = y / f * sw + x / f; small[i] += data[y * w + x]; n[i]++; }
            for (int i = 0; i < small.Length; i++) small[i] /= n[i];
            small = Blur(small, sw, sh, sigma / f);
            float[] full = new float[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = Math.Max(0, Math.Min(sh - 1, (y + 0.5f) / f - 0.5f));
                int y0 = (int)v, y1 = Math.Min(sh - 1, y0 + 1);
                for (int x = 0; x < w; x++)
                {
                    float u = Math.Max(0, Math.Min(sw - 1, (x + 0.5f) / f - 0.5f));
                    int x0 = (int)u, x1 = Math.Min(sw - 1, x0 + 1);
                    float a = small[y0 * sw + x0] * (1 - u + x0) + small[y0 * sw + x1] * (u - x0);
                    float b = small[y1 * sw + x0] * (1 - u + x0) + small[y1 * sw + x1] * (u - x0);
                    full[y * w + x] = a * (1 - v + y0) + b * (v - y0);
                }
            }
            return full;
        }

        public static void Range(float[] data, out float low, out float high)
        {
            low = float.MaxValue; high = float.MinValue;
            foreach (float v in data) { if (v < low) low = v; if (v > high) high = v; }
            if (data.Length == 0) { low = 0; high = 0; }
        }

        /// <summary>Otsu's method: the brightness that best parts a picture into dark and bright.</summary>
        public static float Otsu(float[] data, int w, Rectangle area)
        {
            double parted;
            return Otsu(data, w, area, out parted);
        }

        /// <summary>"parted" is 1 for two clean groups and about 0.64 for nothing but noise.</summary>
        public static float Otsu(float[] data, int w, Rectangle area, out double parted)
        {
            parted = 0;
            float low = float.MaxValue, high = float.MinValue;
            for (int y = area.Top; y < area.Bottom; y++)
                for (int x = area.Left; x < area.Right; x++) { float v = data[y * w + x]; if (v < low) low = v; if (v > high) high = v; }
            if (high <= low) return high;
            double[] bins = new double[256];
            float scale = 255f / (high - low);
            for (int y = area.Top; y < area.Bottom; y++)
                for (int x = area.Left; x < area.Right; x++) bins[(int)((data[y * w + x] - low) * scale)]++;
            double total = 0, sum = 0, squares = 0, n0 = 0, s0 = 0, best = -1;
            int cut = 0;
            for (int i = 0; i < 256; i++) { total += bins[i]; sum += i * bins[i]; squares += (double)i * i * bins[i]; }
            for (int i = 0; i < 255; i++)
            {
                n0 += bins[i]; s0 += i * bins[i];
                double n1 = total - n0;
                if (n0 == 0 || n1 == 0) continue;
                double gap = s0 / n0 - (sum - s0) / n1, between = n0 * n1 * gap * gap;
                if (between > best) { best = between; cut = i; }
            }
            double spread = squares * total - sum * sum;
            if (spread > 0) parted = best / spread;
            return low + (cut + 1) / scale;
        }

        private static List<List<int>> Parts(bool[] mask, int w, int h)
        {
            List<List<int>> all = new List<List<int>>();
            bool[] seen = new bool[mask.Length];
            for (int start = 0; start < mask.Length; start++)
            {
                if (!mask[start] || seen[start]) continue;
                List<int> part = new List<int>();
                part.Add(start);
                seen[start] = true;
                for (int at = 0; at < part.Count; at++)
                {
                    int x = part[at] % w, y = part[at] / w;
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int nx = x + dx, ny = y + dy, k = ny * w + nx;
                            if (nx < 0 || ny < 0 || nx >= w || ny >= h || seen[k] || !mask[k]) continue;
                            seen[k] = true;
                            part.Add(k);
                        }
                }
                all.Add(part);
            }
            return all;
        }

        private static void FillHoles(bool[] mask, int w, Rectangle area)
        {
            bool[] outside = new bool[mask.Length];
            Stack<int> todo = new Stack<int>();
            for (int x = area.Left; x < area.Right; x++) { todo.Push(area.Top * w + x); todo.Push((area.Bottom - 1) * w + x); }
            for (int y = area.Top; y < area.Bottom; y++) { todo.Push(y * w + area.Left); todo.Push(y * w + area.Right - 1); }
            while (todo.Count > 0)
            {
                int i = todo.Pop(), x = i % w, y = i / w;
                if (outside[i] || mask[i]) continue;
                outside[i] = true;
                if (x > area.Left) todo.Push(i - 1);
                if (x < area.Right - 1) todo.Push(i + 1);
                if (y > area.Top) todo.Push(i - w);
                if (y < area.Bottom - 1) todo.Push(i + w);
            }
            for (int y = area.Top; y < area.Bottom; y++)
                for (int x = area.Left; x < area.Right; x++) if (!outside[y * w + x]) mask[y * w + x] = true;
        }

        /// <summary>Distance of each marked pixel to the nearest unmarked one (3-4 chamfer, about 5% off).</summary>
        private static float[] Distance(bool[] mask, int w, int h)
        {
            float[] d = new float[w * h];
            for (int i = 0; i < d.Length; i++) d[i] = mask[i] ? 1e9f : 0;
            for (int pass = 0; pass < 2; pass++)
                for (int k = 0; k < d.Length; k++)
                {
                    int i = pass == 0 ? k : d.Length - 1 - k, x = i % w, y = i / w, s = pass == 0 ? -1 : 1;
                    if (d[i] == 0) continue;
                    if (x + s >= 0 && x + s < w) d[i] = Math.Min(d[i], d[i + s] + 1f);
                    else d[i] = Math.Min(d[i], 1f);
                    if (y + s < 0 || y + s >= h) { d[i] = Math.Min(d[i], 1f); continue; }
                    d[i] = Math.Min(d[i], d[i + s * w] + 1f);
                    if (x > 0) d[i] = Math.Min(d[i], d[i + s * w - 1] + 1.3333f);
                    if (x < w - 1) d[i] = Math.Min(d[i], d[i + s * w + 1] + 1.3333f);
                }
            return d;
        }
    }
}
