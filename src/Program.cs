using System;
using System.Windows.Forms;

namespace Lociscope
{
    public static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            MainForm form = new MainForm();
            // Pictures can be dropped onto the program's icon.
            if (args.Length > 0) form.Shown += delegate { form.OpenFiles(args); };
            Application.Run(form);
        }
    }
}
