using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace Lociscope
{
    /// <summary>The answer in large figures: how many signals each dye has.</summary>
    public class Counts : Control
    {
        private Picture picture;
        private Result result;
        private List<KeyValuePair<string, int>> patterns = new List<KeyValuePair<string, int>>();
        private readonly Font figure = Ui.Face(26f, FontStyle.Bold), name = Ui.Face(10f, FontStyle.Bold), small = Ui.Face(9f, FontStyle.Regular);

        public Counts()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.ResizeRedraw, true);
            Height = 60;
        }

        public void Show(Picture p, Result r)
        {
            picture = p;
            result = r;
            patterns = p != null && r.Material == Material.Nuclei ? Report.Patterns(p, r) : new List<KeyValuePair<string, int>>();
            int rows = p == null ? 0 : p.Channels.FindAll(delegate(Channel c) { return !c.IsDna && c.Used; }).Count;
            float k;
            using (Graphics g = CreateGraphics()) k = g.DpiX / 96f;
            Height = (int)(k * (rows * 56 + 26 + (patterns.Count == 0 ? 0 : 30 + Math.Min(5, patterns.Count) * 22)));
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            float k = g.DpiX / 96f;
            using (Brush text = new SolidBrush(Ui.Text))
            using (Brush muted = new SolidBrush(Ui.Muted))
            {
                if (result == null)
                {
                    g.DrawString("No picture yet", name, muted, 0, 0);
                    return;
                }
                float y = 0;
                foreach (Channel c in picture.Channels)
                {
                    if (c.IsDna || !c.Used) continue;
                    List<Signal> own = Report.Counted(result).FindAll(delegate(Signal s) { return s.Channel == c; });
                    int on = own.FindAll(delegate(Signal s) { return s.On != null; }).Count;
                    using (Brush paint = new SolidBrush(Picture.Paint(c.Colour)))
                        g.DrawString(own.Count.ToString(CultureInfo.InvariantCulture), figure, paint, -4 * k, y);
                    g.DrawString(c.Dye + (c.Probe.Length > 0 ? ", " + c.Probe : ""), name, text, 58 * k, y + 6 * k);
                    g.DrawString((own.Count == 1 ? "signal" : "signals") + (picture.Dna == null ? "" : ", " + on + " on DNA"), small, muted, 58 * k, y + 26 * k);
                    y += 56 * k;
                }
                int left = result.Objects.FindAll(delegate(DnaObject o) { return o.Ignored; }).Count, used = result.Objects.Count - left;
                g.DrawString(result.Material != Material.Nuclei || picture.Dna == null ? Report.Stain(picture, result)
                    : used + (used == 1 ? " nucleus counted" : " nuclei counted") + (left == 0 ? "" : ", " + left + " left out"), small, muted, 0, y + 4 * k);
                if (patterns.Count == 0) return;
                y += 32 * k;
                // Each pattern with its share as a bar.
                for (int i = 0; i < patterns.Count && i < 5; i++, y += 22 * k)
                {
                    float share = patterns[i].Value / (float)used, room = Width - 150 * k;
                    g.DrawString(patterns[i].Key, name, text, 0, y);
                    using (Brush bar = new SolidBrush(Ui.Picked)) g.FillRectangle(bar, 84 * k, y + 3 * k, Math.Max(2, room * share), 13 * k);
                    g.DrawString(patterns[i].Value + " (" + (share * 100).ToString("0", CultureInfo.InvariantCulture) + "%)", small, muted, Width - 64 * k, y + k);
                }
            }
        }
    }
}
