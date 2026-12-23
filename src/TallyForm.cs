using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace Lociscope
{
    /// <summary>Adds up the nuclei of many pictures and compares them with normal controls.</summary>
    public class TallyForm : Form
    {
        private readonly MainForm main;
        private readonly Tally tally = new Tally();
        private readonly DataGridView pictures = Ui.Grid(false, "Picture", 150, "Kind", 70, "Nuclei", 42, "Left out", 48);
        private readonly DataGridView patterns = Ui.Grid(false, "Pattern", 70, "Nuclei", 48, "Share", 48, "In controls", 62, "Cutoff", 48, "Compared with controls", 120);
        private readonly Label total = Ui.Label("0", Ui.Text), detail = Ui.Label("nuclei counted", Ui.Muted), notes = new Label();
        private readonly FlowLayoutPanel bar = new FlowLayoutPanel();

        public TallyForm(MainForm main)
        {
            this.main = main;
            Text = "Count many pictures - Lociscope";
            Font = main.Font;
            Icon = main.Icon;
            BackColor = Ui.Back;
            ForeColor = Ui.Text;
            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(1040, 600);
            MinimumSize = new Size(860, 460);
            StartPosition = FormStartPosition.CenterParent;
            AllowDrop = true;
            DragEnter += delegate(object s, DragEventArgs e) { if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy; };
            DragDrop += delegate(object s, DragEventArgs e) { AddFiles((string[])e.Data.GetData(DataFormats.FileDrop), false); };

            bar.Dock = DockStyle.Top;
            bar.Height = 54;
            bar.Padding = new Padding(14, 11, 6, 0);
            bar.WrapContents = false;
            bar.Controls.Add(Ui.Button("Add sample pictures", true, delegate { Ask(false); }));
            bar.Controls.Add(Ui.Button("Add normal controls", false, delegate { Ask(true); }));
            bar.Controls.Add(Ui.Button("Add the open picture", false, delegate { AddOpen(); }));
            bar.Controls.Add(Ui.Button("Sample / control", false, delegate { Switch(); }));
            bar.Controls.Add(Ui.Button("Remove", false, delegate { Remove(); }));
            bar.Controls.Add(Ui.Button("Save table", false, delegate { Save(); }));

            Panel left = new Panel();
            left.Dock = DockStyle.Left;
            left.Width = 400;
            left.Padding = new Padding(8, 0, 8, 0);
            left.Controls.Add(pictures);

            FlowLayoutPanel head = new FlowLayoutPanel();
            head.Dock = DockStyle.Top;
            head.Height = 58;
            head.WrapContents = false;
            total.Font = Ui.Face(26f, FontStyle.Bold);
            total.Margin = new Padding(0);
            head.Controls.Add(total);
            head.Controls.Add(detail);

            notes.Dock = DockStyle.Bottom;
            notes.Height = 130;
            notes.ForeColor = Ui.Muted;
            notes.Padding = new Padding(4, 8, 4, 8);

            Panel right = new Panel();
            right.Dock = DockStyle.Fill;
            right.Padding = new Padding(12, 0, 12, 0);
            right.Controls.Add(patterns);
            right.Controls.Add(head);
            right.Controls.Add(notes);

            Controls.Add(right);
            Controls.Add(left);
            Controls.Add(bar);
            pictures.CellDoubleClick += delegate(object s, DataGridViewCellEventArgs e)
            {
                if (e.RowIndex < 0) return;
                main.OpenFiles(((Sheet)pictures.Rows[e.RowIndex].Tag).Path.Split('|'));
                main.BringToFront();
            };
            ShowAll();
        }

        private void Ask(bool control)
        {
            using (OpenFileDialog d = new OpenFileDialog())
            {
                d.Filter = MainForm.Filter;
                d.Multiselect = true;
                d.Title = control ? "Choose pictures of normal controls" : "Choose the pictures of one sample";
                if (d.ShowDialog(this) == DialogResult.OK) AddFiles(d.FileNames, control);
            }
        }

        public void AddFiles(string[] files, bool control)
        {
            List<string[]> groups = Picture.Group(files);
            StringBuilder failed = new StringBuilder();
            bar.Enabled = false;
            Cursor = Cursors.WaitCursor;
            try
            {
                for (int i = 0; i < groups.Count; i++)
                {
                    detail.Text = "Reading picture " + (i + 1) + " of " + groups.Count;
                    detail.Refresh();
                    try { tally.Add(main.Quick(groups[i], control)); }
                    catch (IOException e) { failed.Append("\n").Append(Path.GetFileName(groups[i][0])).Append(": ").Append(e.Message); }
                    catch (UnauthorizedAccessException e) { failed.Append("\n").Append(Path.GetFileName(groups[i][0])).Append(": ").Append(e.Message); }
                    catch (OutOfMemoryException) { failed.Append("\n").Append(Path.GetFileName(groups[i][0])).Append(": too large for the memory of this computer."); }
                }
            }
            finally
            {
                bar.Enabled = true;
                Cursor = Cursors.Default;
                ShowAll();
            }
            if (failed.Length > 0) Ui.Say(this, "These could not be read:\n" + failed);
        }

        /// <summary>Adds the picture in the main window with its corrections. If it is in the list already, it is replaced.</summary>
        public void AddOpen()
        {
            Sheet s = main.Reviewed(false);
            if (s == null) { Ui.Say(this, "Open a picture first and choose \"Whole nuclei\" for what it shows."); return; }
            Sheet old = tally.Sheets.Find(delegate(Sheet t) { return string.Equals(t.Path, s.Path, StringComparison.OrdinalIgnoreCase); });
            if (old != null) s.Control = old.Control;
            tally.Add(s);
            ShowAll();
        }

        private Sheet Chosen() { return pictures.SelectedRows.Count == 1 ? (Sheet)pictures.SelectedRows[0].Tag : null; }

        private void Switch()
        {
            Sheet s = Chosen();
            if (s == null) return;
            s.Control = !s.Control;
            ShowAll();
        }

        private void Remove()
        {
            Sheet s = Chosen();
            if (s == null) return;
            tally.Sheets.Remove(s);
            ShowAll();
        }

        private void Save()
        {
            if (tally.Sheets.Count == 0) { Ui.Say(this, "Add pictures first."); return; }
            using (SaveFileDialog d = new SaveFileDialog())
            {
                d.Filter = "CSV table|*.csv";
                d.FileName = "nuclei-count.csv";
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try { File.WriteAllText(d.FileName, Report.TallyTable(tally), new UTF8Encoding(true)); }
                catch (IOException e) { Ui.Say(this, e.Message); }
                catch (UnauthorizedAccessException e) { Ui.Say(this, e.Message); }
            }
        }

        private static string Percent(double v) { return (v * 100).ToString("0.0", CultureInfo.InvariantCulture) + "%"; }

        private void ShowAll()
        {
            pictures.Rows.Clear();
            foreach (Sheet s in tally.Sheets)
                pictures.Rows[pictures.Rows.Add(s.File, s.Control ? "control" : "sample", s.Patterns.Count, s.LeftOut)].Tag = s;
            pictures.ClearSelection();
            patterns.Rows.Clear();
            foreach (Tally.Line l in tally.Lines())
            {
                int i = patterns.Rows.Add(l.Pattern, l.Sample, Percent(l.Share), l.Cutoff < 0 ? "" : Percent(l.ControlShare), l.Cutoff < 0 || l.Usual ? "" : l.Cutoff.ToString(CultureInfo.InvariantCulture),
                    l.Cutoff < 0 ? "" : l.Usual ? "the usual pattern" : l.Above ? "more than expected" : "within the cutoff");
                if (l.Above) patterns.Rows[i].DefaultCellStyle.ForeColor = patterns.Rows[i].DefaultCellStyle.SelectionForeColor = Color.FromArgb(255, 196, 92);
            }
            patterns.ClearSelection();
            int n = tally.Nuclei(false), m = tally.Nuclei(true), leftOut = tally.LeftOut(false);
            total.Text = n.ToString(CultureInfo.InvariantCulture);
            detail.Text = (n == 1 ? "nucleus" : "nuclei") + " in the sample, " + leftOut + " left out\n" + m + " in normal controls";
            notes.Text = tally.Sheets.Count == 0
                ? "Set up the dyes on one picture in the main window first. All pictures added here are read with the same settings. Files that differ only in a dye or channel name are put together as one picture."
                : string.Join("\n", tally.Cautions().ToArray()) + "\nCutoff: the largest number of nuclei still expected by chance, 95% one-sided, binomial. Double-click a picture to check it, then press \"Add the open picture\" to use your corrections.";
        }
    }
}
