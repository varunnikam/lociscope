using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace Lociscope
{
    public class MainForm : Form
    {
        private const string Filter = "Pictures|*.tif;*.tiff;*.png;*.jpg;*.jpeg;*.bmp;*.gif|All files|*.*";
        private readonly PictureView view = new PictureView();
        private readonly TableLayoutPanel dyes = new TableLayoutPanel();
        private readonly ComboBox material = new ComboBox(), target = new ComboBox(), dnaColour = new ComboBox();
        private readonly TextBox scale = new TextBox(), notes = new TextBox();
        private readonly DataGridView signals = new DataGridView();
        private readonly Counts counts = new Counts();
        private readonly ContextMenuStrip more = new ContextMenuStrip();
        private readonly Label opened = Ui.Label("", Ui.Muted);
        private readonly ToolTip tips = new ToolTip();
        private Picture picture;
        private Result result;
        private string fileName = "";
        private string summary = "";
        private bool filling;

        public MainForm()
        {
            Text = "Lociscope";
            Font = Ui.Face(9f, FontStyle.Regular);
            BackColor = Ui.Back;
            ForeColor = Ui.Text;
            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(1180, 740);
            MinimumSize = new Size(900, 600);
            StartPosition = FormStartPosition.CenterScreen;
            Icon = Icon.ExtractAssociatedIcon(typeof(MainForm).Assembly.Location);
            AllowDrop = true;
            DragEnter += delegate(object s, DragEventArgs e) { if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy; };
            DragDrop += delegate(object s, DragEventArgs e) { OpenFiles((string[])e.Data.GetData(DataFormats.FileDrop)); };

            view.Dock = DockStyle.Fill;
            view.AreaChosen += delegate { Analyse(); };
            view.Clicked += PickSignal;

            BuildGrid();
            Panel rule = new Panel();
            rule.Dock = DockStyle.Top;
            rule.Height = 1;
            rule.BackColor = Ui.Line;
            Panel bottom = new Panel();
            bottom.Dock = DockStyle.Bottom;
            bottom.Height = 196;
            bottom.Controls.Add(signals);
            bottom.Controls.Add(rule);

            Panel left = new Panel();
            left.Dock = DockStyle.Fill;
            left.Controls.Add(view);
            left.Controls.Add(bottom);

            Controls.Add(left);
            Controls.Add(Side());
            Controls.Add(Header());
            BuildMenu();
        }

        private Control Header()
        {
            FlowLayoutPanel bar = new FlowLayoutPanel();
            bar.Dock = DockStyle.Top;
            bar.Height = 54;
            bar.Padding = new Padding(14, 11, 6, 0);
            bar.WrapContents = false;
            Label name = Ui.Label("Lociscope", Ui.Text);
            name.Font = Ui.Face(14f, FontStyle.Bold);
            name.Margin = new Padding(0, 0, 22, 0);
            bar.Controls.Add(name);
            bar.Controls.Add(Ui.Button("Open picture", true, delegate { AskAndOpen(false); }));
            bar.Controls.Add(Ui.Button("Try the example", false, delegate { OpenExample(); }));
            bar.Controls.Add(Ui.Button("Save table", false, delegate { SaveTable(); }));
            bar.Controls.Add(Ui.Button("Save picture", false, delegate { SavePicture(); }));
            Button b = Ui.Button("More", false, null);
            b.Click += delegate { more.Show(b, new Point(0, b.Height)); };
            bar.Controls.Add(b);
            opened.Margin = new Padding(8, 0, 0, 0);
            bar.Controls.Add(opened);
            return bar;
        }

        private Control Side()
        {
            TableLayoutPanel side = new TableLayoutPanel();
            side.Dock = DockStyle.Right;
            side.Width = 356;
            side.ColumnCount = 1;
            side.RowCount = 6;
            side.AutoScroll = true;
            side.Padding = new Padding(16, 6, 16, 12);
            side.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int i = 0; i < 5; i++) side.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            side.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            counts.Dock = DockStyle.Top;
            counts.Margin = new Padding(0, 0, 0, 4);
            side.Controls.Add(counts);

            side.Controls.Add(Title("Dyes"));
            dyes.ColumnCount = 4;
            dyes.AutoSize = true;
            dyes.Dock = DockStyle.Top;
            dyes.Margin = new Padding(0);
            side.Controls.Add(dyes);

            side.Controls.Add(Title("Picture"));
            side.Controls.Add(Settings());

            notes.Multiline = true;
            notes.ReadOnly = true;
            notes.BorderStyle = BorderStyle.None;
            notes.Resize += delegate { FitNotes(); };
            notes.BackColor = Ui.Back;
            notes.ForeColor = Ui.Muted;
            notes.Dock = DockStyle.Fill;
            notes.MinimumSize = new Size(0, 90);
            notes.Margin = new Padding(0, 12, 0, 0);
            notes.TabStop = false;
            side.Controls.Add(notes);
            return side;
        }

        private static Label Title(string text)
        {
            Label l = Ui.Label(text, Ui.Text);
            l.Font = Ui.Face(10.5f, FontStyle.Bold);
            l.Margin = new Padding(0, 14, 0, 6);
            return l;
        }

        private void BuildGrid()
        {
            DataGridView g = signals;
            g.Dock = DockStyle.Fill;
            g.BackgroundColor = Ui.Back;
            g.BorderStyle = BorderStyle.None;
            g.GridColor = Ui.Line;
            g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            g.EnableHeadersVisualStyles = false;
            g.RowHeadersVisible = false;
            g.AllowUserToAddRows = g.AllowUserToDeleteRows = g.AllowUserToResizeRows = false;
            g.MultiSelect = false;
            g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            g.ColumnHeadersHeight = 30;
            g.RowTemplate.Height = 26;
            g.DefaultCellStyle.BackColor = Ui.Back;
            g.DefaultCellStyle.ForeColor = Ui.Text;
            g.DefaultCellStyle.SelectionBackColor = Ui.Picked;
            g.DefaultCellStyle.SelectionForeColor = Ui.Text;
            g.ColumnHeadersDefaultCellStyle.BackColor = Ui.Back;
            g.ColumnHeadersDefaultCellStyle.ForeColor = Ui.Muted;
            g.ColumnHeadersDefaultCellStyle.SelectionBackColor = Ui.Back;

            DataGridViewCheckBoxColumn use = new DataGridViewCheckBoxColumn();
            use.HeaderText = "Count";
            use.FlatStyle = FlatStyle.Flat;
            use.FillWeight = 40;
            use.MinimumWidth = 48;
            g.Columns.Add(use);
            Column("No.", 30);
            Column("Dye", 100);
            Column("Brightness", 62);
            Column("Size", 56);
            Column("Where it is", 180);
            Column("Overlaps", 64);

            g.CurrentCellDirtyStateChanged += delegate { if (g.IsCurrentCellDirty) g.CommitEdit(DataGridViewDataErrorContexts.Commit); };
            g.CellValueChanged += delegate(object s, DataGridViewCellEventArgs e)
            {
                if (filling || e.RowIndex < 0 || e.ColumnIndex != 0) return;
                Signal signal = (Signal)g.Rows[e.RowIndex].Tag;
                signal.Ignored = !(bool)g.Rows[e.RowIndex].Cells[0].Value;
                ShowSummary();
                RefreshOverlaps();
                view.Invalidate();
            };
            g.SelectionChanged += delegate
            {
                if (filling) return;
                view.Chosen = g.SelectedRows.Count == 1 ? (Signal)g.SelectedRows[0].Tag : null;
                view.Invalidate();
            };
        }

        private void Column(string title, int weight)
        {
            DataGridViewTextBoxColumn c = new DataGridViewTextBoxColumn();
            c.HeaderText = title;
            c.FillWeight = weight;
            c.ReadOnly = true;
            c.SortMode = DataGridViewColumnSortMode.NotSortable;
            signals.Columns.Add(c);
        }

        private void BuildMenu()
        {
            Item("Open separate files, one for each dye...", Keys.None, delegate { AskAndOpen(true); });
            Item("Fit picture to window", Keys.Control | Keys.D0, delegate { view.FitToWindow(); });
            Item("Zoom in", Keys.Control | Keys.Up, delegate { view.SetZoom(view.Zoom * 1.25f, Middle()); });
            Item("Zoom out", Keys.Control | Keys.Down, delegate { view.SetZoom(view.Zoom * 0.8f, Middle()); });
            Item("Whole picture (remove the box)", Keys.None, delegate
            {
                if (picture == null) return;
                view.Area = new Rectangle(0, 0, picture.Width, picture.Height);
                Analyse();
            });
            more.Items.Add(new ToolStripSeparator());
            Item("How to use it", Keys.F1, delegate { Ui.Say(this, HowTo); });
            Item("What a picture cannot tell", Keys.None, delegate { Ui.Say(this, Limits); });
            Item("Contact us", Keys.None, delegate { Ui.Say(this, "Questions, ideas or a problem?\n\nWrite to contact@biomathica.com"); });
            Item("About Lociscope", Keys.None, delegate
            {
                Ui.Say(this, "Lociscope " + typeof(MainForm).Assembly.GetName().Version.ToString(3) + "\nCounts and measures FISH signals.\n\nOpen source, Apache License 2.0\nMade by Biomathica\n\nDye wavelengths: FPbase, www.fpbase.org\nExample picture: Hsu et al. 2013, doi.org/10.3390/ijms14010057, CC BY 3.0, cropped\n\nFor research and teaching. Not for medical diagnosis.");
            });
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.O)) { AskAndOpen(false); return true; }
            if (keyData == (Keys.Control | Keys.S)) { SaveTable(); return true; }
            foreach (ToolStripItem i in more.Items)
                if (i.Tag is Keys && (Keys)i.Tag == keyData) { i.PerformClick(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private const string HowTo =
            "1. Open your picture, or drop it on the window. If you have one TIFF for each dye, choose More, then \"Open separate files\". Those give better measurements.\n\n" +
            "2. Drag a box around one cell. Leave out letters, arrows and scale bars, because they are counted too.\n\n" +
            "3. Check what the picture shows and say what your probe binds to.\n\n" +
            "4. Check each dye name against your protocol, and type your probe names.\n\n" +
            "5. Look at each ring. Untick anything that is not a real signal. If faint signals are missing, raise \"Find faint\" for that dye.\n\n" +
            "6. Save the table and the marked picture.\n\n" +
            "Brightness is the average above the background right around the signal. A + means overexposed.";

        private const string Limits =
            "Which dye it is: a picture stores colours, not dyes. FITC, Alexa Fluor 488 and GFP are all green. The program suggests the most common one, and you confirm it.\n\n" +
            "DNA or RNA: a signal looks the same on both. It depends on your probe and your protocol (for example an RNase step), so you choose it.\n\n" +
            "Which chromosome: the object numbers here only count what is in the picture. They are not karyotype numbers.\n\n" +
            "The exact place in the sequence: a light microscope shows a region, not a base position. The program gives the position along the chromosome.\n\n" +
            "How bright compared with another picture: only if both were taken with the same exposure and saved without changes.";

        private void Item(string text, Keys keys, EventHandler click)
        {
            ToolStripMenuItem i = new ToolStripMenuItem(text, null, click);
            if (keys != Keys.None) i.Tag = keys;
            more.Items.Add(i);
        }

        private Point Middle() { return new Point(view.ClientSize.Width / 2, view.ClientSize.Height / 2); }

        private Control Settings()
        {
            TableLayoutPanel t = new TableLayoutPanel();
            t.ColumnCount = 2;
            t.AutoSize = true;
            t.Dock = DockStyle.Top;
            t.Margin = new Padding(0);
            t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            Choice(t, "Shows", material, "Chromosomes (metaphase)", "Long threads (pachytene)", "Whole nuclei (interphase)");
            Choice(t, "Probe binds to", target, "DNA", "RNA");
            Choice(t, "DNA stain colour", dnaColour, "Grey", "Blue");
            Row(t, "\u00B5m per pixel", scale);
            tips.SetToolTip(scale, "Leave empty if you do not know it. Then sizes are given in pixels.");
            material.SelectedIndexChanged += delegate { if (!filling) Analyse(); };
            target.SelectedIndexChanged += delegate { if (!filling && result != null) ShowResult(); };
            dnaColour.SelectedIndexChanged += delegate
            {
                if (filling || picture == null) return;
                picture.SetBlueDna(dnaColour.SelectedIndex == 1);
                ShowDyes();
                Analyse();
            };
            scale.TextChanged += delegate
            {
                if (filling || picture == null) return;
                double v;
                bool ok = double.TryParse(scale.Text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v) && v > 0 && v < 1000;
                picture.MicronsPerPixel = ok ? v : 0;
                scale.BackColor = ok || scale.Text.Length == 0 ? Ui.Field : Color.FromArgb(96, 40, 40);
                if (result != null) ShowResult();
            };
            return t;
        }

        private static void Choice(TableLayoutPanel t, string label, ComboBox box, params string[] choices)
        {
            box.DropDownStyle = ComboBoxStyle.DropDownList;
            box.Items.AddRange(choices);
            box.SelectedIndex = 0;
            Row(t, label, box);
        }

        private static void Row(TableLayoutPanel t, string label, Control input)
        {
            Ui.Dark(input);
            t.Controls.Add(Ui.Label(label, Ui.Muted));
            input.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            t.Controls.Add(input);
        }

        // ---------- opening ----------

        private void AskAndOpen(bool several)
        {
            using (OpenFileDialog d = new OpenFileDialog())
            {
                d.Filter = Filter;
                d.Multiselect = several;
                d.Title = several ? "Choose the files of one picture, one for each dye" : "Open picture";
                if (d.ShowDialog(this) == DialogResult.OK) OpenFiles(d.FileNames);
            }
        }

        public void OpenFiles(string[] files)
        {
            if (files == null || files.Length == 0) return;
            Cursor = Cursors.WaitCursor;
            try
            {
                Picture p = files.Length == 1 ? Picture.Open(files[0]) : Picture.Combine(files);
                ShowPicture(p, Path.GetFileName(files[0]));
            }
            catch (IOException e) { Ui.Say(this, e.Message); }
            catch (UnauthorizedAccessException e) { Ui.Say(this, e.Message); }
            catch (OutOfMemoryException) { Ui.Say(this, "This picture is too large for the memory of this computer."); }
            finally { Cursor = Cursors.Default; }
        }

        /// <summary>A published picture of human cells, with the dyes and probes that the paper names.</summary>
        public void OpenExample()
        {
            Picture p;
            using (Stream s = typeof(MainForm).Assembly.GetManifestResourceStream("example.png"))
            using (Image img = Image.FromStream(s)) p = Picture.FromBitmap(img);
            p.Credit = "Example: cells of a man, probes for chromosome X (red) and Y (green). Picture: Hsu et al. 2013, Int. J. Mol. Sci. 14, 57-71, doi.org/10.3390/ijms14010057, CC BY 3.0, cropped.";
            foreach (Channel c in p.Channels)
            {
                c.Source = "from the paper";
                if (c.Colour == "Green") { c.Dye = "SpectrumGreen"; c.Probe = "chr. Y"; }
                if (c.Colour == "Red") { c.Dye = "Rhodamine"; c.Probe = "chr. X"; }
            }
            ShowPicture(p, "Example");
        }

        public void ShowPicture(Picture p, string name)
        {
            picture = p;
            fileName = name;
            Text = name + " - Lociscope";
            filling = true;
            dnaColour.Enabled = p.Merged;
            dnaColour.SelectedIndex = p.BlueDna ? 1 : 0;
            scale.Text = p.MicronsPerPixel > 0 ? p.MicronsPerPixel.ToString("0.#####", CultureInfo.InvariantCulture) : "";
            filling = false;
            opened.Text = name;
            view.SetImage(p.Shown);
            ShowDyes();
            GuessMaterial();
            Analyse();
        }

        private void GuessMaterial()
        {
            filling = true;
            material.SelectedIndex = (int)Analysis.GuessMaterial(picture, view.Area);
            filling = false;
        }

        // ---------- dyes ----------

        private void ShowDyes()
        {
            dyes.SuspendLayout();
            foreach (Control c in new List<Control>(Cast(dyes.Controls))) c.Dispose();
            dyes.Controls.Clear();
            dyes.ColumnStyles.Clear();
            dyes.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            dyes.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62));
            dyes.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));
            dyes.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            foreach (string h in new string[] { "", "Dye", "Probe", "Faint" }) dyes.Controls.Add(Ui.Label(h, Ui.Muted));
            foreach (Channel c in picture.Channels) AddDye(c);
            dyes.ResumeLayout();
        }

        private static IEnumerable<Control> Cast(Control.ControlCollection list) { foreach (Control c in list) yield return c; }

        private void AddDye(Channel c)
        {
            Panel colour = new Panel();
            colour.BackColor = c.IsDna ? (picture.Merged && !picture.BlueDna ? Color.Silver : Picture.Paint("Blue")) : Picture.Paint(c.Colour);
            colour.Size = new Size(10, 22);
            colour.Margin = new Padding(0, 3, 6, 3);
            colour.Anchor = AnchorStyles.Left;
            tips.SetToolTip(colour, c.IsDna ? "DNA stain" : c.Colour);
            dyes.Controls.Add(colour);

            ComboBox dye = new ComboBox();
            Ui.Dark(dye);
            dye.Items.AddRange(Dye.Names(c.IsDna ? "Blue" : c.Colour).ToArray());
            dye.Text = c.Dye;
            dye.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            EventHandler describe = delegate
            {
                tips.SetToolTip(dye, c.Source == "guess from colour" ? Dye.Lookalikes(c.Dye) : Dye.About(c.Dye));
            };
            describe(null, null);
            dye.TextChanged += delegate
            {
                if (dye.Text.Trim() == c.Dye) return;
                c.Dye = dye.Text.Trim();
                c.Source = "set by you";
                describe(null, null);
                if (result != null) ShowResult();
            };
            // Opening the list and picking the same name again also confirms it.
            dye.SelectionChangeCommitted += delegate { c.Source = "set by you"; describe(null, null); if (result != null) ShowSummary(); };
            dyes.Controls.Add(dye);

            if (c.IsDna)
            {
                Label stain = Ui.Label("DNA stain", Ui.Muted);
                dyes.Controls.Add(stain);
                dyes.SetColumnSpan(stain, 2);
                return;
            }
            TextBox probe = new TextBox();
            Ui.Dark(probe);
            probe.Text = c.Probe;
            probe.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            probe.TextChanged += delegate { c.Probe = probe.Text; if (result != null) counts.Invalidate(); };
            dyes.Controls.Add(probe);

            NumericUpDown faint = new NumericUpDown();
            Ui.Dark(faint);
            faint.Minimum = 1;
            faint.Maximum = 10;
            faint.Value = c.Sensitivity;
            faint.Width = 45;
            faint.ValueChanged += delegate { c.Sensitivity = (int)faint.Value; Analyse(); };
            tips.SetToolTip(faint, "Higher finds fainter signals, and more dirt.");
            dyes.Controls.Add(faint);
        }

        // ---------- result ----------

        private void Analyse()
        {
            if (picture == null) return;
            Cursor = Cursors.WaitCursor;
            result = Analysis.Run(picture, view.Area, (Material)material.SelectedIndex);
            Cursor = Cursors.Default;
            view.Result = result;
            view.Chosen = null;
            view.Invalidate();
            ShowResult();
        }

        private bool Rna { get { return target.SelectedIndex == 1; } }

        private void ShowResult()
        {
            filling = true;
            signals.Rows.Clear();
            foreach (Signal s in result.Signals)
            {
                int i = signals.Rows.Add(!s.Ignored, s.Number.ToString(CultureInfo.InvariantCulture), s.Channel.Dye,
                    s.Mean.ToString("0", CultureInfo.InvariantCulture) + (s.Clipped ? " +" : ""), Report.Size(s, picture.MicronsPerPixel),
                    Report.Where(s, result.Material, Rna), Report.Overlaps(s));
                signals.Rows[i].Tag = s;
                signals.Rows[i].Cells[1].Style.ForeColor = signals.Rows[i].Cells[1].Style.SelectionForeColor = Picture.Paint(s.Channel.Colour);
            }
            signals.ClearSelection();
            filling = false;
            ShowSummary();
        }

        private void RefreshOverlaps()
        {
            foreach (DataGridViewRow row in signals.Rows) row.Cells[6].Value = Report.Overlaps((Signal)row.Tag);
        }

        private void ShowSummary()
        {
            summary = Report.Summary(picture, result);
            counts.Show(picture, result);
            counts.AccessibleDescription = summary;
            List<string> list = Report.Cautions(picture, result);
            list.Insert(0, "Drag a box to count one part. Untick a row that is not a real signal.");
            notes.Text = string.Join("\r\n\r\n", list.ToArray());
            FitNotes();
        }

        /// <summary>A scroll bar only when the notes do not fit.</summary>
        private void FitNotes()
        {
            Size room = new Size(Math.Max(1, notes.ClientSize.Width), int.MaxValue);
            bool tooLong = TextRenderer.MeasureText(notes.Text, notes.Font, room, TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl).Height > notes.ClientSize.Height;
            ScrollBars wanted = tooLong ? ScrollBars.Vertical : ScrollBars.None;
            if (notes.ScrollBars != wanted) notes.ScrollBars = wanted;
        }

        private void PickSignal(PointF at)
        {
            if (result == null) return;
            Signal best = null;
            double near = double.MaxValue;
            foreach (Signal s in result.Signals)
            {
                double d = Math.Sqrt((s.X - at.X) * (s.X - at.X) + (s.Y - at.Y) * (s.Y - at.Y));
                if (d < near && d < Math.Max(s.Box.Width, s.Box.Height) / 2.0 + 8 / view.Zoom) { near = d; best = s; }
            }
            signals.ClearSelection();
            foreach (DataGridViewRow row in signals.Rows)
                if (row.Tag == best)
                {
                    row.Selected = true;
                    signals.FirstDisplayedScrollingRowIndex = row.Index;
                }
        }

        // ---------- saving ----------

        private string AskWhere(string ending, string filter)
        {
            if (result == null) { Ui.Say(this, "Open a picture first."); return null; }
            using (SaveFileDialog d = new SaveFileDialog())
            {
                d.Filter = filter;
                d.FileName = Path.GetFileNameWithoutExtension(fileName) + ending;
                return d.ShowDialog(this) == DialogResult.OK ? d.FileName : null;
            }
        }

        private void SaveTable()
        {
            string f = AskWhere("-signals.csv", "CSV table|*.csv");
            if (f == null) return;
            try { File.WriteAllText(f, Report.Table(picture, result, fileName, Rna), new UTF8Encoding(true)); }
            catch (IOException e) { Ui.Say(this, e.Message); }
            catch (UnauthorizedAccessException e) { Ui.Say(this, e.Message); }
        }

        private void SavePicture()
        {
            string f = AskWhere("-marked.png", "PNG picture|*.png");
            if (f == null) return;
            try { using (Bitmap b = Marked()) b.Save(f, ImageFormat.Png); }
            catch (System.Runtime.InteropServices.ExternalException) { Ui.Say(this, "The picture could not be saved there."); }
        }

        /// <summary>The chosen area with rings, enlarged when it is small.</summary>
        public Bitmap Marked()
        {
            Rectangle area = view.Area;
            int k = Math.Max(1, Math.Min(4, 1200 / Math.Max(area.Width, area.Height)));
            Bitmap b = new Bitmap(area.Width * k, area.Height * k);
            using (Graphics g = Graphics.FromImage(b))
            {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.DrawImage(picture.Shown, new Rectangle(0, 0, b.Width, b.Height), area, GraphicsUnit.Pixel);
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.TranslateTransform(-area.X * k, -area.Y * k);
                Report.Draw(g, result, k, null);
            }
            return b;
        }
    }
}
