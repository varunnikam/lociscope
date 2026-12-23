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
            int rows = p == null ? 0 : p.Channels.FindAll(delegate(Channel c) { return !c.IsDna; }).Count;
            float k;
            using (Graphics g = CreateGraphics()) k = g.DpiX / 96f;
            Height = (int)(k * (rows * 56 + 26));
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
                    if (c.IsDna) continue;
                    List<Signal> own = Report.Counted(result).FindAll(delegate(Signal s) { return s.Channel == c; });
                    int on = own.FindAll(delegate(Signal s) { return s.On != null; }).Count;
                    using (Brush paint = new SolidBrush(Picture.Paint(c.Colour)))
                        g.DrawString(own.Count.ToString(CultureInfo.InvariantCulture), figure, paint, -4 * k, y);
                    g.DrawString(c.Dye + (c.Probe.Length > 0 ? ", " + c.Probe : ""), name, text, 58 * k, y + 6 * k);
                    g.DrawString((own.Count == 1 ? "signal" : "signals") + (picture.Dna == null ? "" : ", " + on + " on DNA"), small, muted, 58 * k, y + 26 * k);
                    y += 56 * k;
                }
                g.DrawString(Report.Stain(picture, result), small, muted, 0, y + 4 * k);
            }
        }
    }
}
