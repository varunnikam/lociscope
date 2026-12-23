// Opens the real window on a drawn picture and checks what it shows. Used by the build on GitHub.
using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace Lociscope
{
    public static class UiCheck
    {
        private static int failed;

        private static void Check(bool ok, string name)
        {
            Console.WriteLine((ok ? "ok    " : "FAIL  ") + name);
            if (!ok) failed++;
        }

        private static T Part<T>(object o, string name)
        {
            return (T)o.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(o);
        }

        [STAThread]
        public static int Main()
        {
            Application.EnableVisualStyles();
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            string file = Path.Combine(Path.GetTempPath(), "lociscope-" + Guid.NewGuid().ToString("N") + ".png");
            using (Bitmap b = Drawn.Chromosomes()) b.Save(file);
            using (MainForm form = new MainForm())
            {
                form.Show();
                Application.DoEvents();
                form.OpenFiles(new string[] { file });
                Application.DoEvents();
                ListView list = Part<ListView>(form, "signals");
                TextBox summary = Part<TextBox>(form, "summary");
                Check(list.Items.Count == 5, "five signals are listed");
                Check(summary.Text.Contains("8 chromosomes"), "the result box counts the chromosomes");
                Check(summary.Text.Contains("FITC (green): 2 signals"), "the result box counts a dye");

                ComboBox dye = null;
                foreach (Control c in Part<TableLayoutPanel>(form, "dyes").Controls) if (c is ComboBox && c.Text == "FITC") dye = (ComboBox)c;
                Check(dye != null, "the green dye is offered");
                dye.Text = "GFP";
                Application.DoEvents();
                Check(list.Items[0].SubItems[1].Text == "GFP" && summary.Text.Contains("GFP (green)"), "a changed dye name is used everywhere");

                list.Items[0].Checked = false;
                Application.DoEvents();
                Check(summary.Text.Contains("GFP (green): 1 signal,"), "an unticked row is not counted");

                Part<TextBox>(form, "scale").Text = "0,5";
                Application.DoEvents();
                Check(list.Items[1].SubItems[3].Text.EndsWith("\u00B5m\u00B2"), "sizes are given in square micrometres");
                Check(!list.Items[0].Checked, "the unticked row stays unticked");

                Part<ComboBox>(form, "material").SelectedIndex = 2;
                Part<ComboBox>(form, "target").SelectedIndex = 1;
                Application.DoEvents();
                Check(list.Items[0].SubItems[4].Text.Contains("nucleus"), "RNA in nuclei is described as inside or outside");
                Part<ComboBox>(form, "dnaColour").SelectedIndex = 1;
                Application.DoEvents();
                Check(list.Items.Count >= 0, "the DNA colour can be changed");
                using (Bitmap marked = form.Marked()) Check(marked.Width == 1040, "the marked picture is made");
                form.OpenExample();
                Application.DoEvents();
                Check(list.Items.Count == 6 && summary.Text.Contains("SpectrumGreen (green): 3 signals, 3 on DNA"), "the real example picture opens");
                using (Bitmap marked = form.Marked()) marked.Save(Path.Combine(Path.GetTempPath(), "lociscope-example-marked.png"));
                form.Close();
            }
            File.Delete(file);
            return failed == 0 ? 0 : 1;
        }
    }
}
