using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Lociscope
{
    /// <summary>Shows the picture. Drag to choose an area, turn the wheel to zoom, click a signal to pick it.</summary>
    public class PictureView : ScrollableControl
    {
        public event EventHandler AreaChosen;
        public event Action<PointF> Clicked;
        private Bitmap image;
        private float scale = 1;
        private bool fit = true, dragging;
        private Point start, now;
        public Rectangle Area;
        public Result Result;
        public Signal Chosen;
        public DnaObject ChosenNucleus;
        public Picture Picture;
        public event Action<PointF> DoubleClicked;

        public PictureView()
        {
            DoubleBuffered = true;
            AutoScroll = true;
            BackColor = Color.Black;
            SetStyle(ControlStyles.Selectable | ControlStyles.ResizeRedraw, true);
        }

        public float Zoom { get { return scale; } }

        public void SetImage(Bitmap b)
        {
            image = b;
            Area = b == null ? Rectangle.Empty : new Rectangle(0, 0, b.Width, b.Height);
            Result = null;
            Chosen = null;
            ChosenNucleus = null;
            FitToWindow();
        }

        /// <summary>The same picture drawn again, so the area and zoom stay.</summary>
        public void ReplaceImage(Bitmap b) { image = b; Invalidate(); }

        public void FitToWindow()
        {
            fit = true;
            if (image == null || ClientSize.Width < 10 || ClientSize.Height < 10) { Invalidate(); return; }
            AutoScrollMinSize = Size.Empty;
            scale = Math.Min((float)ClientSize.Width / image.Width, (float)ClientSize.Height / image.Height);
            Invalidate();
        }

        public void SetZoom(float wanted, Point around)
        {
            if (image == null) return;
            PointF keep = ToPicture(around);
            fit = false;
            scale = Math.Max(0.05f, Math.Min(16f, wanted));
            AutoScrollMinSize = new Size((int)(image.Width * scale), (int)(image.Height * scale));
            AutoScrollPosition = new Point((int)(keep.X * scale) - around.X, (int)(keep.Y * scale) - around.Y);
            Invalidate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (fit) FitToWindow();
        }

        private PointF Origin()
        {
            float x = AutoScrollPosition.X, y = AutoScrollPosition.Y;
            if (image.Width * scale < ClientSize.Width) x = (ClientSize.Width - image.Width * scale) / 2;
            if (image.Height * scale < ClientSize.Height) y = (ClientSize.Height - image.Height * scale) / 2;
            return new PointF(x, y);
        }

        public PointF ToPicture(Point p)
        {
            PointF o = Origin();
            return new PointF((p.X - o.X) / scale, (p.Y - o.Y) / scale);
        }

        private Rectangle Dragged()
        {
            PointF a = ToPicture(start), b = ToPicture(now);
            Rectangle r = Rectangle.FromLTRB((int)Math.Min(a.X, b.X), (int)Math.Min(a.Y, b.Y), (int)Math.Ceiling(Math.Max(a.X, b.X)), (int)Math.Ceiling(Math.Max(a.Y, b.Y)));
            r.Intersect(new Rectangle(0, 0, image.Width, image.Height));
            return r;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            if (image == null || e.Button != MouseButtons.Left) return;
            start = now = e.Location;
            dragging = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!dragging) return;
            now = e.Location;
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (!dragging) return;
            dragging = false;
            now = e.Location;
            if (Math.Abs(now.X - start.X) < 6 && Math.Abs(now.Y - start.Y) < 6)
            {
                if (Clicked != null) Clicked(ToPicture(e.Location));
            }
            else
            {
                Rectangle r = Dragged();
                if (r.Width >= 10 && r.Height >= 10)
                {
                    Area = r;
                    if (AreaChosen != null) AreaChosen(this, EventArgs.Empty);
                }
            }
            Invalidate();
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (image != null && e.Button == MouseButtons.Left && DoubleClicked != null) DoubleClicked(ToPicture(e.Location));
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            SetZoom(scale * (e.Delta > 0 ? 1.25f : 0.8f), e.Location);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            if (image == null)
            {
                using (StringFormat middle = new StringFormat())
                {
                    middle.Alignment = middle.LineAlignment = StringAlignment.Center;
                    g.DrawString("Drop a FISH picture here\n\nor press Open picture above", Font, Brushes.Gainsboro, ClientRectangle, middle);
                }
                return;
            }
            PointF o = Origin();
            g.InterpolationMode = scale > 3 ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBilinear;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(image, new RectangleF(o.X, o.Y, image.Width * scale, image.Height * scale), new RectangleF(0, 0, image.Width, image.Height), GraphicsUnit.Pixel);
            g.PixelOffsetMode = PixelOffsetMode.Default;

            Rectangle a = dragging ? Dragged() : Area;
            if (a.Width < image.Width || a.Height < image.Height)
            {
                Rectangle box = new Rectangle((int)(o.X + a.X * scale), (int)(o.Y + a.Y * scale), (int)(a.Width * scale), (int)(a.Height * scale));
                using (Region outside = new Region(new RectangleF(o.X, o.Y, image.Width * scale, image.Height * scale)))
                using (Brush dim = new SolidBrush(Color.FromArgb(130, 0, 0, 0)))
                {
                    outside.Exclude(box);
                    g.FillRegion(dim, outside);
                }
                g.DrawRectangle(Pens.White, box);
            }
            if (Result == null || Picture == null || dragging) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TranslateTransform(o.X, o.Y);
            Report.DrawNuclei(g, Picture, Result, scale, ChosenNucleus);
            Report.Draw(g, Result, scale, Chosen);
            g.ResetTransform();
        }
    }
}
