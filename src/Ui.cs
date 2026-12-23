using System;
using System.Drawing;
using System.Windows.Forms;

namespace Lociscope
{
    /// <summary>The colours, fonts and controls of the window. The picture stays black and the dyes are the only strong colours.</summary>
    public static class Ui
    {
        public static readonly Color Back = Color.FromArgb(24, 26, 29);
        public static readonly Color Field = Color.FromArgb(38, 41, 46);
        public static readonly Color Line = Color.FromArgb(52, 56, 62);
        public static readonly Color Text = Color.FromArgb(232, 232, 230);
        public static readonly Color Muted = Color.FromArgb(152, 158, 166);
        public static readonly Color Picked = Color.FromArgb(56, 66, 82);

        /// <summary>Segoe UI where Windows has it. Older Windows gets Tahoma.</summary>
        public static Font Face(float size, FontStyle style)
        {
            Font f = new Font("Segoe UI", size, style);
            if (f.Name == "Segoe UI") return f;
            f.Dispose();
            return new Font("Tahoma", size * 0.95f, style);
        }

        public static Button Button(string text, bool main, EventHandler click)
        {
            Button b = new Button();
            b.Text = text;
            b.AutoSize = true;
            b.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            b.MinimumSize = new Size(0, 30);
            b.Padding = new Padding(8, 0, 8, 0);
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderColor = main ? Text : Line;
            b.BackColor = main ? Text : Back;
            b.ForeColor = main ? Back : Text;
            b.FlatAppearance.MouseOverBackColor = main ? Color.White : Field;
            b.Margin = new Padding(0, 0, 8, 0);
            if (click != null) b.Click += click;
            return b;
        }

        public static Label Label(string text, Color colour)
        {
            Label l = new Label();
            l.Text = text;
            l.AutoSize = true;
            l.ForeColor = colour;
            l.Anchor = AnchorStyles.Left;
            return l;
        }

        public static void Dark(Control c)
        {
            c.BackColor = Field;
            c.ForeColor = Text;
            ComboBox box = c as ComboBox;
            if (box != null) box.FlatStyle = FlatStyle.Flat;
            TextBox t = c as TextBox;
            if (t != null) t.BorderStyle = BorderStyle.FixedSingle;
            NumericUpDown n = c as NumericUpDown;
            if (n != null) n.BorderStyle = BorderStyle.FixedSingle;
        }

        public static void Say(IWin32Window owner, string text)
        {
            MessageBox.Show(owner, text, "Lociscope", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }
}
