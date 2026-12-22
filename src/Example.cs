using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Lociscope
{
    /// <summary>A drawn picture with known answers, to try the program and to test it.</summary>
    public static class Example
    {
        public class Spot { public double X, Y; public string Colour; public double Share; }

        public static readonly List<Spot> Spots = new List<Spot>();

        public static Bitmap Chromosomes()
        {
            Spots.Clear();
            Bitmap b = new Bitmap(520, 400);
            using (Graphics g = Graphics.FromImage(b))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.FromArgb(6, 6, 6));
                // centre x, y, length, angle in degrees
                int[,] c = { { 90, 80, 90, 20 }, { 230, 70, 70, 100 }, { 400, 80, 80, 150 }, { 110, 220, 60, 60 }, { 260, 200, 84, 5 }, { 420, 210, 64, 85 }, { 120, 330, 72, 170 }, { 300, 330, 56, 40 } };
                for (int i = 0; i < c.GetLength(0); i++) Rod(g, c[i, 0], c[i, 1], c[i, 2], c[i, 3]);
                Put(g, c, 0, 0.50, Color.FromArgb(40, 235, 40), "Green");
                Put(g, c, 4, 0.50, Color.FromArgb(40, 235, 40), "Green");
                Put(g, c, 2, 0.05, Color.FromArgb(235, 40, 40), "Red");
                Put(g, c, 6, 0.05, Color.FromArgb(235, 40, 40), "Red");
                Put(g, c, 5, 0.25, Color.FromArgb(235, 30, 235), "Magenta");
            }
            return b;
        }

        private static void Rod(Graphics g, int x, int y, int length, int angle)
        {
            double a = angle * Math.PI / 180, dx = Math.Cos(a) * (length - 18) / 2, dy = Math.Sin(a) * (length - 18) / 2;
            using (Pen p = new Pen(Color.FromArgb(125, 125, 125), 18))
            {
                p.StartCap = p.EndCap = LineCap.Round;
                g.DrawLine(p, (float)(x - dx), (float)(y - dy), (float)(x + dx), (float)(y + dy));
            }
        }

        private static void Put(Graphics g, int[,] c, int i, double share, Color colour, string name)
        {
            double a = c[i, 3] * Math.PI / 180, along = (share - 0.5) * c[i, 2];
            Spot s = new Spot();
            s.X = c[i, 0] + Math.Cos(a) * along;
            s.Y = c[i, 1] + Math.Sin(a) * along;
            s.Colour = name;
            s.Share = share;
            using (Brush b = new SolidBrush(colour)) g.FillEllipse(b, (float)s.X - 6, (float)s.Y - 6, 12, 12);
            Spots.Add(s);
        }
    }
}
