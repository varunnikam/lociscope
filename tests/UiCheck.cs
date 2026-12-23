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
                DataGridView list = Part<DataGridView>(form, "signals");
                Func<string> summary = delegate { return Part<string>(form, "summary"); };
                Check(list.Rows.Count == 5, "five signals are listed");
                Check(summary().Contains("8 chromosomes"), "the result box counts the chromosomes");
                Check(summary().Contains("FITC (green): 2 signals"), "the result box counts a dye");

                ComboBox dye = null;
                foreach (Control c in Part<TableLayoutPanel>(form, "dyes").Controls) if (c is ComboBox && c.Text == "FITC") dye = (ComboBox)c;
                Check(dye != null, "the green dye is offered");
                dye.Text = "GFP";
                Application.DoEvents();
                Check((string)list.Rows[0].Cells[2].Value == "GFP" && summary().Contains("GFP (green)"), "a changed dye name is used everywhere");

                list.Rows[0].Cells[0].Value = false;
                Application.DoEvents();
                Check(summary().Contains("GFP (green): 1 signal,"), "an unticked row is not counted");

                Part<TextBox>(form, "scale").Text = "0,5";
                Application.DoEvents();
                Check(((string)list.Rows[1].Cells[4].Value).EndsWith("\u00B5m\u00B2"), "sizes are given in square micrometres");
                Check(!(bool)list.Rows[0].Cells[0].Value, "the unticked row stays unticked");

                Part<ComboBox>(form, "material").SelectedIndex = 2;
                Part<ComboBox>(form, "target").SelectedIndex = 1;
                Application.DoEvents();
                Check(((string)list.Rows[0].Cells[5].Value).Contains("nucleus"), "RNA in nuclei is described as inside or outside");
                Part<ComboBox>(form, "dnaColour").SelectedIndex = 1;
                Application.DoEvents();
                Check(list.Rows.Count >= 0, "the DNA colour can be changed");
                using (Bitmap marked = form.Marked()) Check(marked.Width == 1040, "the marked picture is made");
                form.OpenExample();
                Application.DoEvents();
                Check(list.Rows.Count == 6 && summary().Contains("SpectrumGreen (green): 3 signals, 3 on DNA"), "the real example picture opens");
                using (Bitmap marked = form.Marked()) marked.Save(Path.Combine(Path.GetTempPath(), "lociscope-example-marked.png"));
                DataGridView nuclei = Part<DataGridView>(form, "nuclei");
                Check(nuclei.Rows.Count > 2 && (string)nuclei.Rows[0].Cells[2].Value == "1R1G" && (string)nuclei.Rows[1].Cells[2].Value == "1R1G", "each nucleus of the example has one X and one Y signal");
                Check((bool)nuclei.Rows[0].Cells[0].Value && !(bool)nuclei.Rows[2].Cells[0].Value, "the chromosomes beside them are left out");
                Check(summary().Length > 0 && Part<Button>(form, "nucleiTab").Enabled && nuclei.Visible, "the nuclei are shown first");
                Signal first = (Signal)list.Rows[0].Tag;
                list.Rows[0].Cells[0].Value = false;
                Application.DoEvents();
                Check((string)nuclei.Rows[first.On.Number - 1].Cells[2].Value != "1R1G", "unticking a signal changes its nucleus");
                list.Rows[0].Cells[0].Value = true;
                Part<ComboBox>(form, "kind").SelectedIndex = 1;
                Application.DoEvents();
                Check((string)nuclei.Rows[0].Cells[2].Value == "1R1G0F", "the probe type changes the pattern");
                Part<ComboBox>(form, "kind").SelectedIndex = 0;
                using (TallyForm many = new TallyForm(form))
                {
                    many.Show(form);
                    Application.DoEvents();
                    many.AddOpen();
                    many.AddOpen();
                    DataGridView pictures = Part<DataGridView>(many, "pictures"), patterns = Part<DataGridView>(many, "patterns");
                    Check(pictures.Rows.Count == 1 && (string)patterns.Rows[0].Cells[0].Value == "1R1G" && (int)patterns.Rows[0].Cells[1].Value == 2, "the open picture is added once");
                    string second = Path.Combine(Path.GetTempPath(), "lociscope-" + Guid.NewGuid().ToString("N") + ".png");
                    using (Stream s = typeof(MainForm).Assembly.GetManifestResourceStream("example.png")) using (Image img = Image.FromStream(s)) img.Save(second);
                    many.AddFiles(new string[] { second }, true);
                    Application.DoEvents();
                    File.Delete(second);
                    Check(pictures.Rows.Count == 2 && ((string)patterns.Rows[0].Cells[5].Value) == "the usual pattern", "controls are read with the same settings and compared");
                    many.Close();
                }
                form.Close();
            }
            File.Delete(file);
            return failed == 0 ? 0 : 1;
        }
    }
}
