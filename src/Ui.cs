using System;
using System.Drawing;
using System.Windows.Forms;

namespace Lociscope
{
    /// <summary>Small helpers so every window is built the same way, with standard Windows controls.</summary>
    public static class Ui
    {
        public static Button Button(string text, EventHandler click)
        {
            Button b = new Button();
            b.Text = text;
            b.AutoSize = true;
            b.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            b.MinimumSize = new Size(80, 26);
            b.UseVisualStyleBackColor = true;
            b.Click += click;
            return b;
        }

        public static ListView List(params object[] columnsAndWidths)
        {
            ListView v = new ListView();
            v.View = View.Details;
            v.FullRowSelect = true;
            v.HideSelection = false;
            v.MultiSelect = false;
            v.Dock = DockStyle.Fill;
            for (int i = 0; i < columnsAndWidths.Length; i += 2)
                v.Columns.Add((string)columnsAndWidths[i], (int)columnsAndWidths[i + 1]);
            return v;
        }

        public static void Say(IWin32Window owner, string text)
        {
            MessageBox.Show(owner, text, "Lociscope", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }
}
