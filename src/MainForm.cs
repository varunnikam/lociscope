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
        private readonly TextBox scale = new TextBox(), summary = new TextBox();
        private readonly ListView signals = Ui.List("No.", 48, "Dye", 112, "Brightness", 88, "Size", 64, "Where", 262, "Overlaps with", 105);
        private readonly ToolTip tips = new ToolTip();
        private Picture picture;
        private Result result;
        private string fileName = "";
        private bool filling;

        public MainForm()
        {
            Text = "Lociscope";
            Font = SystemFonts.MessageBoxFont;
            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(1040, 690);
            StartPosition = FormStartPosition.CenterScreen;
            Icon = Icon.ExtractAssociatedIcon(typeof(MainForm).Assembly.Location);
            AllowDrop = true;
            DragEnter += delegate(object s, DragEventArgs e) { if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy; };
            DragDrop += delegate(object s, DragEventArgs e) { OpenFiles((string[])e.Data.GetData(DataFormats.FileDrop)); };

            TableLayoutPanel side = new TableLayoutPanel();
            side.Dock = DockStyle.Fill;
            side.ColumnCount = 1;
            side.AutoScroll = true;
            side.Padding = new Padding(4, 4, 20, 4);
            side.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            side.Controls.Add(Group("What is in the picture", Settings()));
            dyes.ColumnCount = 4;
            dyes.AutoSize = true;
            dyes.Dock = DockStyle.Top;
            side.Controls.Add(Group("Dyes", dyes));
            summary.Multiline = true;
            summary.ReadOnly = true;
            summary.ScrollBars = ScrollBars.Vertical;
            summary.Dock = DockStyle.Fill;
            summary.BackColor = SystemColors.Window;
            summary.MinimumSize = new Size(0, 130);
            GroupBox found = new GroupBox();
            found.Text = "Result";
            found.Dock = DockStyle.Fill;
            found.MinimumSize = new Size(0, 155);
            found.Controls.Add(summary);
            side.Controls.Add(found);
            side.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            side.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            side.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            signals.CheckBoxes = true;
            signals.ItemChecked += delegate(object s, ItemCheckedEventArgs e)
            {
                if (filling || e.Item.Tag == null) return;
                ((Signal)e.Item.Tag).Ignored = !e.Item.Checked;
                ShowSummary();
                RefreshOverlaps();
                view.Invalidate();
            };
            signals.SelectedIndexChanged += delegate
            {
                view.Chosen = signals.SelectedItems.Count == 1 ? (Signal)signals.SelectedItems[0].Tag : null;
                view.Invalidate();
            };

            Panel bottom = new Panel();
            bottom.Dock = DockStyle.Fill;
            bottom.Controls.Add(signals);
            Label hint = new Label();
            hint.Text = "Drag a box to count only one part. Untick a row that is not a real signal.";
            hint.AutoSize = true;
            hint.Dock = DockStyle.Top;
            hint.Padding = new Padding(2, 4, 2, 4);
            bottom.Controls.Add(hint);

            view.Dock = DockStyle.Fill;
            view.AreaChosen += delegate { Analyse(); };
            view.Clicked += PickSignal;

            TableLayoutPanel all = new TableLayoutPanel();
            all.Dock = DockStyle.Fill;
            all.ColumnCount = 2;
            all.RowCount = 2;
            all.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            all.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 390));
            all.RowStyles.Add(new RowStyle(SizeType.Percent, 66));
            all.RowStyles.Add(new RowStyle(SizeType.Percent, 34));
            all.Controls.Add(view, 0, 0);
            all.Controls.Add(bottom, 0, 1);
            all.Controls.Add(side, 1, 0);
            all.SetRowSpan(side, 2);
            Controls.Add(all);
            BuildMenu();
        }

        private void BuildMenu()
        {
            MenuStrip menu = new MenuStrip();
            ToolStripMenuItem file = new ToolStripMenuItem("&File"), look = new ToolStripMenuItem("&View"), help = new ToolStripMenuItem("&Help");
            Item(file, "&Open picture...", Keys.Control | Keys.O, delegate { AskAndOpen(false); });
            Item(file, "Open &separate files, one for each dye...", Keys.None, delegate { AskAndOpen(true); });
            Item(file, "Open the &example", Keys.None, delegate { OpenExample(); });
            file.DropDownItems.Add(new ToolStripSeparator());
            Item(file, "Save &table (CSV)...", Keys.Control | Keys.S, delegate { SaveTable(); });
            Item(file, "Save &marked picture (PNG)...", Keys.None, delegate { SavePicture(); });
            file.DropDownItems.Add(new ToolStripSeparator());
            Item(file, "E&xit", Keys.None, delegate { Close(); });
            Item(look, "&Fit to window", Keys.Control | Keys.D0, delegate { view.FitToWindow(); });
            Item(look, "Zoom &in", Keys.Control | Keys.Up, delegate { view.SetZoom(view.Zoom * 1.25f, Middle()); });
            Item(look, "Zoom &out", Keys.Control | Keys.Down, delegate { view.SetZoom(view.Zoom * 0.8f, Middle()); });
            Item(look, "&Whole picture (remove the box)", Keys.None, delegate
            {
                if (picture == null) return;
                view.Area = new Rectangle(0, 0, picture.Width, picture.Height);
                Analyse();
            });
            Item(help, "&How to use it", Keys.F1, delegate { Ui.Say(this, HowTo); });
            Item(help, "What a picture &cannot tell", Keys.None, delegate { Ui.Say(this, Limits); });
            Item(help, "&Contact us", Keys.None, delegate { Ui.Say(this, "Questions, ideas or a problem?\n\nWrite to contact@biomathica.com"); });
            Item(help, "&About Lociscope", Keys.None, delegate
            {
                Ui.Say(this, "Lociscope " + typeof(MainForm).Assembly.GetName().Version.ToString(3) + "\nCounts and measures FISH signals.\n\nOpen source, Apache License 2.0\nMade by Biomathica\n\nDye wavelengths: FPbase, www.fpbase.org\nExample picture: Hsu et al. 2013, doi.org/10.3390/ijms14010057, CC BY 3.0, cropped\n\nFor research and teaching. Not for medical diagnosis.");
            });
            menu.Items.AddRange(new ToolStripItem[] { file, look, help });
            MainMenuStrip = menu;
            Controls.Add(menu);
        }

        private const string HowTo =
            "1. Open your picture, or drop it on the window. If you have one TIFF for each dye, choose \"Open separate files\". Those give better measurements.\n\n" +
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

        private static void Item(ToolStripMenuItem menu, string text, Keys keys, EventHandler click)
        {
            ToolStripMenuItem i = new ToolStripMenuItem(text, null, click);
            if (keys != Keys.None) i.ShortcutKeys = keys;
            menu.DropDownItems.Add(i);
        }

        private Point Middle() { return new Point(view.ClientSize.Width / 2, view.ClientSize.Height / 2); }

        private static GroupBox Group(string title, Control inside)
        {
            GroupBox g = new GroupBox();
            g.Text = title;
            g.AutoSize = true;
            g.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            g.Dock = DockStyle.Top;
            g.Controls.Add(inside);
            return g;
        }

        private Control Settings()
        {
            TableLayoutPanel t = new TableLayoutPanel();
            t.ColumnCount = 2;
            t.AutoSize = true;
            t.Dock = DockStyle.Top;
            t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            Choice(t, "Picture shows", material, "Chromosomes (metaphase)", "Long threads (pachytene)", "Whole nuclei (interphase)");
            Choice(t, "Probe binds to", target, "DNA", "RNA");
            Choice(t, "DNA stain is drawn in", dnaColour, "Grey", "Blue");
            Row(t, "\u00B5m for each pixel", scale);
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
                scale.BackColor = ok || scale.Text.Length == 0 ? SystemColors.Window : Color.MistyRose;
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
            t.Controls.Add(Small(label));
            input.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            t.Controls.Add(input);
        }

        private static Label Small(string text)
        {
            Label l = new Label();
            l.Text = text;
            l.AutoSize = true;
            l.Anchor = AnchorStyles.Left;
            return l;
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
            dyes.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 66));
            dyes.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34));
            dyes.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            foreach (string h in new string[] { "Colour", "Dye", "Probe", "Find faint" }) dyes.Controls.Add(Small(h));
            foreach (Channel c in picture.Channels) AddDye(c);
            dyes.ResumeLayout();
        }

        private static IEnumerable<Control> Cast(Control.ControlCollection list) { foreach (Control c in list) yield return c; }

        private void AddDye(Channel c)
        {
            Label colour = Small(c.IsDna ? "DNA" : c.Colour);
            Color paint = c.IsDna ? (picture.Merged && !picture.BlueDna ? Color.Silver : Picture.Paint("Blue")) : Picture.Paint(c.Colour);
            colour.BackColor = paint;
            colour.ForeColor = paint.GetBrightness() > 0.45f && paint.B < 250 || c.Colour == "Cyan" ? Color.Black : Color.White;
            colour.Padding = new Padding(3);
            colour.MinimumSize = new Size(76, 0);
            dyes.Controls.Add(colour);

            ComboBox dye = new ComboBox();
            dye.Items.AddRange(Dye.Names(c.IsDna ? "Blue" : c.Colour).ToArray());
            dye.Text = c.Dye;
            dye.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            Label note = Small("");
            note.ForeColor = SystemColors.GrayText;
            note.MaximumSize = new Size(330, 0);
            EventHandler describe = delegate
            {
                note.Text = c.Source == "guess from colour" ? Dye.Lookalikes(c.Dye) : Dye.About(c.Dye);
                tips.SetToolTip(dye, Dye.About(c.Dye));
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

            TextBox probe = new TextBox();
            probe.Text = c.Probe;
            probe.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            probe.Enabled = !c.IsDna;
            probe.TextChanged += delegate { c.Probe = probe.Text; };
            dyes.Controls.Add(probe);

            NumericUpDown faint = new NumericUpDown();
            faint.Minimum = 1;
            faint.Maximum = 10;
            faint.Value = c.Sensitivity;
            faint.Width = 45;
            faint.Enabled = !c.IsDna;
            faint.ValueChanged += delegate { c.Sensitivity = (int)faint.Value; Analyse(); };
            tips.SetToolTip(faint, "Higher finds fainter signals, and more dirt.");
            dyes.Controls.Add(faint);
            dyes.Controls.Add(note);
            dyes.SetColumnSpan(note, 4);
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
            signals.BeginUpdate();
            signals.Items.Clear();
            foreach (Signal s in result.Signals)
            {
                ListViewItem i = new ListViewItem(new string[] { s.Number.ToString(CultureInfo.InvariantCulture), s.Channel.Dye,
                    s.Mean.ToString("0", CultureInfo.InvariantCulture) + (s.Clipped ? " +" : ""), Report.Size(s, picture.MicronsPerPixel),
                    Report.Where(s, result.Material, Rna), Report.Overlaps(s) });
                i.Tag = s;
                i.Checked = !s.Ignored;
                signals.Items.Add(i);
            }
            signals.EndUpdate();
            filling = false;
            ShowSummary();
        }

        private void RefreshOverlaps()
        {
            foreach (ListViewItem i in signals.Items)
            {
                string t = Report.Overlaps((Signal)i.Tag);
                if (i.SubItems[5].Text != t) i.SubItems[5].Text = t;
            }
        }

        private void ShowSummary()
        {
            StringBuilder b = new StringBuilder(Report.Summary(picture, result));
            foreach (string c in Report.Cautions(picture, result)) b.Append("\r\n- ").Append(c);
            summary.Text = b.ToString();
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
            foreach (ListViewItem i in signals.Items)
            {
                i.Selected = i.Tag == best;
                if (i.Selected) i.EnsureVisible();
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
